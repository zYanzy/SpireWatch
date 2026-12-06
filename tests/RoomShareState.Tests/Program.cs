using SpireWatch.Mod;
using SpireWatch.Shared;

const ulong host = 1;
const ulong firstGuest = 2;
const ulong secondGuest = 3;
var room = new RoomShareState();
const string first = "https://example.com/";
const string second = "https://www.douyu.com/6657";

Expect(room.ApplyRequest(firstGuest, 1, first) && room.Pages is [{ Owner: firstGuest, Address: first }],
    "A guest can start sharing in an empty room.");
Expect(room.SetPage(host, second) && room.Pages.Length == 2, "The host can share a different site.");
Expect(room.ApplyRequest(secondGuest, 1, first) && room.Pages.Length == 3, "A second guest can also share.");
Expect(room.ApplyRequest(firstGuest, 2, second) && room.Pages.Length == 3 && room.Pages[1].Address == second,
    "Sharing another page replaces only the sender's link.");
Expect(room.ApplyRequest(firstGuest, 3, null) && room.Pages.Select(page => page.Owner).SequenceEqual([host, secondGuest]),
    "A guest can retract only their own link.");
Expect(!room.ApplyRequest(firstGuest, 1, first) && !room.ApplyRequest(firstGuest, 3, second) &&
       room.Pages.Length == 2 && room.LastRequest(firstGuest) == 3, "An older or duplicate request cannot reopen sharing.");
Expect(!room.ApplyRequest(firstGuest, 4, null) && room.LastRequest(firstGuest) == 4,
    "The host can acknowledge a retry that leaves the room unchanged.");
Expect(room.RetainPlayers(host, new HashSet<ulong> { firstGuest }) && room.Pages is [{ Owner: host }] &&
       room.LastRequest(secondGuest) == 0, "A disconnect removes only the departing guest.");
Expect(room.ApplyRequest(secondGuest, 1, second) && room.Pages.Length == 2,
    "A guest can start sharing again after reconnecting.");
Expect(room.ApplyRequest(secondGuest, 2, null) && room.SetPage(host, null) && room.Pages.Length == 0,
    "The room stops sharing when its last sharer stops.");
Expect(SharedAddress.IsValid("https://example.com/path?query=1#where") &&
       !SharedAddress.IsValid("file:///test") && !SharedAddress.IsValid("https://login:secret@example.com/") &&
       !SharedAddress.IsValid("https://example.com/\nquit") &&
       !SharedAddress.IsValid("https://example.com/" + new string('a', SharedAddress.MaxLength)),
    "Only bounded HTTP or HTTPS URLs without credentials can be shared.");
Expect(SharedAddress.FromPage(new Uri("https://www.douyu.com/6657?dyshid=local-value")) == second,
    "A Douyu 6657 share contains the public room URL.");
Expect(SharedAddress.FromPage(new Uri("https://live.bilibili.com/1883358196?live_from=82002&spm_id_from=333.337.top_right_bar_window_dynamic.content.click")) ==
       "https://live.bilibili.com/1883358196",
    "A Bilibili 1883358196 share contains the public room URL.");

Console.WriteLine("Thirteen room-sharing checks passed.");

static void Expect(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }
}
