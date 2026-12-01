using System;

namespace eFormAPI.Web.Infrastructure.Models.DelegatedAccess;

/// <summary>
/// A portal assertion that has been FULLY validated: signature, issuer, audience,
/// lifetime, algorithm and replay. It is only ever constructed on the success path, so
/// holding one of these is proof the checks passed — a caller is entitled to trust every
/// field without re-checking anything, and no partially validated instance is ever
/// returned.
/// </summary>
/// <param name="Subject">The portal's stable, never-reassigned identifier for the advisor
/// (<c>sub</c>). The ONLY safe key for the local principal: never key on email.</param>
/// <param name="DisplayName">The advisor's display name (<c>name</c>), for rendering
/// in the advisor's own session only; it is never stored. May be empty; it is never an
/// identifier.</param>
/// <param name="RoleTemplate">The role template the portal asserts (<c>role_template</c>).
/// Never empty: an assertion that omits it is refused rather than defaulted, because the
/// caller trusts this result completely and an empty template would silently become
/// somebody's default permission set on a customer's tenant.</param>
/// <param name="JwtId">The assertion's unique id (<c>jti</c>), already consumed by the
/// replay cache at the moment this record was produced.</param>
/// <param name="ExpiresAt">The assertion's own expiry (<c>exp</c>).</param>
/// <param name="State">The opaque value the TENANT generated before it sent the browser to
/// the portal, echoed back by the portal (<c>state</c>). Never empty: it is what makes the
/// flow tenant-initiated, so an assertion that omits it is one no browser on this tenant
/// can have asked for.</param>
/// <param name="CustomerName">The customer's name (<c>customer_name</c>), cleaned, or "".</param>
/// <param name="Locale">An ngx-translate language id (<c>locale</c>), shape-validated, or "".</param>
/// <param name="Theme">"light", "dark" or "" (<c>theme</c>).</param>
/// <param name="TimeZone">A resolvable time zone id (<c>timezone</c>), or "".</param>
/// <param name="Kind">"delegated" or "central" (<c>kind</c>): which flow the portal minted the
/// assertion for. The validator only returns the kind its caller asked for, so a delegated
/// assertion can never sign in centrally and vice versa.</param>
/// <param name="TenantUserId">For a central assertion, the local user id the portal's account
/// is linked to (<c>tuid</c>); always positive there. 0 for a delegated assertion.</param>
public sealed record DelegatedAssertion(
    string Subject, string DisplayName, string RoleTemplate, string JwtId, DateTimeOffset ExpiresAt,
    string State, string CustomerName = "", string Locale = "", string Theme = "", string TimeZone = "",
    string Kind = "delegated", int TenantUserId = 0);

/// <summary>
/// The claim names the portal mints and this tenant reads. The portal lives in another
/// repository, so these names are a wire contract: changing one here without changing it
/// there breaks every delegated sign-in in the fleet.
///
/// static readonly rather than const, for SonarC# S2339: a public const is baked into
/// every referencing assembly at compile time. Nothing needs these at compile time.
/// </summary>
public static class DelegatedAssertionClaims
{
    /// <summary>Stable advisor identifier. Required.</summary>
    public static readonly string Subject = "sub";

    /// <summary>Unique assertion id, the replay key. Required — without it there is no
    /// replay defence at all, so an assertion that omits it is refused.</summary>
    public static readonly string JwtId = "jti";

    /// <summary>Advisor display name, for rendering in the advisor's own session; it is
    /// never stored. Optional, and deliberately so: it is never an identifier and never
    /// drives a permission, so a missing one is a plainer session header rather than a
    /// security decision made on a guess.</summary>
    public static readonly string DisplayName = "name";

    /// <summary>
    /// The asserted role template. REQUIRED. These names are this repository's unilateral
    /// invention and the portal that mints them lives in another repository, so a mismatch
    /// — <c>role</c>, <c>roleTemplate</c>, a typo — must fail loudly at the first
    /// integration sign-in rather than degrade to "" and be read as a default.
    /// </summary>
    public static readonly string RoleTemplate = "role_template";

    /// <summary>
    /// The tenant's own single-use value, echoed back by the portal. REQUIRED.
    ///
    /// This is the login-CSRF defence, and the reason the flow is tenant-initiated: the
    /// browser generates the value on THIS origin, keeps it there, sends only its copy to
    /// the portal, and refuses an assertion that does not echo it. An attacker who mints
    /// nothing and merely replays a link to a victim cannot know the victim's value,
    /// because it never left the victim's origin.
    ///
    /// Requiring it SERVER-side as well is deliberate. The comparison itself can only
    /// happen in the browser that holds the value, but this endpoint is public, so an
    /// assertion that carries no state at all must die here rather than rely on a client
    /// to notice. The portal mints this as a raw short claim name and the validator reads
    /// raw claim names (MapInboundClaims = false), so no claim-type mapping is involved.
    /// </summary>
    public static readonly string State = "state";

    /// <summary>Customer name, for display. Optional.</summary>
    public static readonly string CustomerName = "customer_name";

    /// <summary>Advisor's language id. Optional.</summary>
    public static readonly string Locale = "locale";

    /// <summary>"light" or "dark". Optional.</summary>
    public static readonly string Theme = "theme";

    /// <summary>Advisor's time zone id. Optional.</summary>
    public static readonly string TimeZone = "timezone";

    /// <summary>
    /// The flow the assertion was minted for: "central" for central login. Absent or
    /// "delegated" on a delegated assertion, which predates the claim.
    /// </summary>
    public static readonly string Kind = "kind";

    /// <summary>The <see cref="Kind"/> value of a delegated assertion.</summary>
    public static readonly string DelegatedKind = "delegated";

    /// <summary>The <see cref="Kind"/> value of a central assertion.</summary>
    public static readonly string CentralKind = "central";

    /// <summary>The linked local user id, on a central assertion only. Required there.</summary>
    public static readonly string TenantUserId = "tuid";
}

/// <summary>
/// The flow an endpoint accepts an assertion for. Each endpoint asks for exactly one, and the
/// validator refuses an assertion of the other kind, so neither can be replayed at the other.
/// </summary>
public enum AssertionKind
{
    /// <summary><c>api/auth/delegated</c>: <c>kind</c> absent or "delegated", <c>role_template</c> required.</summary>
    Delegated,

    /// <summary><c>api/auth/central</c>: <c>kind</c> "central", a positive <c>tuid</c>, no <c>role_template</c>.</summary>
    Central
}
