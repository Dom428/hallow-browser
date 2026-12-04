// Hallow Browser 1.29.1 - developer test commands (only with HALLOW_BROWSER_TESTDIR, like the others): the tab flood guard.
// "keys N [reopen]" presses Ctrl+T (or Ctrl+Shift+T) N times as fast as the keyboard handler runs; "windows N" presses Ctrl+N N times;
// "state" reports tabs, windows, the guard and the message; "press <label>" presses a button on the message; "reset" clears the guards.
using System;
using System.Collections.Generic;
using System.Linq;

namespace HallowBrowser
{
    public static partial class TestHooks
    {
        static string V1291(BrowserWindow w, string cmd, string arg)
        {
            string rest; var first = Split(arg, out rest); int n; int.TryParse(first, out n);
            Func<string> state = () => "ok " + js.Serialize(new Dictionary<string, object> {
                { "tabs", w.Tabs.Count }, { "windows", Program.Windows.Count(x => !x.Gone) }, { "burst", w.BurstTabs().Count },
                { "paused", BrowserWindow.TabFlood.Paused(BrowserWindow.FloodNow()) }, { "blocked", BrowserWindow.TabFlood.Blocked },
                { "winPaused", BrowserWindow.WindowFlood.Paused(BrowserWindow.FloodNow()) }, { "toast", w.LastToast }, { "actions", w.LastToastActions } });
            switch (cmd)
            {
                case "keys": return Program.OnUi(w, () => { for (int i = 0; i < n; i++) w.KeyNewTab(rest == "reopen"); return state(); });
                case "windows": return Program.OnUi(w, () => { for (int i = 0; i < n; i++) w.KeyNewWindow(false); return state(); });
                case "state": return Program.OnUi(w, state);
                case "press": return Program.OnUi(w, () => w.PressToastAction(arg) ? state() : "error no button " + arg);
                case "reset": return Program.OnUi(w, () => { BrowserWindow.TabFlood.Reset(); BrowserWindow.WindowFlood.Reset(); w.PopupFlood.Reset(); return state(); });
            }
            return "error unknown test command";
        }
    }
}
