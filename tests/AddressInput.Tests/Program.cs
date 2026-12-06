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

var douyuWithQuery = new Uri("https://www.douyu.com/6657?dyshid=0-");
var bilibiliRoom = new Uri("https://live.bilibili.com/1883358196");
var bilibiliWithQuery = new Uri("https://live.bilibili.com/1883358196?live_from=82002&spm_id_from=333.337.top_right_bar_window_dynamic.content.click");

if (!AddressInput.IsLiveRoom(douyuWithQuery) ||
    AddressInput.IsLiveRoom(new("https://www.douyu.com/66570")) ||
    !AddressInput.IsLiveRoom(bilibiliWithQuery) ||
    !AddressInput.IsLiveRoom(new("https://live.bilibili.com/1883358196/")) ||
    AddressInput.IsLiveRoom(new("https://live.bilibili.com/18833581960")))
{
    throw new InvalidOperationException("Live room identity test failed.");
}

if (AddressInput.LiveRooms.Length != 2 ||
    AddressInput.FindLiveRoom(douyuWithQuery)?.Address != AddressInput.LiveRoom ||
    AddressInput.FindLiveRoom(bilibiliWithQuery)?.Address != bilibiliRoom ||
    AddressInput.FindLiveRoom(new("https://example.com/")) is not null)
{
    throw new InvalidOperationException("Live room preset lookup test failed.");
}

if (!AddressInput.IsSameLiveRoom(AddressInput.LiveRoom, douyuWithQuery) ||
    !AddressInput.IsSameLiveRoom(bilibiliRoom, bilibiliWithQuery) ||
    AddressInput.IsSameLiveRoom(AddressInput.LiveRoom, bilibiliRoom) ||
    AddressInput.IsSameLiveRoom(new("https://example.com/"), new("https://example.com/")))
{
    throw new InvalidOperationException("Live room switching comparison test failed.");
}

Console.WriteLine($"{cases.Length} address tests and live room switching tests passed.");

var oh = new OhSoundSequence();
if (oh.ButtonLabel != "o" || oh.IsClimaxPlaying)
{
    throw new InvalidOperationException("Oh sound initial state test failed.");
}

for (var i = 0; i < OhSoundSequence.ClimaxIndex; i++)
{
    if (oh.TriggerLocal() != i || oh.ButtonLabel != "o" || oh.IsClimaxPlaying)
    {
        throw new InvalidOperationException($"Oh sound step {i + 1} test failed.");
    }
}

if (oh.TriggerLocal() != OhSoundSequence.ClimaxIndex || oh.ButtonLabel != "O" || !oh.IsClimaxPlaying)
{
    throw new InvalidOperationException("Oh sound climax activation test failed.");
}

var climaxGen = oh.Generation;
if (oh.CompleteClimax(climaxGen - 1) || oh.ButtonLabel != "O")
{
    throw new InvalidOperationException("Oh sound stale generation guard test failed.");
}

if (!oh.CompleteClimax(climaxGen) || oh.ButtonLabel != "o" || oh.IsClimaxPlaying)
{
    throw new InvalidOperationException("Oh sound climax completion test failed.");
}

// Interrupting the 6th sound mid-playback immediately reverts O -> o and loops to #1.
if (oh.ApplyRemote(-1) || oh.ApplyRemote(OhSoundSequence.ClipCount))
{
    throw new InvalidOperationException("Oh sound out-of-range remote guard test failed.");
}

if (!oh.ApplyRemote(OhSoundSequence.ClimaxIndex) || oh.ButtonLabel != "O")
{
    throw new InvalidOperationException("Oh sound remote climax test failed.");
}

var remoteClimaxGen = oh.Generation;
if (oh.TriggerLocal() != 0 || oh.ButtonLabel != "o" || oh.IsClimaxPlaying || oh.CompleteClimax(remoteClimaxGen))
{
    throw new InvalidOperationException("Oh sound interrupt-and-loop test failed.");
}

// Remote playback advances the shared sequence pointer for subsequent local clicks.
if (!oh.ApplyRemote(4) || oh.ButtonLabel != "o" || oh.TriggerLocal() != 5 || oh.ButtonLabel != "O")
{
    throw new InvalidOperationException("Oh sound remote-to-local sequence sync test failed.");
}

Console.WriteLine("Oh sound sequence tests passed.");
