using SpireWatch.Shared;

namespace SpireWatch.Viewer;

internal static class AddressInput
{
    internal static readonly Uri LiveRoom = SharedAddress.DouyuRoom;

    internal static Uri? Resolve(string input)
    {
        var text = input.Trim();
        if (text.Length == 0)
        {
            return null;
        }
        if (text.Contains("://", StringComparison.Ordinal))
        {
            return Uri.TryCreate(text, UriKind.Absolute, out var absolute) && IsWeb(absolute)
                ? absolute : null;
        }

        if (!text.Any(char.IsWhiteSpace) && Uri.TryCreate("https://" + text, UriKind.Absolute, out var guessed) &&
            guessed.UserInfo.Length == 0 &&
            (guessed.Host.Contains('.') || guessed.HostNameType is UriHostNameType.IPv4 or UriHostNameType.IPv6 ||
             guessed.IsLoopback))
        {
            return guessed;
        }

        if (Uri.TryCreate(text, UriKind.Absolute, out var other) && !IsWeb(other))
        {
            return null;
        }
        return new Uri("https://cn.bing.com/search?q=" + Uri.EscapeDataString(text));
    }

    internal static bool IsWeb(Uri uri) =>
        uri.Scheme is "http" or "https" && uri.UserInfo.Length == 0 && uri.Host.Length != 0;

    internal static bool IsLiveRoom(Uri uri) =>
        uri.Scheme == "https" && uri.Host == LiveRoom.Host && uri.AbsolutePath.TrimEnd('/') == LiveRoom.AbsolutePath;
}
