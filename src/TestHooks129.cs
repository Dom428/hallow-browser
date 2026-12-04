// Hallow Browser 1.29 - developer test commands (only with HALLOW_BROWSER_TESTDIR, like the others): the smarter Hallow Keys list - search,
// another site's login (the question, then "Also use this login on <host>"), a login's "⋯" menu, the head's options, the row icons.
// Rows are picked with test-k6-pick (the same code a click runs). Nothing reported here is ever a password or code: copies are only
// described ("password (N characters)"), and in a test folder the real clipboard is never touched.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace HallowBrowser
{
    public static partial class TestHooks
    {
        static string V129(BrowserWindow w, string cmd, string arg)
        {
            string rest; var first = Split(arg, out rest);
            switch (cmd)
            {
                case "state":
                    return Program.OnUi(w, () =>
                    {
                        var k = w.Kf; var icons = new List<string>(); int mores = 0; string box = null;
                        if (k != null && k.Panel != null)
                        {
                            foreach (var b in k.Panel.Children.OfType<Button>())
                            {
                                var g = b.Content as Grid; if (g == null) continue;
                                if ((b.Tag as string) == "login" || (b.Tag as string) == "other") { var ic = g.Children.OfType<FrameworkElement>().FirstOrDefault(); icons.Add(ic == null ? "" : Convert.ToString(ic.Tag ?? "icon")); }
                                mores += g.Children.OfType<Button>().Count(x => (x.Tag as string) == "more");
                            }
                            if (k.SearchBox != null) box = k.SearchBox.Text;
                        }
                        return "ok " + js.Serialize(new Dictionary<string, object> {
                            { "open", k != null }, { "view", k == null ? null : k.View }, { "head", k == null ? null : k.Head }, { "searchable", k != null && k.Searchable }, { "searching", k != null && k.Searching },
                            { "query", k == null ? null : k.Query }, { "box", box }, { "hint", k == null ? null : k.Hint }, { "rows", w.KfRowsShown() }, { "icons", icons }, { "mores", mores },
                            { "last", BrowserWindow.Kf129Last }, { "searches", BrowserWindow.KfSearches }, { "crossFills", BrowserWindow.KfCrossFills }, { "alsoAdds", BrowserWindow.KfAlsoAdds },
                            { "notHeres", BrowserWindow.KfNotHeres }, { "menus", BrowserWindow.KfMenus }, { "openItems", BrowserWindow.KfOpenItems }, { "fills", BrowserWindow.KfFills },
                            { "copied", w.LastCopiedNote }, { "toast", w.LastToast }, { "actions", w.LastToastActions }, { "starts", KeysLink.Starts } });
                    });
                case "search":    // <query...>: as typing it into the search box (the box opens), then the search at once
                    return Async(w, async () =>
                    {
                        var k = w.Kf; if (k == null) return "error no list"; if (!k.Searchable) return "error not searchable";
                        if (!k.Searching) { k.Searching = true; w.KfRedraw(k, false); }
                        var q = (first + (rest.Length > 0 ? " " + rest : "")).Trim();
                        return "ok " + await w.KfSearchNow(k, q);
                    });
                case "type":      // <text>: type-to-search (a letter typed while you're in the list)
                    return Async(w, async () =>
                    {
                        var k = w.Kf; if (k == null) return "error no list"; if (!k.Searchable) return "error not searchable";
                        k.Query = (k.Query ?? "") + first; k.Searching = true; w.KfRedraw(k, false);
                        return "ok " + await w.KfSearchNow(k, k.Query);
                    });
                case "menu":      // <n>: the n-th row's "⋯"
                {
                    int n; if (!int.TryParse(first, out n)) return "error";
                    return Async(w, async () => { var k = w.Kf; if (k == null) return "error no list"; return "ok " + await w.KfMenu129(k, n); });
                }
                case "options":   // the head's "⋯"
                    return Program.OnUi(w, () => { var k = w.Kf; if (k == null || k.OnOptions == null) return "error no list"; k.OnOptions(); return "ok " + BrowserWindow.Kf129Last; });
                case "back":
                    return Program.OnUi(w, () => { var k = w.Kf; if (k == null || k.OnBack == null) return "error no list"; k.OnBack(); return "ok " + k.View; });
                case "press":     // <label...>: a button on the toast ("Also use this login on <host>", "Undo")
                {
                    var label = (first + (rest.Length > 0 ? " " + rest : "")).Trim();
                    return Program.OnUi(w, () => "ok " + w.PressToastAction(label));
                }
                case "forget":    // Hallow Keys' protocol is asked again (after the test swaps which Keys runs)
                    KeysLink.ForgetProto(); return "ok";
                case "clearcopy": return Program.OnUi(w, () => { w.LastCopiedNote = null; return "ok"; });
            }
            return "error unknown test command";
        }
    }
}
