using System.Collections.Concurrent;
using System.Text.Json;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Platform;
using SpireWatch.Shared;
using STS2RitsuLib.Networking.Sidecar;

namespace SpireWatch.Mod;

internal sealed class RoomShare : IDisposable
{
    internal const int OhClipCount = 6;
    private const int MaxSharedPlayers = 8;
    // JSON can encode each character as a six-byte Unicode escape.
    private const int MaxEncodedPageBytes = SharedAddress.MaxLength * 6 + 128;
    private static readonly RitsuLibSidecarMessageDescriptor<bool> Query = new(
        ModEntry.Id, "shared-page-query-v2", _ => [1], bytes => bytes is [1]);

    private static readonly RitsuLibSidecarMessageDescriptor<ShareRequest?> SetPage = new(
        ModEntry.Id, "shared-page-set-v2", message => JsonSerializer.SerializeToUtf8Bytes(message),
        bytes => Decode<ShareRequest>(bytes, MaxEncodedPageBytes));

    private static readonly RitsuLibSidecarMessageDescriptor<ShareSnapshot?> State = new(
        ModEntry.Id, "shared-page-state-v2", message => JsonSerializer.SerializeToUtf8Bytes(message),
        bytes => Decode<ShareSnapshot>(bytes, MaxSharedPlayers * MaxEncodedPageBytes + 128));

    private static readonly RitsuLibSidecarMessageDescriptor<int> OhSound = new(
        ModEntry.Id, "oh-sound-v1", index => [(byte)index], bytes => bytes is [var value] ? value : -1);

    private readonly ConcurrentQueue<Action> _pending = new();
    private readonly IDisposable[] _subscriptions;
    private INetGameService? _service;
    private long _epoch = -1;
    private RoomShareState _hostState = new();
    private ShareSnapshot? _snapshot;
    private ShareRequest? _request;
    private ulong _requestNumber;
    private ulong _requestDeadline;
    private ulong _nextQuery;

    internal RoomShare()
    {
        _subscriptions =
        [
            RitsuLibSidecarEvents.OnSessionBound(e => _pending.Enqueue(() => Bind(e))),
            RitsuLibSidecarEvents.OnSessionUnbound(e => _pending.Enqueue(() => Unbind(e))),
            RitsuLibSidecarEvents.OnHandshakeCompleted(e => _pending.Enqueue(() =>
            {
                if (e.Epoch == _epoch)
                {
                    _nextQuery = 0;
                }
            })),
            RitsuLibSidecarTypedMessageRegistry.Subscribe(Query, context => EnqueueForSession(() =>
                ReceiveQuery(context.SenderNetId, context.IsHostIngest, context.Message))),
            RitsuLibSidecarTypedMessageRegistry.Subscribe(SetPage, context => EnqueueForSession(() =>
                ReceiveRequest(context.SenderNetId, context.IsHostIngest, context.Message))),
            RitsuLibSidecarTypedMessageRegistry.Subscribe(State, context => EnqueueForSession(() =>
                ReceiveState(context.SenderNetId, context.IsHostIngest, context.Message))),
            RitsuLibSidecarTypedMessageRegistry.Subscribe(OhSound, context => EnqueueForSession(() =>
                ReceiveOhSound(context.SenderNetId, context.IsHostIngest, context.Message))),
        ];
    }

    internal event Action? Changed;
    internal event Action<int>? OhSoundReceived;
    internal bool IsInRoom => _service is NetHostGameService { IsConnected: true } or NetClientGameService { IsConnected: true };
    internal bool HasRoomState => _service is NetHostGameService { IsConnected: true } || _snapshot is not null;
    internal ulong LocalPlayer => _service?.NetId ?? 0;
    internal IReadOnlyList<SharedPage> Pages => _service is NetHostGameService ? _hostState.Pages : _snapshot?.Pages ?? [];
    internal bool IsChangingShare => _request is not null;
    internal bool RequestTimedOut { get; private set; }

