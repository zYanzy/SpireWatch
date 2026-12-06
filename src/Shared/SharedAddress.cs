namespace SpireWatch.Shared;

internal static class SharedAddress
{
    internal const int MaxLength = 2048;
    internal static readonly Uri DouyuRoom = new("https://www.douyu.com/6657");
    internal static readonly Uri BilibiliRoom = new("https://live.bilibili.com/1883358196");
    internal static readonly Uri[] LiveRooms = [DouyuRoom, BilibiliRoom];

    internal static bool IsValid(string? address) =>
        address is { Length: > 0 and <= MaxLength } && !address.Any(char.IsControl) &&
        Uri.TryCreate(address, UriKind.Absolute, out var uri) &&
        uri.Scheme is "http" or "https" && uri.UserInfo.Length == 0 && uri.Host.Length != 0;

    internal static Uri? FindLiveRoom(Uri page) =>
        Array.Find(LiveRooms, room => MatchesLiveRoom(page, room));

    internal static string FromPage(Uri page) =>
        FindLiveRoom(page)?.AbsoluteUri ?? page.AbsoluteUri;

    private static bool MatchesLiveRoom(Uri page, Uri room) =>
        page.Scheme == room.Scheme && page.Host == room.Host && page.Port == room.Port &&
        page.AbsolutePath.TrimEnd('/') == room.AbsolutePath;
}
