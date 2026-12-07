// Hallow Browser 1.29.2 - developer test commands (only with HALLOW_BROWSER_TESTDIR, like the others): typing in the page's username box
// filters the list (real, trusted typing through DevTools input - the page's own "input" events), type-to-search in the list itself, the
// list on a login page with no logins for it, the question before copying another site's password / 2FA code. Nothing reported here is
// ever a password or code (copies are only described, the real clipboard is never touched in a test folder).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Controls;

namespace HallowBrowser
{
    public static partial class TestHooks
    {
        static string V1292(BrowserWindow w, string cmd, string arg)
        {
            string rest; var first = Split(arg, out rest);
            switch (cmd)
            {
                case "state":
                    return Program.OnUi(w, () =>
                    {
                        var k = w.Kf; string ph = null, box = null; var notes = new List<string>();
                        if (k != null && k.SearchBox != null)
                        {
                            box = k.SearchBox.Text;
                            var g = k.SearchBox.Parent as Grid; var t = g == null ? null : g.Children.OfType<TextBlock>().FirstOrDefault(x => (x.Tag as string) == "placeholder"); ph = t == null ? null : t.Text;
                        }
                        if (k != null && k.Panel != null) notes = k.Panel.Children.OfType<TextBlock>().Where(x => (x.Tag as string) == "note" || (x.Tag as string) == "section").Select(x => x.Text).ToList();
                        return "ok " + js.Serialize(new Dictionary<string, object> {
                            { "open", k != null && k.Panel != null }, { "view", k == null ? null : k.View }, { "head", k == null ? null : k.Head }, { "searching", k != null && k.Searching },
                            { "query", k == null ? null : k.Query }, { "box", box }, { "placeholder", ph }, { "noLogins", k != null && k.NoLogins }, { "boxTag", k == null || k.SearchBox == null ? null : k.SearchBox.Tag as string }, { "boxParent", k == null || k.SearchBox == null || k.SearchBox.Parent == null ? null : k.SearchBox.Parent.GetType().Name }, { "rows", w.KfRowsShown() }, { "lines", notes },
                            { "hint", k == null ? null : k.Hint }, { "pageTypes", BrowserWindow.KfPageTypes }, { "listTypes", BrowserWindow.KfListTypes }, { "emptyLists", BrowserWindow.KfEmptyLists },
                            { "asks", BrowserWindow.KfAsks }, { "last", BrowserWindow.Kf1292Last }, { "last129", BrowserWindow.Kf129Last }, { "shown", BrowserWindow.KfShown },
                            { "copied", w.LastCopiedNote }, { "toast", w.LastToast }, { "copies", BrowserWindow.PwCopies } });
                    });
                case "insert":    // <text...>: real typing into the page's focused box (DevTools Input.insertText - trusted input events)
                {
                    var text = (first + (rest.Length > 0 ? " " + rest : ""));
                    return Async(w, async () =>
                    {
                        var t = w.Active; if (t == null || t.Core == null) return "error no view";
                        foreach (var ch in text) { await t.Core.CallDevToolsProtocolMethodAsync("Input.insertText", js.Serialize(new Dictionary<string, object> { { "text", ch.ToString() } })); await Task.Delay(40); }
                        await Task.Delay(400);
                        return "ok";
                    });
                }
                case "backspace": // <n>: real Backspace presses in the page
                {
                    int n; if (!int.TryParse(first, out n)) n = 1;
                    return Async(w, async () =>
                    {
                        var t = w.Active; if (t == null || t.Core == null) return "error no view";
                        for (int i = 0; i < n; i++)
                            foreach (var type in new[] { "rawKeyDown", "keyUp" })
                            {
                                await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent", js.Serialize(new Dictionary<string, object> { { "type", type }, { "key", "Backspace" }, { "code", "Backspace" }, { "windowsVirtualKeyCode", 8 }, { "nativeVirtualKeyCode", 8 } }));
                                await Task.Delay(30);
                            }
                        await Task.Delay(400);
                        return "ok";
                    });
                }
                case "listtype":  // <text> [box]: a letter typed while the list has the keyboard (box = the list's own search box has it)
                    return Async(w, async () =>
                    {
                        var k = w.Kf; if (k == null) return "error no list";
                        var took = w.KfListTyped1292(k, first == "space" ? " " : first, rest.Trim() == "box");
                        if (took) await w.KfSearchNow(k, k.Query);
                        return "ok " + took;
                    });
            }
            return "error unknown test command";
        }
    }
}
