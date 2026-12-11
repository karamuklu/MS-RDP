using RdpYoneticisi.Models;
using RdpYoneticisi.UI;

namespace RdpYoneticisi.Services;

public sealed class RdpSessionManager
{
    private readonly Dictionary<Guid, RdpSessionView> _sessions = [];
    public IReadOnlyDictionary<Guid, RdpSessionView> Sessions => _sessions;
    public RdpSessionView GetOrCreate(ConnectionProfile profile, CredentialProtector protector)
    {
        if (_sessions.TryGetValue(profile.Id, out var existing)) return existing;
        var view = new RdpSessionView(profile, protector);
        _sessions[profile.Id] = view;
        return view;
    }
    public void Remove(Guid id)
    {
        if (!_sessions.Remove(id, out var view)) return;
        view.Disconnect();
        view.Dispose();
    }
    public void CloseAll()
    {
        foreach (var view in _sessions.Values) { view.Disconnect(); view.Dispose(); }
        _sessions.Clear();
    }
}
