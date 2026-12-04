// Hallow Browser 1.29.1 - unit tests: the tab flood guard (a made-up clock, no windows).
using System;
using System.Windows.Input;

namespace HallowBrowser.Tests
{
    public static class V1291
    {
        static void Ok(bool c, string what) { Run.Ok(c, what); }
        static void Eq(object a, object b, string what) { Run.Eq(a, b, what); }
        public static void All() { Version(); Tabs(); Windows(); KeepOpening(); Repeat(); Words(); }

        static void Version()
        {
            Ok(new System.Version(Program.Version) >= new System.Version("1.29.1"), "1.29.1: version (1.29.1 or later - V1292Tests checks the exact one)");
            var a = typeof(Program).Assembly;
            var fv = (System.Reflection.AssemblyFileVersionAttribute)Attribute.GetCustomAttribute(a, typeof(System.Reflection.AssemblyFileVersionAttribute));
            Eq(a.GetName().Version.ToString(), V129.Four(Program.Version), "1.29.1: assembly version");
            Eq(fv == null ? null : fv.Version, V129.Four(Program.Version), "1.29.1: file version");
        }
        static void Tabs()
        {
            var g = new FloodGuard(FloodRules.Tabs, FloodRules.TabsWindow, FloodRules.Hold); var t = new DateTime(2026, 12, 4, 12, 0, 0); bool tr; int ok = 0, trips = 0;
            for (int i = 0; i < 40; i++) { if (g.Try(t.AddMilliseconds(i * 30), out tr)) ok++; if (tr) trips++; }   // a cat: 40 presses in 1.2 s
            Eq(ok, 6, "1.29.1 tabs: a burst of 40 Ctrl+T opens 6");
            Eq(trips, 1, "1.29.1 tabs: one message, not 34");
            Eq(g.Blocked, 34, "1.29.1 tabs: 34 presses refused");
            var last = t.AddMilliseconds(39 * 30);
            Ok(g.Paused(last.AddSeconds(4.9)) && !g.Paused(last.AddSeconds(5.1)), "1.29.1 tabs: paused until 5 quiet seconds after the last press");
            Ok(g.Try(last.AddSeconds(6), out tr) && !tr, "1.29.1 tabs: after a quiet moment a new tab opens again");
            var h = new FloodGuard(FloodRules.Tabs, FloodRules.TabsWindow, FloodRules.Hold); ok = 0;
            for (int i = 0; i < 12; i++) if (h.Try(t.AddSeconds(i * 0.8), out tr)) ok++;   // a quick person: one every 0.8 s
            Eq(ok, 12, "1.29.1 tabs: someone opening a tab every 0.8 s is never stopped");
            var k = new FloodGuard(FloodRules.Tabs, FloodRules.TabsWindow, FloodRules.Hold); ok = 0;
            for (int i = 0; i < 6; i++) if (k.Try(t.AddMilliseconds(i * 100), out tr)) ok++;
            Eq(ok, 6, "1.29.1 tabs: six quick tabs are fine");
        }
        static void Windows()
        {
            var g = new FloodGuard(FloodRules.Windows, FloodRules.WindowsWindow, FloodRules.Hold); var t = new DateTime(2026, 12, 4, 12, 0, 0); bool tr; int ok = 0;
            for (int i = 0; i < 20; i++) if (g.Try(t.AddMilliseconds(i * 50), out tr)) ok++;
            Eq(ok, 2, "1.29.1 windows: a burst of 20 Ctrl+N opens 2");
        }
        static void KeepOpening()
        {
            var g = new FloodGuard(FloodRules.Tabs, FloodRules.TabsWindow, FloodRules.Hold); var t = new DateTime(2026, 12, 4, 12, 0, 0); bool tr;
            for (int i = 0; i < 10; i++) g.Try(t, out tr);
            g.Allow(t, FloodRules.KeepOpening); int ok = 0;
            for (int i = 0; i < 20; i++) if (g.Try(t.AddSeconds(1), out tr)) ok++;
            Eq(ok, 20, "1.29.1 Keep opening: no limit for 30 seconds");
            Ok(!g.Paused(t.AddSeconds(1)), "1.29.1 Keep opening: not paused");
            ok = 0; for (int i = 0; i < 10; i++) if (g.Try(t.AddSeconds(31), out tr)) ok++;
            Eq(ok, 6, "1.29.1 Keep opening: the guard is back after 30 seconds");
            g.Reset(); Ok(!g.Paused(t.AddSeconds(31)) && g.Blocked == 0, "1.29.1: reset");
        }
        static void Repeat()
        {
            Ok(FloodRules.IgnoreRepeat(Key.T, true, false) && FloodRules.IgnoreRepeat(Key.N, true, false) && FloodRules.IgnoreRepeat(Key.W, true, false), "1.29.1 held keys: Ctrl+T / N / W repeat does nothing");
            Ok(!FloodRules.IgnoreRepeat(Key.Tab, true, false) && !FloodRules.IgnoreRepeat(Key.OemPlus, true, false) && !FloodRules.IgnoreRepeat(Key.T, false, false) && !FloodRules.IgnoreRepeat(Key.T, true, true), "1.29.1 held keys: Ctrl+Tab, zoom, typing, Alt still repeat");
        }
        static void Words()
        {
            Eq(FloodRules.CloseLabel(1), "Close the new tab", "1.29.1: one tab");
            Eq(FloodRules.CloseLabel(6), "Close the 6 new tabs", "1.29.1: six tabs");
            Ok(FloodRules.Closable(Omni.NewTabUrl, false) && FloodRules.Closable(null, false), "1.29.1: a blank new tab can be closed by the button");
            Ok(!FloodRules.Closable("https://example.test/", false) && !FloodRules.Closable(Omni.NewTabUrl, true), "1.29.1: a page you went to, or a pinned tab, is never closed by it");
            Ok(FloodRules.PopupsMsg("example.test").Contains("(example.test)"), "1.29.1: the pop-up message names the site");
        }
    }
}
