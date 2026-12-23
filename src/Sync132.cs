// Hallow Browser 1.32 - the reading list in sync (Settings > Sync > "Reading list", off by default).
//  - One record per saved page ("read:<hash of the address>"): address, title, when it was saved, read / unread and when it was read.
//    Saving, marking read / unread and removing go to your other PCs like bookmarks do (a removal leaves a tombstone); a page changed on
//    two PCs at once: the later change wins.
//  - A kind switched off on a PC passes through it (SyncOptions.PassThrough): that PC neither takes nor removes the other PCs' pages,
//    and doesn't remember them as known - so switching it on later merges both lists instead of reading the others' pages as deleted.
//  - Hallow Browser 1.31 and older don't know the reading list: they would remove it from the sync file. So it's opt-in, the switch says
//    so, and when a sync removes pages here the note offers Undo (they come back, as they were, and go out to the folder again).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace HallowBrowser
{
    public partial class BrowserSettings
    {
        [System.Runtime.Serialization.DataMember] public bool SyncReadingList;   // 1.32: OFF by default (older versions on another PC would remove it)
    }

    public partial class SyncInput
    {
        public List<ReadItem> Reading;   // 1.32: the reading list, when it syncs on this PC - else null (it passes through)
    }

    public static class SyncReading
    {
        static readonly JavaScriptSerializer js = new JavaScriptSerializer();
        public const string Kind = "read";
        public const int MaxTitle = 300, MaxUrl = 2048;
        public static string IdOf(string url) { using (var sha = SHA256.Create()) return "read:" + BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(url ?? "")), 0, 12).Replace("-", "").ToLowerInvariant(); }
        public static string Data(ReadItem x)
        {
            var t = x.Title == null ? null : x.Title.Length > MaxTitle ? x.Title.Substring(0, MaxTitle) : x.Title;
            return js.Serialize(new SortedDictionary<string, object>(StringComparer.Ordinal) { { "a", x.Added }, { "r", x.Read }, { "ra", x.Read ? x.ReadAt : null }, { "t", t }, { "u", x.Url } });
        }
        public static List<SyncRecord> Records(IEnumerable<ReadItem> items)
        {
            var res = new List<SyncRecord>(); var seen = new HashSet<string>();
            foreach (var x in items.Where(x => x != null && Omni.IsWeb(x.Url) && x.Url.Length <= MaxUrl))
                if (seen.Add(x.Url)) res.Add(new SyncRecord { Id = IdOf(x.Url), Kind = Kind, Data = Data(x) });
            return res;
        }
        public static ReadItem From(SyncRecord r)
        {
            try
            {
                if (r == null || r.Gone || r.Kind != Kind || r.Data == null) return null;
                var d = js.Deserialize<Dictionary<string, object>>(r.Data); object u, t, a, rd, ra;
                d.TryGetValue("u", out u); d.TryGetValue("t", out t); d.TryGetValue("a", out a); d.TryGetValue("r", out rd); d.TryGetValue("ra", out ra);
                var url = u as string; if (!Omni.IsWeb(url) || url.Length > MaxUrl || IdOf(url) != r.Id) return null;   // the id must be the address's own
                var read = rd is bool && (bool)rd;
                var title = t as string; if (title != null && title.Length > MaxTitle) title = title.Substring(0, MaxTitle);
                return new ReadItem { Url = url, Title = string.IsNullOrWhiteSpace(title) ? Omni.HostOf(url) : title, Added = a as string ?? DateTime.Now.ToString("s"), Read = read, ReadAt = read ? ra as string : null };
            }
            catch { return null; }
        }
        // the merged records -> this PC's list: newest saved first, at most ReadingList.Max
        public static List<ReadItem> FromRecords(IEnumerable<SyncRecord> rs)
        {
            return rs.Select(From).Where(x => x != null).GroupBy(x => x.Url).Select(g => g.First())
                .OrderByDescending(x => x.Added ?? "", StringComparer.Ordinal).ThenBy(x => x.Url, StringComparer.Ordinal).Take(ReadingList.Max).ToList();
        }
        // pages that were here before a sync and aren't after it
        public static List<ReadItem> Removed(List<ReadItem> before, List<ReadItem> after)
        {
            if (before == null || after == null) return new List<ReadItem>();
            var have = new HashSet<string>(after.Select(x => x.Url));
            return before.Where(x => x != null && !have.Contains(x.Url)).ToList();
        }
    }

    public partial class BrowserWindow
    {
        public bool ReadingSyncing { get { return S.SyncReadingList && !Private && !snap; } }
        HashSet<string> SyncPassThrough132() { return ReadingSyncing ? null : new HashSet<string> { SyncReading.Kind }; }
        public static int ReadingUndoOffers;   // tests
        public static string Clip132(string s, int n) { s = (s ?? "").Trim(); return s.Length <= n ? s : s.Substring(0, n - 1).TrimEnd() + "\u2026"; }
        void HookReadingSync132()
        {
            var me = this;
            ReadingList.Changed = () => { try { me.Dispatcher.BeginInvoke(new Action(() => { if (me.ReadingSyncing) me.SyncSoon(8); })); } catch { } };
        }
        // what sync brought in, into the list; true = a note with Undo was shown (pages were removed by another PC)
        bool ApplyReading132(List<ReadItem> before, List<ReadItem> now)
        {
            ReadingList.Replace(now);
            Side.RefreshNative();
            var gone = SyncReading.Removed(before, ReadingList.Items);
            if (gone.Count == 0) return false;
            ReadingUndoOffers++;
            ToastWith("Synced: another PC removed " + (gone.Count == 1 ? "\"" + Clip132(gone[0].Title ?? gone[0].Url, 40) + "\"" : gone.Count + " pages") + " from the reading list.", 10,
                Tuple.Create<string, string, Action>("Undo", "rotate-left", () =>
                {
                    var n = ReadingList.Restore(gone); Side.RefreshNative(); SyncSoon(3);
                    Toast(n == 1 ? "Put the page back in the reading list." : "Put " + n + " pages back in the reading list.", 4);
                }));
            return true;
        }

        // --snap: the reading list after another PC removed two pages, with the note and its Undo (made-up pages; nothing saved)
        public void SnapReadingUndo132()
        {
            SnapSide("reading");
            ToastWith("Synced: another PC removed 2 pages from the reading list.", 10, Tuple.Create<string, string, Action>("Undo", "rotate-left", () => { }));
            // the note is a pop-up (not in the window's picture): drawn where it shows, under the page
            var child = toast.Child as FrameworkElement; toast.IsOpen = false; toast.Child = null;
            if (child != null)
            {
                child.HorizontalAlignment = HorizontalAlignment.Center; child.VerticalAlignment = VerticalAlignment.Bottom; child.Margin = new Thickness(0, 0, 0, 16);
                Grid.SetColumnSpan(child, 3); ContentGrid.Children.Add(child);
            }
        }

        // Settings > Sync: the 1.32 part
        public UIElement[] SyncSettings132()
        {
            var items = new List<UIElement>();
            items.Add(new Border { Height = 12 });
            items.Add(Ui.Switch("Reading list", "Off by default. Pages you saved for later, read or unread, on every PC. Turn it on when all your PCs have Hallow Browser 1.32 or newer - an older one removes the list from the sync file (pages removed by a sync can be put back with Undo).",
                S.SyncReadingList, v => { S.SyncReadingList = v; S.Save(); SyncSoon(2); }));
            return items.ToArray();
        }
    }
}