    internal string GetPlayerName(ulong player) =>
        player == LocalPlayer ? "你" : _service is { } service
            ? PlatformUtil.GetPlayerNameRaw(service.Platform, player) : $"玩家 {player}";

    internal void Update(ulong now)
    {
        while (_pending.TryDequeue(out var handle))
        {
            handle();
        }
        if (_service is { IsConnected: false })
        {
            Reset();
        }
        if (_service is NetHostGameService host)
        {
            var peers = host.ConnectedPeers.Select(peer => peer.peerId).ToHashSet();
            if (_hostState.RetainPlayers(host.NetId, peers))
            {
                Publish(host);
            }
        }
        else if (_service is NetClientGameService client && now >= _nextQuery)
        {
            if (_request is null)
            {
                _nextQuery = now + (_snapshot is null ? 2_000ul : 10_000ul);
                RitsuLibSidecarTypedMessageRegistry.SendToHost(client, Query, true);
            }
            else if (now >= _requestDeadline)
            {
                _request = null;
                RequestTimedOut = true;
                Changed?.Invoke();
            }
            else
            {
                _nextQuery = now + 1_000ul;
                RitsuLibSidecarTypedMessageRegistry.SendToHost(client, SetPage, _request);
            }
        }
    }

    internal bool Share(string? address, ulong now)
    {
        if (!IsInRoom || !HasRoomState || IsChangingShare || (address is not null && !SharedAddress.IsValid(address)))
        {
            return false;
        }
        RequestTimedOut = false;
        if (_service is NetHostGameService host)
        {
            if (_hostState.SetPage(host.NetId, address))
            {
                Publish(host);
            }
            else
            {
                Changed?.Invoke();
            }
        }
        else
        {
            _request = new(++_requestNumber, address);
            _requestDeadline = now + 8_000ul;
            _nextQuery = now + 1_000ul;
            RitsuLibSidecarTypedMessageRegistry.SendToHost(_service, SetPage, _request);
            Changed?.Invoke();
        }
        return true;
    }

    internal void SendOhSound(int clipIndex)
    {
        if (clipIndex is < 0 or >= OhClipCount)
        {
            return;
        }
        if (_service is NetHostGameService { IsConnected: true } host)
        {
            foreach (var peer in host.ConnectedPeers)
            {
                RitsuLibSidecarTypedMessageRegistry.SendToPeer(host, peer.peerId, OhSound, clipIndex);
            }
        }
        else if (_service is NetClientGameService { IsConnected: true } client)
        {
            RitsuLibSidecarTypedMessageRegistry.SendToHost(client, OhSound, clipIndex);
        }
    }

    private void EnqueueForSession(Action handle)
    {
        var epoch = RitsuLibSidecarSessionManager.Epoch;
        _pending.Enqueue(() =>
        {
            if (_epoch == epoch)
            {
                handle();
            }
        });
    }

    private void Bind(SidecarSessionBoundEvent binding)
    {
        if (binding.Epoch < _epoch || ReferenceEquals(_service, binding.NetService))
        {
            return;
        }
        _epoch = binding.Epoch;
        _service = binding.NetService;
        ClearState();
        ModEntry.Log($"Room bound; role={binding.NetService.Type}");
        Changed?.Invoke();
    }

    private void Unbind(SidecarSessionUnboundEvent binding)
    {
        if (binding.Epoch >= _epoch)
        {
            _epoch = binding.Epoch;
            Reset();
        }
    }

    private void Reset()
    {
        if (_service is null)
        {
            return;
        }
        _service = null;
        ClearState();
        ModEntry.Log("Room unbound.");
        Changed?.Invoke();
    }

    private void ClearState()
    {
        _hostState = new();
        _snapshot = null;
        _request = null;
        _requestNumber = 0;
        _nextQuery = 0;
        RequestTimedOut = false;
    }

    private void ReceiveQuery(ulong sender, bool isHostIngest, bool valid)
    {
        if (valid && isHostIngest && ConnectedHost(sender) is { } host)
        {
            SendState(host, sender);
        }
    }

