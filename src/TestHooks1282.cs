// Hallow Browser 1.28.2 - developer test commands (only with HALLOW_BROWSER_TESTDIR, like the others): the profile menu's rows (clicked
// as a click would), the profile dialog (typed into and clicked while it's shown off-screen), Settings > Profiles' buttons and choices,
// Settings opened at a section, Remove, and what this process knows (its test folder, the list in memory and in profiles.json).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace HallowBrowser
{
    public static partial class TestHooks
    {
        static void Click(ButtonBase b) { b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); }
        static List<string> Rows(ProfileStore s) { return s == null ? new List<string>() : s.Items.Select(x => x.Id + "|" + x.Name + "|" + x.Color).ToList(); }
        static IEnumerable<T> All<T>(DependencyObject root) where T : DependencyObject
        {
            if (root == null) yield break;
            var t = root as T; if (t != null) yield return t;
            foreach (var c in LogicalTreeHelper.GetChildren(root)) { var d = c as DependencyObject; if (d == null) continue; foreach (var x in All<T>(d)) yield return x; }
        }
        static Border ProfilesCard(BrowserWindow w) { var pg = w.SettingsPg; if (pg == null) return null; var c = pg.Cards.FirstOrDefault(x => x.Title == "Profiles"); return c == null ? null : c.Card; }
        static string V1282(BrowserWindow w, string cmd, string arg)
        {
            string rest; var first = Split(arg, out rest);
            switch (cmd)
            {
                case "state":
                    return Program.OnUi(w, () =>
                    {
                        string why; var file = ProfileStore.LoadChecked(out why);
                        var d = w.ProfileDialog; object dlg = null;
                        if (d != null)
                        {
                            var root = d.Content as DependencyObject;
                            var err = BrowserWindow.FindTagged<TextBlock>(root, "error"); var box = BrowserWindow.FindTagged<TextBox>(root, "name"); var ready = BrowserWindow.FindTagged<TextBlock>(root, "ready"); var cols = BrowserWindow.FindTagged<WrapPanel>(root, "colors"); var picked = cols == null ? null : cols.Tag as Func<string>;
                            dlg = new Dictionary<string, object> { { "title", d.Title }, { "error", err != null && err.Visibility == Visibility.Visible ? err.Text : null }, { "name", box == null ? null : box.Text }, { "ready", ready == null ? null : ready.Text }, { "picked", picked == null ? null : picked() },
                                { "buttons", All<ButtonBase>(root).Select(b => b.Tag as string).Where(x => x != null).ToList() } };
                        }
                        var cur = Program.CurrentProfile;
                        return "ok " + js.Serialize(new Dictionary<string, object> {
                            { "profile", BrowserSettings.ProfileId }, { "testDir", BrowserSettings.TestDir }, { "root", BrowserSettings.RootDir }, { "dir", BrowserSettings.Dir }, { "local", BrowserSettings.LocalDir }, { "offscreen", BrowserSettings.Offscreen },
                            { "memory", Rows(Program.Profiles) }, { "file", Rows(file) }, { "fileError", why }, { "startWith", file == null ? null : file.StartWith }, { "pending", file == null || file.PendingRemove == null ? new List<string>() : file.PendingRemove },
                            { "chip", w.ProfileChipText }, { "title", w.Title }, { "letter", w.ProfileButtonLetter }, { "color", cur == null ? null : cur.Color }, { "name", cur == null ? null : cur.Name },
                            { "toast", w.LastToast }, { "launchError", Program.LaunchError }, { "lastArgs", Program.LastLaunchArgs }, { "launched", Program.LaunchedProfiles }, { "lateFail", Program.LastLateFail },
                            { "broadcasts", Program.ProfileBroadcasts }, { "heard", Program.ProfileChangesHeard }, { "cleaned", Program.CleanedProfiles },
                            { "settingsTabs", w.Tabs.Count(t => t.Url == Omni.SettingsUrl) }, { "activeSettings", w.Active != null && w.Active.Url == Omni.SettingsUrl }, { "section", w.LastSettingsSection }, { "query", w.SettingsPg == null ? null : w.SettingsPg.Box.Text },
                            { "dialog", dlg } });
                    });
                case "menu":   // the profile menu's rows: tag | text
                    return Program.OnUi(w, () => "ok " + js.Serialize(w.ProfileMenuRows(a => { }).OfType<Button>().Select(b => (b.Tag as string) + "|" + SettingsLayout.TextOf(b)).ToList()));
                case "menu-click":   // a row of the profile menu, as a click would
                    return Program.OnUi(w, () => { var b = w.ProfileMenuRows(a => a()).OfType<Button>().FirstOrDefault(x => (x.Tag as string) == arg); if (b == null) return "error no row " + arg; Click(b); return "ok"; });
                case "dlg-name":
                    return Program.OnUi(w, () => { var d = w.ProfileDialog; var box = d == null ? null : BrowserWindow.FindTagged<TextBox>(d.Content as DependencyObject, "name"); if (box == null) return "error no dialog"; box.Text = arg; return "ok"; });
                case "dlg-color":
                    return Program.OnUi(w, () => { var d = w.ProfileDialog; var b = d == null ? null : All<ButtonBase>(d.Content as DependencyObject).FirstOrDefault(x => string.Equals(x.Tag as string, "color:" + arg, StringComparison.OrdinalIgnoreCase)); if (b == null) return "error no colour"; Click(b); return "ok"; });
                case "dlg-check":   // test-pf-dlg-check <tag> <0|1>
                    return Program.OnUi(w, () => { var d = w.ProfileDialog; var c = d == null ? null : All<CheckBox>(d.Content as DependencyObject).FirstOrDefault(x => (x.Tag as string) == first); if (c == null) return "error no switch"; c.IsChecked = rest == "1"; return "ok"; });
                case "dlg-click":
                    return Program.OnUi(w, () => { var d = w.ProfileDialog; var b = d == null ? null : All<ButtonBase>(d.Content as DependencyObject).FirstOrDefault(x => (x.Tag as string) == arg); if (b == null) return "error no button " + arg; Click(b); return "ok"; });
                case "dlg-enter":   // Enter in the name box
                    return Program.OnUi(w, () =>
                    {
                        var d = w.ProfileDialog; var box = d == null ? null : BrowserWindow.FindTagged<TextBox>(d.Content as DependencyObject, "name"); if (box == null) return "error no dialog";
                        var src = PresentationSource.FromVisual(box) ?? PresentationSource.CurrentSources.OfType<PresentationSource>().FirstOrDefault(); if (src == null) return "error no source";
                        box.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, src, 0, System.Windows.Input.Key.Enter) { RoutedEvent = UIElement.KeyDownEvent }); return "ok";
                    });
                case "section":   // Settings opened at a section, then where its heading is
                    return Async(w, async () =>
                    {
                        w.ShowSettingsSection(arg); await Task.Delay(700);
                        var pg = w.SettingsPg; FrameworkElement head = null; if (pg == null || w.LastSettingsSection == null || !pg.Heads.TryGetValue(w.LastSettingsSection, out head)) return "error no section";
                        double y = -1; try { y = head.TransformToAncestor(pg.Scroll).Transform(new Point(0, 0)).Y; } catch { }
                        var card = ProfilesCard(w);
                        return "ok " + js.Serialize(new Dictionary<string, object> { { "section", w.LastSettingsSection }, { "y", y }, { "viewport", pg.Scroll.ViewportHeight }, { "offset", pg.Scroll.VerticalOffset }, { "tabs", w.Tabs.Count(t => t.Url == Omni.SettingsUrl) }, { "active", w.Active != null && w.Active.Url == Omni.SettingsUrl }, { "focusInProfiles", card != null && (card.IsKeyboardFocusWithin || All<DependencyObject>(card).Contains(System.Windows.Input.FocusManager.GetFocusedElement(w) as DependencyObject)) }, { "loaded", pg.Scroll.IsLoaded }, { "visible", pg.Scroll.IsVisible }, { "inTab", w.Tabs.Any(t => t.Page == pg.Scroll) }, { "parent", pg.Scroll.Parent != null } });
                    });
                case "settings-rows":   // Settings > Profiles: each row's id and its buttons, the start choice
                    return Program.OnUi(w, () =>
                    {
                        var card = ProfilesCard(w); if (card == null) return "error no settings page";
                        var rows = All<Grid>(card).Where(g => (g.Tag as string ?? "").StartsWith("profile-row:")).Select(g => ((string)g.Tag).Substring(12) + "|" + string.Join(",", All<Button>(g).Select(b => b.Tag as string)) + "|" + SettingsLayout.TextOf(g)).ToList();
                        var start = All<ToggleButton>(card).Where(t => t.IsChecked == true && t.Content is string).Select(t => (string)t.Content).ToList();
                        return "ok " + js.Serialize(new Dictionary<string, object> { { "rows", rows }, { "start", start }, { "add", BrowserWindow.FindTagged<Button>(card, "add-profile") != null } });
                    });
                case "settings-click":   // test-pf-settings-click <id> <Open|Edit|Remove> | add-profile
                    return Program.OnUi(w, () =>
                    {
                        var card = ProfilesCard(w); if (card == null) return "error no settings page";
                        Button b;
                        if (first == "add-profile") b = BrowserWindow.FindTagged<Button>(card, "add-profile");
                        else { var g = All<Grid>(card).FirstOrDefault(x => (x.Tag as string) == "profile-row:" + first); b = g == null ? null : All<Button>(g).FirstOrDefault(x => (x.Tag as string) == rest); }
                        if (b == null) return "error no button"; Click(b); return "ok";
                    });
                case "settings-start":   // the "open at start" choice, by the profile's name
                    return Program.OnUi(w, () => { var card = ProfilesCard(w); var t = card == null ? null : All<ToggleButton>(card).FirstOrDefault(x => (x.Content as string) == arg); if (t == null) return "error no choice"; Click(t); return "ok"; });
                case "remove":   // test-pf-remove <id> <0|1>: what Remove's button does
                    return Program.OnUi(w, () => "ok " + BrowserWindow.RemoveProfile(first, rest == "1"));
                case "launch":   // LaunchProfile, with the late answer kept
                    return Program.OnUi(w, () => Program.LaunchProfile(first, rest.Length > 0 ? rest : null, null, w.LateLaunchFail) ? "ok" : "error " + Program.LaunchError);
            }
            return "error unknown test command";
        }
    }
}
