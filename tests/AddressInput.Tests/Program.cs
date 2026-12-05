using SpireWatch.Viewer;

var cases = new (string Text, string? Expected)[]
{
    ("https://www.douyu.com/6657", "https://www.douyu.com/6657"),
    ("bilibili.com", "https://bilibili.com/"),
    ("example.com/channel?q=cs2", "https://example.com/channel?q=cs2"),
    ("http://localhost:6543/test", "http://localhost:6543/test"),
    ("CS2 Major", "https://cn.bing.com/search?q=CS2%20Major"),
    ("  斗鱼 玩机器  ", "https://cn.bing.com/search?q=%E6%96%97%E9%B1%BC%20%E7%8E%A9%E6%9C%BA%E5%99%A8"),
    ("javascript:alert(1)", null),
    ("file:///C:/Windows", null),
    ("https://name:pass@example.com", null),
    ("  ", null),
};

foreach (var (text, expected) in cases)
{
    var actual = AddressInput.Resolve(text)?.AbsoluteUri;
    if (actual != expected)
    {
        throw new InvalidOperationException($"Address test failed for {text}. Expected {expected}; received {actual}.");
    }
}

if (!AddressInput.IsLiveRoom(new("https://www.douyu.com/6657?dyshid=0-")) ||
    AddressInput.IsLiveRoom(new("https://www.douyu.com/66570")))
{
    throw new InvalidOperationException("Douyu room identity test failed.");
}

Console.WriteLine($"{cases.Length} address tests and the Douyu room identity test passed.");