    private void ReceiveRequest(ulong sender, bool isHostIngest, ShareRequest? request)
    {
        if (request is not { Number: > 0 } || !isHostIngest || ConnectedHost(sender) is not { } host ||
            (request.Address is not null && !SharedAddress.IsValid(request.Address)))
        {
            return;
        }
        if (_hostState.ApplyRequest(sender, request.Number, request.Address))
        {
            Publish(host);
        }
        else
        {
            SendState(host, sender);
        }
    }

    private NetHostGameService? ConnectedHost(ulong sender) =>
        _service is NetHostGameService { IsConnected: true } host &&
        host.ConnectedPeers.Any(peer => peer.peerId == sender) ? host : null;

    private void Publish(NetHostGameService host)
    {
        var pages = _hostState.Pages;
        foreach (var peer in host.ConnectedPeers)
        {
            SendState(host, peer.peerId, pages);
        }
        LogState("Host", _hostState.Revision, pages);
        Changed?.Invoke();
    }

    private void SendState(NetHostGameService host, ulong peer, SharedPage[]? pages = null) =>
        RitsuLibSidecarTypedMessageRegistry.SendToPeer(host, peer, State, new(
            _hostState.Revision, _hostState.LastRequest(peer), pages ?? _hostState.Pages));

    private void ReceiveState(ulong sender, bool isHostIngest, ShareSnapshot? state)
    {
        if (state?.Pages is not { Length: <= MaxSharedPlayers } pages || isHostIngest ||
            _service is not NetClientGameService { IsConnected: true } client || client.HostNetId != sender ||
            (_snapshot is { } previous && (state.Revision < previous.Revision ||
                (state.Revision == previous.Revision && state.AcceptedRequest <= previous.AcceptedRequest))) ||
            pages.Any(page => page is null || !SharedAddress.IsValid(page.Address)) ||
            pages.Select(page => page.Owner).Distinct().Count() != pages.Length)
        {
            return;
        }
        _snapshot = state;
        if (_request is { } pending && state.AcceptedRequest >= pending.Number)
        {
            _request = null;
        }
        _requestNumber = Math.Max(_requestNumber, state.AcceptedRequest);
        RequestTimedOut = false;
        LogState("Guest", state.Revision, pages);
        Changed?.Invoke();
    }

    private void ReceiveOhSound(ulong sender, bool isHostIngest, int clipIndex)
    {
        if (clipIndex is < 0 or >= OhClipCount)
        {
            return;
        }
        if (isHostIngest)
        {
            if (ConnectedHost(sender) is not { } host)
            {
                return;
            }
            foreach (var peer in host.ConnectedPeers)
            {
                if (peer.peerId != sender)
                {
                    RitsuLibSidecarTypedMessageRegistry.SendToPeer(host, peer.peerId, OhSound, clipIndex);
                }
            }
            OhSoundReceived?.Invoke(clipIndex);
        }
        else if (_service is NetClientGameService { IsConnected: true } client && client.HostNetId == sender)
        {
            OhSoundReceived?.Invoke(clipIndex);
        }
    }

    private void LogState(string role, ulong revision, SharedPage[] pages)
    {
        var own = Array.Exists(pages, page => page.Owner == LocalPlayer);
        ModEntry.Log($"{role} shared pages={pages.Length}; own={own}; revision={revision}");
    }

    private static T? Decode<T>(ReadOnlySpan<byte> bytes, int limit) where T : class
    {
        try
        {
            return bytes.Length <= limit ? JsonSerializer.Deserialize<T>(bytes) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public void Dispose()
    {
        foreach (var subscription in _subscriptions)
        {
            subscription.Dispose();
        }
    }

    private sealed record ShareRequest(ulong Number, string? Address);
    private sealed record ShareSnapshot(ulong Revision, ulong AcceptedRequest, SharedPage[] Pages);
}
