// Hallow Browser 1.26 - developer test commands (only with HALLOW_BROWSER_TESTDIR, like the others): the inline suggestion list. The
// list's rows are read and picked through the same code a click on them runs (off-screen the list never opens on screen); clicks into
// the page go in as trusted DevTools input (test-k3-click). Nothing reported here is ever a password or code.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Controls;

namespace HallowBrowser
{
    public static partial class TestHooks
    {
        static string V126(BrowserWindow w, string cmd, string arg)
        {
            string rest; var first = Split(arg, out rest);
            switch (cmd)
            {
                case "state":   // the list (rows as "kind|title|sub"), counters, the settings
                    return Program.OnUi(w, () =>
                    {
                        var k = w.Kf;
                        return "ok " + js.Serialize(new Dictionary<string, object> {
                            { "open", k != null && k.Panel != null }, { "kind", k == null ? null : k.Kind }, { "head", k == null ? null : k.Head }, { "origin", k == null ? null : k.Origin },
                            { "rows", w.KfRowsShown() }, { "note", k == null ? null : k.Note }, { "shown", BrowserWindow.KfShown }, { "fills", BrowserWindow.KfFills }, { "auto", BrowserWindow.KfAutoFills },
                            { "gen", BrowserWindow.KfGenFills }, { "refused", BrowserWindow.KfRefused }, { "why", BrowserWindow.KfLastWhy }, { "toast", w.LastToast },
                            { "inline", w.S.KeysInline }, { "fillOnLoad", w.S.KeysFillOnLoad }, { "suggestGen", w.S.KeysSuggestGen }, { "locked", w.Active != null && w.Active.KeysLocked },
                            // 1.28.1: Keys not open - the key, the tip, starts (clicks), the wait for Keys
                            { "notOpen", w.Active != null && w.Active.KeysNotOpen }, { "keyShown", w.KeyButtonShown }, { "keyTip", w.KeyButtonTip }, { "tip", k == null ? null : k.Tip }, { "tipDone", w.S.KeysStartTipDone },
                            { "starts", KeysLink.Starts }, { "waits", BrowserWindow.KfWaits }, { "waitRefreshes", BrowserWindow.KfWaitRefreshes }, { "waitEnd", BrowserWindow.KfWaitEnd }, { "wait", k == null ? 0 : k.Wait } });
                    });
                case "tipdone":   // 1.28.1: "Got it" on the tip (the same code the button runs)
                    return Program.OnUi(w, () => { var k = w.Kf; if (k == null || k.OnTip == null) return "error no tip"; k.OnTip(); return "ok"; });
                case "keymenu":   // 1.28.1: the click on the key: the menu's lines and rows as text
                    return Program.OnUi(w, () =>
                    {
                        var st = Panels.Keys(w, null); if (st == null) return "error no tab";
                        var texts = new List<string>(); Walk(st.Panel, texts);
                        return "ok " + js.Serialize(new Dictionary<string, object> { { "texts", texts }, { "rows", st.Panel.Children.OfType<Button>().Select(b => b.Tag as string ?? "").ToList() } });
                    });
                case "keystart":  // 1.28.1: the key menu's "Open Hallow Keys", as a click on it
                    return Async(w, async () => { if (w.Active == null) return "error no tab"; if (!w.Active.KeysNotOpen) return "error not in the not-open state"; return "ok " + await w.KeyMenuStartKeys(w.Active); });
                case "pick":    // <n>: the n-th row, as a click on it (waits until the list has been still for the click guard)
                case "picknow": // <n>: the same, at once (a click right as the list appears must be ignored)
                {
                    int n; if (!int.TryParse(first, out n)) return "error";
                    return Async(w, async () =>
                    {
                        var k = w.Kf; if (k == null) return "error no list";
                        if (cmd == "pick") { var wait = KeysInline.ClickGuardMs + 60 - (DateTime.Now - k.ShownAt).TotalMilliseconds; if (wait > 0) await Task.Delay((int)wait); }
                        return "ok " + await w.KfPick(n);
                    });
                }
                case "close": return Program.OnUi(w, () => { w.KfClose(); return "ok"; });
                case "touch": return Program.OnUi(w, () => { if (w.Kf == null) return "error no list"; w.Kf.ShownAt = DateTime.Now; return "ok"; });   // as a "move" does: the list just appeared again
                case "set":     // <inline|fillload|gen> <on|off>
                    return Program.OnUi(w, () =>
                    {
                        var on = rest.Trim() == "on";
                        if (first == "inline") w.S.KeysInline = on; else if (first == "fillload") w.S.KeysFillOnLoad = on; else if (first == "gen") w.S.KeysSuggestGen = on; else if (first == "keyson") w.S.KeysOn = on; else return "error unknown setting";   // 1.28.1: keyson = Settings' Hallow Keys autofill
                        w.S.Save(); if (!w.S.KeysInline || !w.S.KeysOn) w.KfClose(); w.UpdateBarNow(); return "ok";
                    });
                case "allowed": // what Settings > Passwords shows about Hallow Keys
                    return Async(w, async () => { var a = await Task.Run(() => KeysLink.Running() ? KeysLink.Allowed() : new KeysAllow { State = "off" }); return "ok " + js.Serialize(new Dictionary<string, object> { { "state", a.State }, { "logins", a.Logins }, { "cards", a.Cards }, { "contacts", a.Contacts } }); });
                case "settings":   // the Passwords card's switches as "title=on/off"
                    return Program.OnUi(w, () => "ok " + js.Serialize(w.PasswordSettings126().OfType<CheckBox>().Select(c => ((TextBlock)((StackPanel)c.Content).Children[0]).Text + "=" + (c.IsChecked == true ? "on" : "off")).ToList()));
            }
            return "error unknown test command";
        }
        // every TextBlock's text in a panel (the key menu), in order
        static void Walk(System.Windows.DependencyObject d, List<string> into)
        {
            var tb = d as TextBlock; if (tb != null && !string.IsNullOrEmpty(tb.Text)) into.Add(tb.Text);
            var fe = d as System.Windows.FrameworkElement; if (fe != null && fe.Visibility != System.Windows.Visibility.Visible) return;
            foreach (var c in System.Windows.LogicalTreeHelper.GetChildren(d).OfType<System.Windows.DependencyObject>()) Walk(c, into);
        }
    }
}
