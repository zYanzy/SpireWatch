namespace SpireWatch.Shared;

internal static class SharedAddress
{
    internal const int MaxLength = 2048;
    internal static readonly Uri DouyuRoom = new("https://www.douyu.com/6657");

    internal static bool IsValid(string? address) =>
        address is { Length: > 0 and <= MaxLength } && !address.Any(char.IsControl) &&
        Uri.TryCreate(address, UriKind.Absolute, out var uri) &&
        uri.Scheme is "http" or "https" && uri.UserInfo.Length == 0 && uri.Host.Length != 0;

    internal static string FromPage(Uri page) =>
        page.Scheme == "https" && page.Host == DouyuRoom.Host && page.Port == DouyuRoom.Port &&
        page.AbsolutePath.TrimEnd('/') == DouyuRoom.AbsolutePath
            ? DouyuRoom.AbsoluteUri : page.AbsoluteUri;
}
