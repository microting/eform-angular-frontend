using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using eFormAPI.Web.Abstractions;
using eFormAPI.Web.Infrastructure.Models.CentralLogin;
using eFormAPI.Web.Infrastructure.Models.DelegatedAccess;
using eFormAPI.Web.Services.CentralLogin;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microting.eFormApi.BasePn.Infrastructure.Models.API;

namespace eFormAPI.Web.Services;

/// <summary>
/// Validates a portal assertion against my.microting.com's published JWKS.
///
/// Written against a hostile caller who can read this file: the endpoint in front of it is
/// public and unauthenticated, so every branch below assumes the input was chosen by an
/// attacker. The order of the checks is deliberate and load-bearing:
///
/// <list type="number">
/// <item>Cheap, allocation-free refusals first (kill switch, misconfiguration, size).</item>
/// <item>The header algorithm is pinned BEFORE the token is otherwise looked at, so
/// <c>alg=none</c> and algorithm substitution die at the door.</item>
/// <item>Cryptographic validation, with keys supplied ONLY from the portal's JWKS.</item>
/// <item>Audience, issuer and claim shape re-asserted on the VALIDATED token.</item>
/// <item>Replay LAST. Burning a <c>jti</c> is a side effect, and side effects must not be
/// reachable by an unauthenticated caller: if the replay check ran first, anyone could
/// pre-burn a <c>jti</c> they guessed and lock a legitimate advisor out.</item>
/// </list>
///
/// Every refusal returns the SAME message. The endpoint is an unauthenticated oracle
/// otherwise — "expired" versus "wrong audience" versus "unknown key" tells an attacker
/// which part of a forgery to fix next. The specific reason is logged, never returned.
///
/// One validator serves two endpoints, told apart by <see cref="AssertionKind"/>: the
/// delegated one (advisors, gated by DelegatedAccess:Enabled) and the central one (a tenant's
/// own users signing in at my.microting.com, gated by Identity:Mode Shadow or Central). Both
/// trust the same portal key; the <c>kind</c> claim is what stops one being replayed at the
/// other.
/// </summary>
public sealed class DelegatedAssertionValidator(
    IOptionsMonitor<DelegatedAccessOptions> options,
    IOptionsMonitor<IdentityModeOptions> identityOptions,
    ISiteAddressProvider siteAddress,
    IHttpClientFactory httpClientFactory,
    IMemoryCache cache,
    ILogger<DelegatedAssertionValidator> logger) : IDelegatedAssertionValidator
{
    /// <summary>Central-login issuer when DelegatedAccess:Issuer is not set.</summary>
    public static readonly string DefaultCentralIssuer = "https://my.microting.com";

    /// <summary>Central-login JWKS when DelegatedAccess:JwksUri is not set.</summary>
    public static readonly string DefaultCentralJwksUri =
        "https://my.microting.com/api/my-microting-pn/delegated/.well-known/jwks.json";

    /// <summary>The single, uniform refusal. See the class remarks: no oracle.</summary>
    private const string RejectedMessage = "DelegatedAssertionRejected";

    private const string JwksCachePrefix = "DelegatedAccess:Jwks:";
    private const string JwksCooldownPrefix = "DelegatedAccess:JwksAttemptedAt:";
    private const string JtiCachePrefix = "DelegatedAccess:Jti:";
    private const string CustomerNoCachePrefix = "CentralLogin:CustomerNo:";
    private static readonly TimeSpan CustomerNoCacheDuration = TimeSpan.FromMinutes(5);

    /// <summary>Longest attacker-controlled value written to a log line.</summary>
    private const int MaxLoggedValueChars = 128;

    /// <summary>A sign-in assertion is a handful of small claims. Anything larger is not
    /// one, and refusing it early keeps a megabyte POST from reaching the JWT parser.</summary>
    private const int MaxTokenChars = 8 * 1024;

    /// <summary>A JWKS with a plausible number of keys is a few kilobytes. The bound stops
    /// a compromised or impersonated endpoint from streaming us out of memory.</summary>
    private const int MaxJwksBytes = 256 * 1024;

    private static readonly TimeSpan JwksCacheDuration = TimeSpan.FromMinutes(10);

    /// <summary>
    /// Minimum interval between OUTBOUND attempts to the JWKS endpoint. Set BEFORE each
    /// attempt and honoured whatever the attempt's outcome, so a portal that is down does
    /// not cost one outbound request — each holding <see cref="JwksFetchTimeout"/> — per
    /// inbound token. Without that, an unauthenticated caller drives the amplification
    /// simply by posting rubbish repeatedly.
    ///
    /// It is cleared again after a successful COLD-START fetch, and only then: those keys
    /// are now cached for <see cref="JwksCacheDuration"/>, so there is nothing left to
    /// rate-limit, and the one forced refetch that genuine key rotation needs must not be
    /// blocked by our own successful cold start.
    /// </summary>
    private static readonly TimeSpan JwksFetchCooldown = TimeSpan.FromSeconds(30);

    /// <summary>The JWKS fetch happens inside a sign-in request. HttpClient's default
    /// 100 seconds would hang the caller; fail closed quickly instead.</summary>
    private static readonly TimeSpan JwksFetchTimeout = TimeSpan.FromSeconds(10);

    /// <summary>How long a caller waits for someone else's in-flight fetch before giving
    /// up and failing closed. Longer than <see cref="JwksFetchTimeout"/> on purpose: a
    /// waiter that gave up sooner than the fetch it is waiting on would fail a sign-in
    /// that was about to have its keys.</summary>
    private static readonly TimeSpan JwksFetchGateWait = TimeSpan.FromSeconds(15);

    /// <summary>
    /// One fetch per JWKS endpoint in flight at a time, process-wide. Without this,
    /// N CONCURRENT tokens bearing unknown <c>kid</c>s each pass the cooldown check before
    /// any of them has set it, and all N reach the portal: the rate limit above only binds
    /// sequential callers. Waiters reuse whatever the winner put in the cache.
    ///
    /// Keyed by the configured JwksUri, which is configuration and not caller input, so
    /// the dictionary holds one entry per tenant and cannot be grown by an attacker.
    /// </summary>
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> FetchGates = new();

    /// <summary>
    /// Upper bound on an assertion's REMAINING lifetime. The spec says minutes, not hours.
    /// This is not pedantry: the replay cache must retain a <c>jti</c> for as long as the
    /// token stays acceptable, so an absurdly long-lived assertion would otherwise pin
    /// memory, and capping the retention WITHOUT capping the lifetime would open a replay
    /// window after the entry expired. Capping both keeps the two in lockstep.
    /// </summary>
    private static readonly TimeSpan MaxAssertionLifetime = TimeSpan.FromHours(24);

    /// <summary>
    /// The same bound for a central assertion, which the portal mints for 120 seconds. A
    /// central assertion is a password-equivalent for one of the tenant's own users, so it
    /// gets the tight bound its contract allows rather than the delegated one.
    /// </summary>
    private static readonly TimeSpan MaxCentralAssertionLifetime = TimeSpan.FromMinutes(5);

    private const int ProfileTextMaxChars = 128;

    /// <summary>
    /// Serialises the replay check-and-reserve. <see cref="IMemoryCache"/> has no atomic
    /// add, so a bare TryGetValue-then-Set lets two concurrent requests carrying the SAME
    /// <c>jti</c> both observe "not seen" and both succeed — which is exactly the replay
    /// the cache exists to stop.
    ///
    /// Static because the validator is registered per request: an instance lock would
    /// guard nothing. Process-local, therefore: a multi-replica tenant can still admit one
    /// replay per replica. Closing that needs a shared store (the database or Redis) and
    /// is out of scope here; it is recorded as a known limitation.
    /// </summary>
    private static readonly object ReplayGate = new();

    /// <summary>
    /// What one kind of assertion is checked against: the trust anchor (issuer and JWKS),
    /// this tenant's audience, the allowed skew and the lifetime cap.
    /// </summary>
    private sealed record TrustSettings(
        string Issuer, string JwksUri, string Audience, int ClockSkewSeconds, TimeSpan MaxLifetime);

    public Task<OperationDataResult<DelegatedAssertion>> ValidateAsync(string rawToken, CancellationToken ct)
        => ValidateAsync(rawToken, AssertionKind.Delegated, ct);

    public async Task<OperationDataResult<DelegatedAssertion>> ValidateAsync(
        string rawToken, AssertionKind expected, CancellationToken ct)
    {
        // The outermost fail-closed net. Nothing below is allowed to surface an exception
        // to the endpoint: a 500 from a malformed token is both an oracle and a DoS.
        try
        {
            return await ValidateCoreAsync(rawToken, expected, ct);
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "{Expected} assertion refused: unexpected error during validation.", expected);
            return Rejected();
        }
    }

    /// <summary>
    /// The settings for <paramref name="expected"/>, or null when that kind is switched off
    /// or cannot be configured safely on this tenant.
    ///
    /// Read per request, never captured: every value must follow the DB without a restart.
    /// The JWKS cache key includes JwksUri, so a changed URI misses the old keys.
    /// </summary>
    private async Task<TrustSettings> ResolveTrustSettingsAsync(AssertionKind expected)
    {
        var opts = options.CurrentValue;

        if (expected == AssertionKind.Central)
        {
            var identity = identityOptions.CurrentValue;
            if (identity.ParsedMode is not (IdentityMode.Shadow or IdentityMode.Central))
            {
                logger.LogDebug("Central assertion refused: central login is not enabled on this tenant.");
                return null;
            }

            // The audience is the tenant's own customer number, resolved exactly as the
            // portal client resolves the user name of its credential.
            var customerNo = await ResolveCustomerNoCachedAsync(identity, opts);
            if (customerNo == null)
            {
                logger.LogError("Central login is enabled but this tenant's customer number cannot be resolved. Refusing every central assertion.");
                return null;
            }

            return new TrustSettings(
                string.IsNullOrWhiteSpace(opts.Issuer) ? DefaultCentralIssuer : opts.Issuer,
                string.IsNullOrWhiteSpace(opts.JwksUri) ? DefaultCentralJwksUri : opts.JwksUri,
                customerNo.Value.ToString(CultureInfo.InvariantCulture),
                opts.ClockSkewSeconds,
                MaxCentralAssertionLifetime);
        }

        if (!opts.Enabled)
        {
            logger.LogDebug("Delegated assertion refused: delegated access is disabled on this tenant.");
            return null;
        }

        if (string.IsNullOrWhiteSpace(opts.Issuer)
            || string.IsNullOrWhiteSpace(opts.JwksUri)
            || string.IsNullOrWhiteSpace(opts.Audience))
        {
            // Enabled but half-configured is the dangerous state: an empty ValidAudience
            // or ValidIssuer would otherwise be compared against and could be matched.
            logger.LogError("Delegated access is enabled but Issuer, JwksUri or Audience is not configured. Refusing every assertion.");
            return null;
        }

        return new TrustSettings(opts.Issuer, opts.JwksUri, opts.Audience, opts.ClockSkewSeconds, MaxAssertionLifetime);
    }

    /// <summary>
    /// <see cref="TenantCustomerNumber.ResolveAsync"/>, cached briefly. Its last fallback reads
    /// the site address from the database, which an anonymous caller must not be able to
    /// trigger on every POST. The key carries the two configured values, so a changed
    /// Identity:CustomerNo or DelegatedAccess:Audience is picked up at once; a failure is
    /// cached too (as 0), for the same reason.
    /// </summary>
    private async Task<int?> ResolveCustomerNoCachedAsync(IdentityModeOptions identity, DelegatedAccessOptions delegated)
    {
        var key = $"{CustomerNoCachePrefix}{identity.CustomerNo}|{delegated.Audience}";
        if (!cache.TryGetValue(key, out int customerNo))
        {
            customerNo = await TenantCustomerNumber.ResolveAsync(identity, delegated, siteAddress) ?? 0;
            cache.Set(key, customerNo, new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = CustomerNoCacheDuration });
        }

        return customerNo > 0 ? customerNo : null;
    }

    private async Task<OperationDataResult<DelegatedAssertion>> ValidateCoreAsync(
        string rawToken, AssertionKind expected, CancellationToken ct)
    {
        // Size first: resolving the central audience can read the site address from the
        // database, which an anonymous megabyte POST must not reach.
        if (string.IsNullOrWhiteSpace(rawToken) || rawToken.Length > MaxTokenChars)
        {
            logger.LogDebug("{Expected} assertion refused: missing or oversized token.", expected);
            return Rejected();
        }

        var trust = await ResolveTrustSettingsAsync(expected);
        if (trust == null)
        {
            return Rejected();
        }

        var handler = new JwtSecurityTokenHandler
        {
            // Keep the wire claim names. Inbound mapping would rewrite "sub" to the long
            // WS-Federation URI and make the claim reads below quietly wrong.
            MapInboundClaims = false,
            MaximumTokenSizeInBytes = MaxTokenChars
        };

        if (!handler.CanReadToken(rawToken))
        {
            logger.LogDebug("{Expected} assertion refused: not a readable JWS.", expected);
            return Rejected();
        }

        JwtSecurityToken unverified;
        try
        {
            unverified = handler.ReadJwtToken(rawToken);
        }
        catch (Exception e)
        {
            // e.Message can quote the raw token segment, so it is sanitised and the exception object is not logged.
            logger.LogDebug("{Expected} assertion refused: unparseable token: {Reason}", expected, ForLog(e.Message));
            return Rejected();
        }

        // ALGORITHM PINNING, before anything else trusts a byte of this token.
        //
        // This single comparison is what defeats both classic JWT forgeries:
        //   * alg=none  — a token with no signature at all;
        //   * algorithm substitution — an HS256 token whose "shared secret" is the RSA
        //     PUBLIC key, which is published and therefore known to the attacker.
        // Ordinal, and against exactly one value. ValidAlgorithms below says the same
        // thing to the library, and the key set is filtered to asymmetric keys: three
        // independent barriers, because this is the one check that must never be missed.
        if (!string.Equals(unverified.Header.Alg, SecurityAlgorithms.RsaSha256, StringComparison.Ordinal))
        {
            logger.LogWarning("{Expected} assertion refused: algorithm {Algorithm} is not permitted.", expected, ForLog(unverified.Header.Alg));
            return Rejected();
        }

        var keys = await ResolveCandidateKeysAsync(trust, unverified.Header.Kid, ct);
        if (keys == null || keys.Count == 0)
        {
            return Rejected();
        }

        var validationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = trust.Issuer,
            ValidateAudience = true,
            ValidAudience = trust.Audience,
            ValidateLifetime = true,
            RequireExpirationTime = true,
            RequireSignedTokens = true,
            ValidateIssuerSigningKey = true,
            ClockSkew = TimeSpan.FromSeconds(Math.Max(0, trust.ClockSkewSeconds)),
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            // The ONLY source of keys is the portal's JWKS. No configured fallback key, no
            // "issuer signing key" from anywhere else, and emphatically not this tenant's
            // own symmetric EformTokenOptions:SigningKey.
            IssuerSigningKeyResolver = (_, _, _, _) => keys,
            TryAllIssuerSigningKeys = true
        };

        JwtSecurityToken jwt;
        try
        {
            handler.ValidateToken(rawToken, validationParameters, out var validated);
            jwt = validated as JwtSecurityToken;
        }
        catch (Exception e)
        {
            // Signature, issuer, audience, lifetime and algorithm failures all land here.
            logger.LogWarning("{Expected} assertion refused: {Reason}", expected, ForLog(e.Message));
            return Rejected();
        }

        if (jwt == null)
        {
            logger.LogWarning("{Expected} assertion refused: validated token was not a JWS.", expected);
            return Rejected();
        }

        // Re-assert on the VALIDATED token rather than trusting the pre-parse above.
        if (!string.Equals(jwt.Header.Alg, SecurityAlgorithms.RsaSha256, StringComparison.Ordinal)
            || !string.Equals(jwt.Issuer, trust.Issuer, StringComparison.Ordinal))
        {
            logger.LogWarning("{Expected} assertion refused: algorithm or issuer changed between parse and validation.", expected);
            return Rejected();
        }

        // SINGLE audience, exactly. The library's audience check passes when ANY entry
        // matches, so a multi-audience assertion minted for {1043, 1054} would be accepted
        // at both — which is precisely the cross-tenant replay the design forbids.
        var audiences = jwt.Audiences?.ToList() ?? [];
        if (audiences.Count != 1 || !string.Equals(audiences[0], trust.Audience, StringComparison.Ordinal))
        {
            logger.LogWarning("{Expected} assertion refused: audience is not exactly this tenant.", expected);
            return Rejected();
        }

        var subject = jwt.Subject;
        if (string.IsNullOrWhiteSpace(subject))
        {
            logger.LogWarning("{Expected} assertion refused: no sub claim.", expected);
            return Rejected();
        }

        var jwtId = jwt.Id;
        if (string.IsNullOrWhiteSpace(jwtId))
        {
            // No jti means no replay defence, so an assertion without one is worthless to
            // us however well it is signed.
            logger.LogWarning("{Expected} assertion refused: no jti claim.", expected);
            return Rejected();
        }

        // KIND. A delegated assertion predates the claim, so for it "absent" means
        // delegated; a central one must say so. Ordinal and exact: "Central" is not "central".
        var expectedKind = expected == AssertionKind.Central
            ? DelegatedAssertionClaims.CentralKind
            : DelegatedAssertionClaims.DelegatedKind;
        var kind = ClaimOrEmpty(jwt, DelegatedAssertionClaims.Kind);
        var kindMatches = string.Equals(kind, expectedKind, StringComparison.Ordinal)
                          || (expected == AssertionKind.Delegated && kind.Length == 0);
        if (!kindMatches)
        {
            logger.LogWarning("{Expected} assertion refused: kind {Kind} does not belong at this endpoint.",
                expected, ForLog(kind));
            return Rejected();
        }

        var roleTemplate = ClaimOrEmpty(jwt, DelegatedAssertionClaims.RoleTemplate);
        var tenantUserId = 0;
        if (expected == AssertionKind.Central)
        {
            // A central assertion names the linked local user and never a role: the role
            // is whatever the tenant already gave that user.
            if (roleTemplate.Length > 0)
            {
                logger.LogWarning("Central assertion refused: it carries a role_template claim.");
                return Rejected();
            }

            if (!int.TryParse(ClaimOrEmpty(jwt, DelegatedAssertionClaims.TenantUserId),
                    NumberStyles.None, CultureInfo.InvariantCulture,
                    out tenantUserId)
                || tenantUserId <= 0)
            {
                logger.LogWarning("Central assertion refused: no valid tuid claim.");
                return Rejected();
            }
        }
        else if (string.IsNullOrWhiteSpace(roleTemplate))
        {
            // REQUIRED, and loudly so. These claim names are this repository's own
            // invention and the portal that mints them lives elsewhere, so a mismatch
            // ("role", "roleTemplate", a typo) would otherwise degrade silently to "" —
            // and the sign-in service trusts this result completely, turning an empty
            // string into whatever its default permissions are, on a customer's tenant.
            // Failing here makes any mismatch show up at the first integration sign-in
            // instead of as a quiet over-grant in production.
            logger.LogWarning("{Expected} assertion refused: no role_template claim.", expected);
            return Rejected();
        }

        var state = ClaimOrEmpty(jwt, DelegatedAssertionClaims.State);
        if (string.IsNullOrWhiteSpace(state))
        {
            // REQUIRED, and for the same reason jti is: without it there is no defence at
            // all against a link an attacker simply sends to a victim. The value is the
            // tenant's own, generated in the browser before the portal was contacted, so
            // only a browser that ASKED for this sign-in can echo it. The comparison itself
            // necessarily happens there, but the check that one exists belongs here too:
            // this endpoint is public, and "the client will check it" is not a defence a
            // server gets to rely on.
            logger.LogWarning("{Expected} assertion refused: no state claim.", expected);
            return Rejected();
        }

        if (jwt.ValidTo == DateTime.MinValue)
        {
            logger.LogWarning("{Expected} assertion refused: no exp claim.", expected);
            return Rejected();
        }

        var expiresAt = new DateTimeOffset(DateTime.SpecifyKind(jwt.ValidTo, DateTimeKind.Utc));
        var skew = TimeSpan.FromSeconds(Math.Max(0, trust.ClockSkewSeconds));

        if (expiresAt - DateTimeOffset.UtcNow > trust.MaxLifetime)
        {
            logger.LogWarning("{Expected} assertion refused: lifetime exceeds {MaxMinutes} minutes.",
                expected, trust.MaxLifetime.TotalMinutes);
            return Rejected();
        }

        // REPLAY — last, and atomic. Retained until the assertion stops being acceptable,
        // which is exp PLUS the skew the lifetime check itself allows; retaining only to
        // exp would leave a skew-wide window in which a spent assertion works again.
        if (!TryConsumeJwtId(trust, jwtId, expiresAt + skew))
        {
            logger.LogWarning("{Expected} assertion refused: jti {JwtId} has already been used.", expected, ForLog(jwtId));
            return Rejected();
        }

        var assertion = new DelegatedAssertion(
            subject,
            DelegatedProfile.Clean(ClaimOrEmpty(jwt, DelegatedAssertionClaims.DisplayName), ProfileTextMaxChars),
            roleTemplate,
            jwtId,
            expiresAt,
            state,
            DelegatedProfile.Clean(ClaimOrEmpty(jwt, DelegatedAssertionClaims.CustomerName), ProfileTextMaxChars),
            DelegatedProfile.NormaliseLocale(ClaimOrEmpty(jwt, DelegatedAssertionClaims.Locale)),
            DelegatedProfile.NormaliseTheme(ClaimOrEmpty(jwt, DelegatedAssertionClaims.Theme)),
            DelegatedProfile.NormaliseTimeZone(ClaimOrEmpty(jwt, DelegatedAssertionClaims.TimeZone)),
            expectedKind,
            tenantUserId);

        logger.LogInformation(
            "{Expected} assertion accepted for subject {Subject} (jti {JwtId}, expires {ExpiresAt:o}).",
            expected, ForLog(subject), ForLog(jwtId), expiresAt);

        return new OperationDataResult<DelegatedAssertion>(true, assertion);
    }

    /// <summary>
    /// Reserves <paramref name="jwtId"/>, returning false if it was already spent.
    /// The check and the reservation happen under one lock, so two concurrent requests
    /// carrying the same assertion cannot both pass.
    /// </summary>
    private bool TryConsumeJwtId(TrustSettings trust, string jwtId, DateTimeOffset retainUntil)
    {
        var key = $"{JtiCachePrefix}{trust.Issuer}|{trust.Audience}|{jwtId}";

        lock (ReplayGate)
        {
            if (cache.TryGetValue(key, out _))
            {
                return false;
            }

            cache.Set(key, true, new MemoryCacheEntryOptions { AbsoluteExpiration = retainUntil });
            return true;
        }
    }

    /// <summary>
    /// The portal's published keys that could have signed a token with this
    /// <paramref name="kid"/>, or null if no usable key could be obtained.
    ///
    /// At most ONE outbound request leaves this method, and every outbound request — the
    /// cold-start fetch and the unknown-<c>kid</c> refetch alike — goes through the same
    /// gate, which both coalesces concurrent callers and rate-limits sequential ones.
    /// </summary>
    private async Task<List<SecurityKey>> ResolveCandidateKeysAsync(TrustSettings trust, string kid, CancellationToken ct)
    {
        var cached = GetCachedKeys(trust);
        if (cached != null)
        {
            var hit = SelectKeys(cached, kid);
            if (hit.Count > 0)
            {
                return hit;
            }
        }

        // Either nothing is cached, or what is cached does not know this kid. Both need
        // the portal, and both are reachable by an unauthenticated caller, so both go
        // through the gate.
        var fresh = await FetchThroughGateAsync(trust, cached, ct);
        if (fresh == null)
        {
            return null;
        }

        var candidates = SelectKeys(fresh, kid);
        if (candidates.Count == 0)
        {
            logger.LogWarning("Assertion refused: no published key matches kid {Kid}.", ForLog(kid));
            return null;
        }

        return candidates;
    }

    /// <summary>
    /// Obtains a key set newer than <paramref name="staleSnapshot"/>, or null.
    ///
    /// Exactly one caller per JWKS endpoint may be inside the gate, so N concurrent
    /// validations produce ONE outbound request and the rest reuse its result. The
    /// cooldown is written before the attempt, so a failed, slow or rubbish answer costs
    /// the next caller its attempt just as a successful one would.
    /// </summary>
    private async Task<IList<SecurityKey>> FetchThroughGateAsync(
        TrustSettings trust, IList<SecurityKey> staleSnapshot, CancellationToken ct)
    {
        var gate = FetchGates.GetOrAdd(trust.JwksUri, _ => new SemaphoreSlim(1, 1));
        var acquired = false;

        try
        {
            acquired = await gate.WaitAsync(JwksFetchGateWait, ct);
            if (!acquired)
            {
                logger.LogWarning("Assertion refused: timed out waiting for the in-flight JWKS fetch.");
                return null;
            }

            // Whoever held the gate may have filled or refreshed the cache while we waited.
            // Anything that is not the snapshot we came in with is news, and asking the
            // portal again for what we have just been handed would be the amplification
            // this gate exists to prevent.
            var afterWait = GetCachedKeys(trust);
            if (afterWait != null && !ReferenceEquals(afterWait, staleSnapshot))
            {
                return afterWait;
            }

            var cooldownKey = JwksCooldownPrefix + trust.JwksUri;
            if (cache.TryGetValue(cooldownKey, out _))
            {
                logger.LogWarning("Assertion refused: the JWKS endpoint was contacted moments ago.");
                return null;
            }

            cache.Set(cooldownKey, true,
                new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = JwksFetchCooldown });

            var keys = await FetchAndCacheKeysAsync(trust, ct);

            if (keys != null && staleSnapshot == null)
            {
                // A cold start that worked: the keys are now cached, so there is nothing
                // left to rate-limit here, and holding the cooldown would delay the one
                // refetch a genuine key rotation needs by up to JwksFetchCooldown.
                cache.Remove(cooldownKey);
            }

            return keys;
        }
        finally
        {
            if (acquired)
            {
                gate.Release();
            }
        }
    }

    /// <summary>The cached key set for this endpoint, or null if there is not a usable one.</summary>
    private IList<SecurityKey> GetCachedKeys(TrustSettings trust)
        => cache.TryGetValue(JwksCachePrefix + trust.JwksUri, out IList<SecurityKey> keys) && keys is { Count: > 0 }
            ? keys
            : null;

    /// <summary>
    /// Fetches, parses and caches the key set, or returns null. A failure is deliberately
    /// NOT cached as a negative result — the cooldown already bounds the retry rate, and
    /// caching the failure as well would turn a one-second blip into a longer outage than
    /// it needs to be.
    /// </summary>
    private async Task<IList<SecurityKey>> FetchAndCacheKeysAsync(TrustSettings trust, CancellationToken ct)
    {
        var json = await FetchJwksAsync(trust.JwksUri, ct);
        if (json == null)
        {
            // Unreachable, slow, too large or not 2xx. Fail the validation closed: there is
            // no fallback, and an unvalidated token is never accepted.
            return null;
        }

        IList<SecurityKey> keys;
        try
        {
            keys = new JsonWebKeySet(json).GetSigningKeys();
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "Could not parse the JWKS served by {JwksUri}.", trust.JwksUri);
            return null;
        }

        if (keys == null || keys.Count == 0)
        {
            logger.LogWarning("The JWKS served by {JwksUri} contains no usable signing key.", trust.JwksUri);
            return null;
        }

        cache.Set(JwksCachePrefix + trust.JwksUri, keys,
            new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = JwksCacheDuration });

        return keys;
    }

    /// <summary>Fetches the JWKS document, or null on any failure. Never throws.</summary>
    private async Task<string> FetchJwksAsync(string jwksUri, CancellationToken ct)
    {
        if (!Uri.TryCreate(jwksUri, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttps && !(uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback)))
        {
            // Plain HTTP to a remote host would let anyone on the path substitute the
            // signing keys, which defeats the entire validation. Loopback is allowed so a
            // developer can run a local portal.
            logger.LogError("DelegatedAccess:JwksUri must be an absolute https URI; got {JwksUri}.", jwksUri);
            return null;
        }

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(JwksFetchTimeout);

            var client = httpClientFactory.CreateClient();
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("JWKS endpoint {JwksUri} answered {StatusCode}.", jwksUri, (int)response.StatusCode);
                return null;
            }

            if (response.Content.Headers.ContentLength > MaxJwksBytes)
            {
                logger.LogWarning("JWKS endpoint {JwksUri} declared {Length} bytes, over the limit.",
                    jwksUri, response.Content.Headers.ContentLength);
                return null;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);

            // Bounded read: a declared Content-Length is the server's claim, not a promise.
            var buffer = new byte[MaxJwksBytes + 1];
            var total = 0;
            int read;
            while (total < buffer.Length
                   && (read = await stream.ReadAsync(buffer.AsMemory(total, buffer.Length - total), timeout.Token)) > 0)
            {
                total += read;
            }

            if (total > MaxJwksBytes)
            {
                logger.LogWarning("JWKS endpoint {JwksUri} served more than {Limit} bytes.", jwksUri, MaxJwksBytes);
                return null;
            }

            return Encoding.UTF8.GetString(buffer, 0, total);
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "Could not fetch the JWKS from {JwksUri}.", jwksUri);
            return null;
        }
    }

    /// <summary>
    /// The published keys that may be tried for this <paramref name="kid"/>.
    /// Symmetric entries are dropped: a JWKS that (by accident or by compromise) carried an
    /// "oct" key must never become a shared secret an HMAC token could be verified against.
    /// </summary>
    private static List<SecurityKey> SelectKeys(IList<SecurityKey> keys, string kid)
    {
        var asymmetric = keys.Where(IsAsymmetric).ToList();

        return string.IsNullOrEmpty(kid)
            ? asymmetric
            : asymmetric.Where(k => string.Equals(k.KeyId, kid, StringComparison.Ordinal)).ToList();
    }

    private static bool IsAsymmetric(SecurityKey key) => key switch
    {
        null => false,
        JsonWebKey jwk => jwk.Kty is JsonWebAlgorithmsKeyTypes.RSA or JsonWebAlgorithmsKeyTypes.EllipticCurve,
        AsymmetricSecurityKey => true,
        _ => false
    };

    /// <summary>
    /// A payload claim read by its WIRE name. <see cref="JwtSecurityToken.Claims"/> never
    /// applies inbound mapping, so "name" stays "name" here whatever the handler's
    /// mapping settings are.
    /// </summary>
    private static string ClaimOrEmpty(JwtSecurityToken jwt, string claimType)
        => jwt.Claims.FirstOrDefault(c => string.Equals(c.Type, claimType, StringComparison.Ordinal))?.Value ?? "";

    /// <summary>
    /// Renders an attacker-chosen value safe to put in a log line.
    ///
    /// <c>internal</c> rather than <c>private</c> so DelegatedSignInService logs the same
    /// <c>sub</c> and <c>jti</c> through the same sanitiser: a second copy would be a
    /// second thing to forget to fix. Assembly-internal, so it widens nothing outside
    /// eFormAPI.Web.
    ///
    /// A <c>jti</c>, <c>kid</c> or <c>alg</c> comes straight off the wire, and a newline in
    /// one of them forges a whole extra log entry in any line-oriented sink — which is how
    /// an audit trail stops being evidence. Control characters become U+FFFD and the value
    /// is truncated, so a megabyte claim cannot flood the log either.
    /// </summary>
    internal static string ForLog(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return "";
        }

        var truncated = value.Length > MaxLoggedValueChars
            ? value[..MaxLoggedValueChars] + "..."
            : value;

        var builder = new StringBuilder(truncated.Length);
        foreach (var c in truncated)
        {
            builder.Append(char.IsControl(c) ? '\uFFFD' : c);
        }

        return builder.ToString();
    }

    private static OperationDataResult<DelegatedAssertion> Rejected()
        => new(false, RejectedMessage);
}
