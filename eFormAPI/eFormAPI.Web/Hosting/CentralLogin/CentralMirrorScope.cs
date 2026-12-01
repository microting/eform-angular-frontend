using System;
using System.Threading;

namespace eFormAPI.Web.Hosting.CentralLogin;

/// <summary>
/// "A change mirrored FROM my.microting.com is being applied." While active on the current
/// async flow, <see cref="CentralUserSyncInterceptor"/> pushes nothing, so a mirror is never
/// echoed back to central.
/// </summary>
public static class CentralMirrorScope
{
    private static readonly AsyncLocal<bool> Active = new();

    public static bool IsActive => Active.Value;

    /// <summary>Activates the flag for the current flow until the returned handle is disposed.</summary>
    public static IDisposable Enter()
    {
        var previous = Active.Value;
        Active.Value = true;
        return new Exit(previous);
    }

    private sealed class Exit(bool previous) : IDisposable
    {
        public void Dispose() => Active.Value = previous;
    }
}
