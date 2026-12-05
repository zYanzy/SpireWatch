namespace SpireWatch.Mod;

internal sealed class RoomShareState
{
    private readonly Dictionary<ulong, string> _links = [];
    private readonly Dictionary<ulong, ulong> _lastRequests = [];

    internal ulong Revision { get; private set; }
    internal SharedPage[] Pages => _links.OrderBy(entry => entry.Key)
        .Select(entry => new SharedPage(entry.Key, entry.Value)).ToArray();
    internal ulong LastRequest(ulong player) => _lastRequests.GetValueOrDefault(player);

    internal bool SetPage(ulong player, string? address)
    {
        if (_links.GetValueOrDefault(player) == address)
        {
            return false;
        }

        if (address is null)
        {
            _links.Remove(player);
        }
        else
        {
            _links[player] = address;
        }
        Revision++;
        return true;
    }

    internal bool ApplyRequest(ulong player, ulong request, string? address)
    {
        if (request <= LastRequest(player))
        {
            return false;
        }
        _lastRequests[player] = request;
        return SetPage(player, address);
    }

    internal bool RetainPlayers(ulong host, IReadOnlySet<ulong> peers)
    {
        foreach (var player in _lastRequests.Keys.Where(player => !peers.Contains(player)).ToArray())
        {
            _lastRequests.Remove(player);
        }

        var departed = _links.Keys.Where(player => player != host && !peers.Contains(player)).ToArray();
        foreach (var player in departed)
        {
            _links.Remove(player);
        }
        if (departed.Length != 0)
        {
            Revision++;
        }
        return departed.Length != 0;
    }
}

internal sealed record SharedPage(ulong Owner, string Address);
