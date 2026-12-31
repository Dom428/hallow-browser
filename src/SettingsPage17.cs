// Hallow Browser 1.7 - a cleaner Settings page: the cards grouped into sections (General, Privacy & security, Shield, Gaming,
// Appearance, Sync, Profiles, Advanced) with a row of section links, and a search box that filters the settings as you type -
// cards whose title matches stay whole, otherwise only the matching rows stay bright - and jumps to the first match (Enter).
// Ctrl+K finds settings too: the same index (every card and every switch / choice in it), opening Settings at that setting.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace HallowBrowser
{
    public class SettingEntry { public string Section, Card, Label; public override string ToString() { return Section + " > " + Card + (Label != null ? " > " + Label : ""); } }

    public static class SettingsLayout
    {
        public static readonly string[] Sections = { "General", "Privacy & security", "Shield", "Gaming", "Appearance", "Sync", "Profiles", "Advanced" };
        static readonly Dictionary<string, string> sectionOf = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
            { "Default browser", "General" }, { "Search", "General" }, { "Start-up", "General" }, { "Address bar", "General" }, { "Tabs and workspaces", "General" }, { "Bookmarks and new tab", "General" },
            { "Downloads", "General" }, { "Tab previews, gestures and media", "General" }, { "Translate pages", "General" }, { "Assistant (AI sidebar)", "General" }, { "Cast to a TV", "General" }, { "Open in another browser", "General" }, { "Spell check", "General" }, { "Sidebar", "General" },
            { "Privacy", "Privacy & security" }, { "Site logos", "Privacy & security" }, { "Security", "Privacy & security" }, { "Sites, extensions and windows", "Privacy & security" }, { "Passwords", "Privacy & security" }, { "Hallow Keys", "Privacy & security" },
            { "Hallow Shield", "Shield" },
            { "Speed and gaming", "Gaming" }, { "Memory saver and battery", "Gaming" }, { "Game corner", "Gaming" }, { "Hallow apps on the new tab page", "Gaming" }, { "Live notifications", "Gaming" }, { "YouTube and Twitch", "Gaming" }, { "Twitch ads", "Gaming" },
            { "Look", "Appearance" }, { "Accessibility", "Appearance" }, { "Sounds and ambience", "Appearance" }, { "Taskbar", "Appearance" },
            { "Sync", "Sync" }, { "New tab and settings file", "Sync" }, { "Profiles", "Profiles" }, { "About", "Advanced" } };
        public static string SectionOf(string card) { string s; return sectionOf.TryGetValue(card ?? "", out s) ? s : "Advanced"; }

        // ---- the words a row / card can be found by
        public static string TextOf(DependencyObject e)
        {
            var parts = new List<string>(); Collect(e, parts, 0);
            return string.Join(" ", parts);
        }
        static void Collect(DependencyObject e, List<string> parts, int depth)
        {
            if (e == null || depth > 12) return;
            var tb = e as TextBlock; if (tb != null && !string.IsNullOrEmpty(tb.Text)) parts.Add(tb.Text);
            var cc = e as ContentControl; if (cc != null && cc.Content is string) parts.Add((string)cc.Content);
            var tx = e as TextBox; if (tx != null && tx.ToolTip is string) parts.Add((string)tx.ToolTip);
            foreach (var c in LogicalTreeHelper.GetChildren(e)) { var d = c as DependencyObject; if (d != null) Collect(d, parts, depth + 1); }
        }
        // every word of the query somewhere in the text (case and accents as typed: simple, predictable)
        public static bool Matches(string text, string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return true;
            if (string.IsNullOrEmpty(text)) return false;
            foreach (var w in query.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)) if (text.IndexOf(w, StringComparison.OrdinalIgnoreCase) < 0) return false;
            return true;
        }
        // the label a row is known by in Ctrl+K: a switch's title, or the short text over a row of choices
        public static string LabelOf(UIElement row, UIElement next)
        {
            var cb = row as CheckBox;
            if (cb != null) { var sp = cb.Content as StackPanel; var first = sp == null ? null : sp.Children.OfType<TextBlock>().FirstOrDefault(); return first != null ? first.Text : cb.Content as string; }
            var tb = row as TextBlock;
            if (tb != null && (next is WrapPanel || next is ComboBox) && !string.IsNullOrEmpty(tb.Text) && tb.Text.Length <= 90) return tb.Text;
            return null;
        }

        public class CardInfo { public string Title, Section; public Border Card; public List<UIElement> Rows = new List<UIElement>(); public List<string> RowText = new List<string>(); public string Text; }
        public class Page { public Grid Root; public BrowserWindow Owner; public string Section; public bool Slim; public object Goal; public List<TextBlock> Words = new List<TextBlock>(); public Dictionary<string, SwitchToggle> Links = new Dictionary<string, SwitchToggle>(); public Dictionary<string, StackPanel> Subs = new Dictionary<string, StackPanel>(); public ScrollViewer Scroll; public TextBox Box; public TextBlock Count; public List<CardInfo> Cards = new List<CardInfo>(); public Dictionary<string, FrameworkElement> Heads = new Dictionary<string, FrameworkElement>(); public FrameworkElement Empty; public StackPanel Col; public int Shown; }

        public static List<CardInfo> Infos(List<Tuple<string, Border>> cards)
        {
            var res = new List<CardInfo>();
            foreach (var c in cards)
            {
                var ci = new CardInfo { Title = c.Item1, Section = SectionOf(c.Item1), Card = c.Item2 };
                var sp = c.Item2.Child as StackPanel;
                if (sp != null) foreach (UIElement r in sp.Children) { if (r is TextBlock && sp.Children.IndexOf(r) == 0) continue; ci.Rows.Add(r); ci.RowText.Add(TextOf(r)); }
                ci.Text = ci.Title + " " + ci.Section + " " + string.Join(" ", ci.RowText);
                res.Add(ci);
            }
            return res;
        }
        public static List<SettingEntry> Entries(List<CardInfo> infos)
        {
            var res = new List<SettingEntry>();
            foreach (var ci in infos)
            {
                res.Add(new SettingEntry { Section = ci.Section, Card = ci.Title });
                for (int i = 0; i < ci.Rows.Count; i++) { var l = LabelOf(ci.Rows[i], i + 1 < ci.Rows.Count ? ci.Rows[i + 1] : null); if (!string.IsNullOrWhiteSpace(l) && !res.Any(x => x.Card == ci.Title && x.Label == l)) res.Add(new SettingEntry { Section = ci.Section, Card = ci.Title, Label = l }); }
            }
            return res;
        }

        // ---- the page (1.36): a list of the sections on the left (icons only when the window is narrow), the search box and the picked
        // section's cards on the right. A search looks through every section.
        const double Narrow = 860, NavWide = 248, NavSlim = 60, Wide = 1076;
        static readonly Dictionary<string, string> iconOf = new Dictionary<string, string> { { "General", "sliders" }, { "Privacy & security", "lock" }, { "Shield", "shield-halved" }, { "Gaming", "gamepad" },
            { "Appearance", "sun" }, { "Sync", "arrows-rotate" }, { "Profiles", "user" }, { "Advanced", "circle-info" } };
        public static string IconOf(string section) { string i; return iconOf.TryGetValue(section, out i) ? i : "gear"; }

        public static Page Build(BrowserWindow w, List<Tuple<string, Border>> cards)
        {
            var pg = new Page { Owner = w };
            pg.Cards = Infos(cards).OrderBy(c => Array.IndexOf(Sections, c.Section)).ToList();   // in the order shown (stable within a section)
            var root = new Grid(); root.SetResourceReference(Panel.BackgroundProperty, "Bg"); pg.Root = root;
            var navCol = new ColumnDefinition { Width = new GridLength(NavWide) }; root.ColumnDefinitions.Add(navCol); root.ColumnDefinitions.Add(new ColumnDefinition());

            // ---- right: search on top (it stays there), then the cards
            var right = new DockPanel(); Grid.SetColumn(right, 1); root.Children.Add(right);
            var sb = new Border { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), Height = 38, MaxWidth = 760, Margin = new Thickness(28, 24, 28, 14) };
            sb.SetResourceReference(Border.BackgroundProperty, "FieldBg"); sb.SetResourceReference(Border.BorderBrushProperty, "LineDim");
            var sg = new Grid(); sg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) }); sg.ColumnDefinitions.Add(new ColumnDefinition()); sg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            sg.Children.Add(Ui.Icon("magnifying-glass", 12, "Muted"));
            var box = new TextBox { Style = Ui.S("Address"), VerticalAlignment = VerticalAlignment.Center, ToolTip = "Search settings" }; Grid.SetColumn(box, 1); sg.Children.Add(box);
            var hint = Ui.Muted("Search settings - e.g. translate, cookies, sleep, sync", 12.5); hint.IsHitTestVisible = false; hint.VerticalAlignment = VerticalAlignment.Center; hint.Margin = new Thickness(3, 0, 0, 0); hint.TextWrapping = TextWrapping.NoWrap; hint.TextTrimming = TextTrimming.CharacterEllipsis; Grid.SetColumn(hint, 1); sg.Children.Add(hint);
            var count = Ui.Muted("", 11); count.VerticalAlignment = VerticalAlignment.Center; count.Margin = new Thickness(8, 0, 14, 0); Grid.SetColumn(count, 2); sg.Children.Add(count);
            sb.Child = sg; DockPanel.SetDock(sb, Dock.Top); right.Children.Add(sb); pg.Box = box; pg.Count = count;
            box.GotKeyboardFocus += (a, b) => sb.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
            box.LostKeyboardFocus += (a, b) => sb.SetResourceReference(Border.BorderBrushProperty, "LineDim");
            var col = new StackPanel { MaxWidth = 760, Margin = new Thickness(28, 0, 28, 40) }; pg.Col = col;
            var sv = new ScrollViewer { Content = col, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
            sv.SetResourceReference(Control.BackgroundProperty, "Bg"); pg.Scroll = sv; right.Children.Add(sv);

            // ---- left: Settings, the sections, and the cards of the open one
            var nav = new StackPanel { Margin = new Thickness(12, 24, 4, 24) };
            var title = Ui.T("Settings", 22, true, "Text"); title.Margin = new Thickness(12, 3, 0, 17); nav.Children.Add(title);
            var navSv = new ScrollViewer { Content = nav, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Focusable = false }; root.Children.Add(navSv);
            foreach (var sec in Sections)
            {
                var mine = pg.Cards.Where(c => c.Section == sec).ToList(); if (mine.Count == 0) continue;
                var head = new StackPanel { Margin = new Thickness(0, 6, 0, 14) }; head.Children.Add(Ui.T(sec, 20, true, "Text"));
                col.Children.Add(head); pg.Heads[sec] = head;
                foreach (var c in mine) col.Children.Add(c.Card);
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                row.Children.Add(new Border { Width = 18, Child = Ui.Icon(IconOf(sec), 15) });
                var words = new TextBlock { Text = sec, Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }; row.Children.Add(words); pg.Words.Add(words);
                var link = new SwitchToggle { Content = row, Style = Ui.S("NavItem"), Tag = sec }; System.Windows.Automation.AutomationProperties.SetName(link, sec);
                var s2 = sec; var first = mine[0].Card;
                link.Click += (a, b) => { box.Text = ""; Select(pg, s2); sv.ScrollToTop(); link.Dispatcher.BeginInvoke(new Action(() => A11y.FocusFirst(first)), DispatcherPriority.Loaded); };   // 1.9: the keyboard goes to the section too
                nav.Children.Add(link); pg.Links[sec] = link;
                if (mine.Count < 3) continue;
                var subs = new StackPanel { Margin = new Thickness(0, 2, 0, 6) }; nav.Children.Add(subs); pg.Subs[sec] = subs;
                foreach (var c in mine)
                {
                    var card = c.Card; var t = new TextBlock { Text = c.Title, TextTrimming = TextTrimming.CharacterEllipsis };
                    var sub = new Button { Content = t, Style = Ui.S("NavSub"), Tag = card, ToolTip = c.Title }; System.Windows.Automation.AutomationProperties.SetName(sub, "Go to " + c.Title);
                    sub.Click += (a, b) => { ScrollTo(pg, card); sub.Dispatcher.BeginInvoke(new Action(() => A11y.FocusFirst(card)), DispatcherPriority.Loaded); };
                    subs.Children.Add(sub);
                }
            }
            var empty = Ui.Muted("No settings match.", 13, 0); empty.Visibility = Visibility.Collapsed; empty.Margin = new Thickness(0, 12, 0, 0); col.Children.Add(empty); pg.Empty = empty;

            Action fit = () =>
            {
                double W = root.ActualWidth; if (W <= 0) return;
                pg.Slim = W < Narrow; title.Visibility = pg.Slim ? Visibility.Collapsed : Visibility.Visible;
                foreach (var t in pg.Words) t.Visibility = title.Visibility;
                foreach (var l in pg.Links) l.Value.ToolTip = pg.Slim ? l.Key : null;
                double side = pg.Slim ? 0 : Math.Max(0, Math.Floor((W - Wide) / 2));   // a wide window: the list and the cards stay together in the middle
                navCol.Width = new GridLength((pg.Slim ? NavSlim : NavWide) + side); nav.Margin = new Thickness((pg.Slim ? 8 : 12) + side, 24, 4, 24);
                sb.HorizontalAlignment = col.HorizontalAlignment = HorizontalAlignment.Stretch;
                double bar = sv.ComputedVerticalScrollBarVisibility == Visibility.Visible ? Math.Max(0, right.ActualWidth - sv.ViewportWidth) : 0;
                double room = W - navCol.Width.Value - 56 - bar, over = Math.Max(0, room - 760); sb.Margin = new Thickness(28, 24, 28 + over + bar, 14); col.Margin = new Thickness(28, 0, 28 + over, 40);
                ShowSubs(pg);
            };
            root.SizeChanged += (a, b) => fit();
            sv.ScrollChanged += (a, b) => { if (b.ViewportWidthChange != 0) fit(); Spy(pg); };
            Select(pg, w.SettingsSection ?? Sections[0]);
            box.TextChanged += (a, b) => { hint.Visibility = box.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; Filter(pg, box.Text); w.SettingsQuery = box.Text; if (box.Text.Length > 0) sv.ScrollToTop(); };
            box.PreviewKeyDown += (a, b) => { if (b.Key == Key.Enter) { var tg = JumpFirst(pg); if (tg != null) box.Dispatcher.BeginInvoke(new Action(() => A11y.FocusFirst(tg)), DispatcherPriority.Loaded); b.Handled = true; } else if (b.Key == Key.Escape) { box.Text = ""; b.Handled = true; } };
            return pg;
        }
        /// opens a section (kept while the page is rebuilt); a search, if there is one, stays
        public static void Select(Page pg, string section)
        {
            if (section == null || !pg.Heads.ContainsKey(section)) section = pg.Heads.Keys.FirstOrDefault();
            pg.Section = section; if (pg.Owner != null) pg.Owner.SettingsSection = section;
            Filter(pg, pg.Box.Text);
        }
        static bool Searching(Page pg) { return !string.IsNullOrWhiteSpace(pg.Box.Text); }
        static void ShowSubs(Page pg)
        {
            foreach (var l in pg.Links) l.Value.IsChecked = !Searching(pg) && l.Key == pg.Section;
            foreach (var s in pg.Subs) s.Value.Visibility = !pg.Slim && !Searching(pg) && s.Key == pg.Section ? Visibility.Visible : Visibility.Collapsed;
        }
        // the card at the top of the view is the bright one in the list
        static void Spy(Page pg)
        {
            StackPanel subs; if (pg.Section == null || !pg.Subs.TryGetValue(pg.Section, out subs) || subs.Visibility != Visibility.Visible) return;
            Button at = null; bool end = pg.Scroll.ScrollableHeight > 0 && pg.Scroll.VerticalOffset >= pg.Scroll.ScrollableHeight - 1;
            foreach (Button b in subs.Children)
            {
                double y; try { y = ((Border)b.Tag).TransformToAncestor(pg.Scroll).Transform(new Point(0, 0)).Y; } catch { return; }
                if (at == null || y <= 40) at = b; else if (end && pg.Goal == b.Tag) at = b;
            }
            foreach (Button b in subs.Children) b.SetResourceReference(Control.ForegroundProperty, b == at ? "Text" : "Muted");
        }
        public static void Filter(Page pg, string q)
        {
            q = (q ?? "").Trim(); int shown = 0;
            foreach (var c in pg.Cards)
            {
                bool all = q.Length == 0 || Matches(c.Title + " " + c.Section, q);
                bool any = all;
                for (int i = 0; i < c.Rows.Count; i++)
                {
                    var hit = all || Matches(c.RowText[i], q);
                    c.Rows[i].Opacity = hit ? 1 : 0.35;
                    if (hit) any = true;
                }
                if (q.Length == 0 && pg.Section != null) any = c.Section == pg.Section;   // 1.36: one section at a time; a search looks through all of them
                c.Card.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
                c.Card.SetResourceReference(Border.BorderBrushProperty, "Panel");   // 1.22: no frame round a match - the rows that match stay bright
                if (any) shown++;
            }
            foreach (var kv in pg.Heads) kv.Value.Visibility = pg.Cards.Any(c => c.Section == kv.Key && c.Card.Visibility == Visibility.Visible) ? Visibility.Visible : Visibility.Collapsed;
            pg.Empty.Visibility = shown == 0 ? Visibility.Visible : Visibility.Collapsed;
            pg.Count.Text = q.Length == 0 ? "" : shown == 0 ? "nothing" : shown == 1 ? "1 card" : shown + " cards";
            pg.Shown = shown; ShowSubs(pg);
        }
        /// one card alone (test pictures)
        public static void Only(Page pg, string section, string card = null)
        {
            Select(pg, section); if (card != null) foreach (var c in pg.Cards) if (c.Title != card) c.Card.Visibility = Visibility.Collapsed;
        }
        // the first matching row (or card) scrolled to the top
        public static FrameworkElement JumpFirst(Page pg)
        {
            var q = (pg.Box.Text ?? "").Trim();
            foreach (var c in pg.Cards)
            {
                if (c.Card.Visibility != Visibility.Visible) continue;
                FrameworkElement target = c.Card;
                if (q.Length > 0 && !Matches(c.Title + " " + c.Section, q)) for (int i = 0; i < c.Rows.Count; i++) if (Matches(c.RowText[i], q)) { target = c.Rows[i] as FrameworkElement ?? c.Card; break; }
                ScrollTo(pg, target == c.Card ? c.Card : target);
                return target;
            }
            return null;
        }
        public static void ScrollTo(Page pg, FrameworkElement e)
        {
            if (e == null) return;
            if (!Searching(pg)) { var sec = pg.Heads.Where(h => h.Value == e).Select(h => h.Key).Concat(pg.Cards.Where(c => c.Card == e || c.Rows.Contains(e)).Select(c => c.Section)).FirstOrDefault(); if (sec != null && sec != pg.Section) Select(pg, sec); }
            pg.Goal = e;
            Action go = () => { try { var p = e.TransformToAncestor(pg.Col).Transform(new Point(0, 0)); var y = p.Y + pg.Col.Margin.Top - 4; pg.Scroll.ScrollToVerticalOffset(y < 60 ? 0 : y); } catch { e.BringIntoView(); } };
            if (pg.Col.IsLoaded) { pg.Col.UpdateLayout(); go(); } else pg.Col.Loaded += (a, b) => pg.Col.Dispatcher.BeginInvoke(go, DispatcherPriority.Loaded);
        }
    }

    public partial class BrowserWindow
    {
        public string SettingsSection;                  // 1.36: the open section, kept the same way
        public string SettingsQuery;                    // kept while the page is rebuilt (a setting changed, the look changed)
        public SettingsLayout.Page SettingsPg;          // the settings page now shown (tests read it)
        public static List<SettingEntry> SettingsIndexCache;
        // Settings, opened (or brought forward) at the setting that matches the words
        public void OpenSettingsAt(string query)
        {
            SettingsQuery = query;
            var t = Tabs.FirstOrDefault(x => x.Url == Omni.SettingsUrl);
            if (t == null) NewTab(Omni.SettingsUrl, true); else { Activate(t); }
            var pg = SettingsPg; if (pg == null) return;
            if (pg.Box.Text != (query ?? "")) pg.Box.Text = query ?? ""; else SettingsLayout.Filter(pg, query);
            SettingsLayout.JumpFirst(pg);
        }
        // every card and setting, for Ctrl+K (made once from a settings page built off to the side; the live page isn't touched)
        public List<SettingEntry> SettingsIndex()
        {
            if (SettingsIndexCache != null) return SettingsIndexCache;
            var keepNote = syncNoteBlock; var keepPg = SettingsPg; var keepQ = SettingsQuery; var keepKey = fillKeyAction; var keepSec = SettingsSection;
            try { SettingsQuery = null; Panels.SettingsPage(this); SettingsIndexCache = SettingsLayout.Entries(SettingsPg.Cards); }
            catch { SettingsIndexCache = new List<SettingEntry>(); }
            finally { syncNoteBlock = keepNote; SettingsPg = keepPg; SettingsQuery = keepQ; fillKeyAction = keepKey; SettingsSection = keepSec; }
            return SettingsIndexCache;
        }
    }
}
