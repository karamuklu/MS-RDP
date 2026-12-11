using System.Net.NetworkInformation;
using RdpYoneticisi.Models;

namespace RdpYoneticisi.Services;

public sealed class PingService
{
    public async Task<bool> IsReachableAsync(ConnectionProfile profile, CancellationToken token = default)
    {
        try
        {
            using var ping = new Ping();
            var reply = await ping.SendPingAsync(profile.Server, TimeSpan.FromMilliseconds(1200), cancellationToken: token);
            return reply.Status == IPStatus.Success;
        }
        catch { return false; }
    }
}
