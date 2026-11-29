// Hallow Browser 1.24 - "Scan QR code on this page" with Hallow Keys 2.22, like the Keys extension's (and 1Password's "Scan QR code"):
//  - on a site's 2FA setup page, the key menu's "Scan QR code on this page" takes a picture of the visible tab (WebView2's
//    CapturePreview - what the browser drew, not anything the page hands over) and asks the top frame (keys-fill.js "qr", the pinned
//    origin only) where its square pictures are, plus the pixels of its own canvases / same-origin images;
//  - all of that goes to Hallow Keys over the usual channel ("totp-scan"); Keys reads the QR code itself, keeps the 2FA key in memory
//    for 5 minutes and answers with the logins it may go into (titles and usernames only - the browser never sees the secret);
//  - the browser's own prompt (in the browser window, which the page can't reach) asks "Add 2FA to <login>?" - which login if several
//    match, or a new login - and only then Keys saves it ("totp-scan-save"); then it shows the current code with Fill it / Copy;
//  - https pages only, the tab's top frame only, the origin pinned when you opened the key menu; Keys answers "locked" until you
//    unlock it and refuses when its 2FA codes or logins are switched off in Autofill and autosave. Nothing about a scan is logged,
//    kept or written anywhere (the picture lives only for the one request).
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;

namespace HallowBrowser
{
    public class KeysScanItem { public string Id, Title, Username; public bool HasTotp, Same; }
    public class KeysScan { public string Token, Issuer, Account, Site, Host, NewTitle, Url, Origin; public List<KeysScanItem> Items = new List<KeysScanItem>(); }
    public class KeysScanDone { public string Id, Title, Username, State, Code; public int Left; }

    public static partial class KeysLink
    {
        static readonly JavaScriptSerializer big = new JavaScriptSerializer { MaxJsonLength = 64 * 1024 * 1024 };
        // like Ask, for a request that carries a picture of the tab (a bigger message, a longer wait while Keys reads it)
        public static Dictionary<string, object> AskBig(Dictionary<string, object> msg, int ms)
        {
            try
            {
                if (!Running()) return null;
                string secret; try { secret = File.ReadAllText(SecretFile).Trim(); } catch { return null; }
                if (secret.Length == 0) return null;
                using (var c = new NamedPipeClientStream(".", PipeName, PipeDirection.InOut))
                {
                    c.Connect(1500);
                    var line = Encoding.UTF8.GetBytes(secret + " " + big.Serialize(msg) + "\n");
                    c.Write(line, 0, line.Length); c.Flush(); Array.Clear(line, 0, line.Length);
                    var r = new StreamReader(c, new UTF8Encoding(false)); var t = r.ReadLineAsync();
                    if (!t.Wait(ms) || t.Result == null) return null;
                    return big.Deserialize<Dictionary<string, object>>(t.Result);
                }
            }
            catch { return null; }
        }
        // the rules for a scan (unit-tested): null = go ahead
        public static string WhyNotScan(string pinnedOrigin, string currentUrl, bool keysOn)
        {
            var why = WhyNotFill(true, pinnedOrigin, currentUrl, keysOn); if (why != null) return why;
            if (!KeysFill.IsHttps(currentUrl) || !pinnedOrigin.StartsWith("https://")) return "2FA QR codes are only read on secure (https) pages";
            return null;
        }
        // what the page said (keys-fill.js "qr") -> the rectangles and pictures Keys may look at (junk dropped)
        public static List<double[]> Crops(Dictionary<string, object> parts)
        {
            var list = new List<double[]>(); object o;
            if (parts == null || !parts.TryGetValue("rects", out o) || !(o is System.Collections.IEnumerable)) return list;
            foreach (var r in (System.Collections.IEnumerable)o)
            {
                var a = r as System.Collections.IEnumerable; if (a == null || r is string) continue;
                var n = new List<double>(); bool good = true;
                foreach (var x in a) { double d; if (x == null || !double.TryParse(Convert.ToString(x, System.Globalization.CultureInfo.InvariantCulture), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d) || double.IsNaN(d) || double.IsInfinity(d)) { good = false; break; } n.Add(d); }
                if (good && n.Count == 4) list.Add(n.ToArray());
                if (list.Count >= 12) break;
            }
            return list;
        }
        public static List<string> Pictures(Dictionary<string, object> parts)
        {
            object o; var list = new List<string>();
            if (parts == null || !parts.TryGetValue("images", out o) || !(o is System.Collections.IEnumerable)) return list;
            foreach (var x in (System.Collections.IEnumerable)o) { var s = x as string; if (s != null && s.StartsWith("data:image/") && s.Length < 8000000) list.Add(s); if (list.Count >= 6) break; }
            return list;
        }
        public static Dictionary<string, object> AskScan(string url, string shot, List<double[]> crops, double vw, List<string> images)
        {
            var q = new Dictionary<string, object> { { "type", "totp-scan" }, { "url", url }, { "crops", crops }, { "vw", vw }, { "images", images } };
            if (shot != null) q["shot"] = shot;
            var r = AskBig(q, 30000); q.Clear(); return r;
        }
        public static KeysScan ParseScan(Dictionary<string, object> r, string url)
        {
            var s = new KeysScan { Token = S(r, "token"), Issuer = S(r, "issuer"), Account = S(r, "account"), Site = S(r, "site"), Host = S(r, "host"), NewTitle = S(r, "newTitle"), Url = url, Origin = Omni.Origin(url) };
            object items; if (r.TryGetValue("items", out items))
                foreach (var o in (items as System.Collections.IEnumerable) ?? new object[0])
                {
                    var d = o as Dictionary<string, object>; if (d == null) continue;
                    s.Items.Add(new KeysScanItem { Id = S(d, "id"), Title = S(d, "title"), Username = S(d, "username"), HasTotp = B(d, "hasTotp"), Same = B(d, "same") });
                }
            return s;
        }
        public static Dictionary<string, object> AskScanSave(string url, string token, string id, bool create, string title, bool replace)
        {
            var q = new Dictionary<string, object> { { "type", "totp-scan-save" }, { "url", url }, { "token", token } };
            if (create) { q["create"] = true; q["title"] = title ?? ""; } else q["id"] = id;
            if (replace) q["replace"] = true;
            return Ask(q, 8000);
        }
        public static void AskScanCancel(string token) { Ask(new Dictionary<string, object> { { "type", "totp-scan-cancel" }, { "token", token } }, 3000); }
        public static string Spaced(string c) { c = c ?? ""; return c.Length == 6 ? c.Substring(0, 3) + " " + c.Substring(3) : c.Length == 8 ? c.Substring(0, 4) + " " + c.Substring(4) : c; }
    }

    public partial class BrowserWindow
    {
        public KeysScan LastScan; public KeysScanDone LastScanDone; public string LastScanNote;   // tests (never the secret; the code only after a save)
        public StackPanel ScanPanel; Popup scanPopup; DispatcherTimer scanTimer;
        string scanPick; Panels.KeysFlyoutState scanSt;

        // the key menu's "Scan QR code on this page" (st = the menu that was open: its tab and pinned origin)
        public async Task<string> ScanQrPicked(Panels.KeysFlyoutState st)
        {
            var t = st.Tab; Func<string> cur = () => t.Core != null ? t.Core.Source : t.Url;
            LastScan = null; LastScanDone = null;
            var why = KeysLink.WhyNotScan(st.Origin, cur(), S.KeysOn); if (why != null) return LastScanNote = "Not scanned: " + why + ".";
            var url = cur();
            string shot = null;
            if (t.Core != null)
                try { using (var ms = new MemoryStream()) { await t.Core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, ms); if (ms.Length > 0) shot = "data:image/png;base64," + Convert.ToBase64String(ms.ToArray()); } } catch { shot = null; }
            var parts = t.Core == null ? null : await KeysFill.Run(s => t.Core.ExecuteScriptAsync(s), st.Origin, "qr", null);
            why = KeysLink.WhyNotScan(st.Origin, cur(), S.KeysOn); if (why != null) { shot = null; return LastScanNote = "Not scanned: " + why + "."; }
            var crops = KeysLink.Crops(parts); var pics = KeysLink.Pictures(parts);
            double vw = 0; object vo; if (parts != null && parts.TryGetValue("vw", out vo) && vo != null) double.TryParse(Convert.ToString(vo, System.Globalization.CultureInfo.InvariantCulture), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out vw);
            if (shot == null && pics.Count == 0) return LastScanNote = "Couldn't take a picture of this tab - try again.";
            var r = await Task.Run(() => KeysLink.AskScan(url, shot, crops, vw, pics)); shot = null; pics.Clear();
            if (r == null) return LastScanNote = "Hallow Keys didn't answer.";
            if (!KeysLink.IsOk(r)) return LastScanNote = KeysLink.WhyNot(r, "2FA code").Replace("unlock it and try again", "unlock it, then scan again");
            LastScan = KeysLink.ParseScan(r, url); r.Clear(); LastScanNote = null;
            scanSt = st; scanPick = LastScan.Items.Count > 0 ? LastScan.Items[0].Id : "new";
            ShowScan(Panels.ScanPrompt(this, LastScan, scanPick));
            return null;
        }
        void ShowScan(StackPanel sp)
        {
            ScanPanel = sp;
            if (scanPopup != null && scanPopup.IsOpen && scanPopup.Child is Border) { ((Border)scanPopup.Child).Child = sp; return; }
            scanPopup = keyBtn != null && keyBtn.IsVisible && PresentationSource.FromVisual(keyBtn) != null ? Panels.ShowFlyout(keyBtn, sp, 340) : null;
            if (scanPopup != null) scanPopup.Closed += (a, b) => { if (scanTimer != null) scanTimer.Stop(); };
        }
        public void ScanClose() { if (scanTimer != null) scanTimer.Stop(); if (scanPopup != null) scanPopup.IsOpen = false; ScanPanel = null; }
        public void ScanPick(string id) { if (LastScan == null) return; scanPick = id; ShowScan(Panels.ScanPrompt(this, LastScan, scanPick)); }
        public void ScanCancel() { var s = LastScan; LastScan = null; ScanClose(); if (s != null) Task.Run(() => KeysLink.AskScanCancel(s.Token)); }
        // the prompt's main button: into the picked login (replacing a different key only when the prompt said so), or a new login
        public async Task<string> ScanSave()
        {
            var s = LastScan; var st = scanSt; if (s == null || st == null) return "Nothing scanned.";
            var t = st.Tab; Func<string> cur = () => t.Core != null ? t.Core.Source : t.Url;
            var why = KeysLink.WhyNotScan(st.Origin, cur(), S.KeysOn); if (why != null) { ScanClose(); return "Not saved: " + why + "."; }
            var url = cur(); var it = s.Items.FirstOrDefault(i => i.Id == scanPick);
            bool create = it == null, replace = it != null && it.HasTotp && !it.Same;
            var r = await Task.Run(() => KeysLink.AskScanSave(url, s.Token, it == null ? null : it.Id, create, s.NewTitle, replace));
            if (!KeysLink.IsOk(r)) { ScanClose(); LastScan = null; return "Not saved: " + KeysLink.WhyNot(r, "2FA code"); }
            var d = new KeysScanDone { Id = KeysLink.Get(r, "id"), Title = KeysLink.Get(r, "title"), Username = KeysLink.Get(r, "username"), State = KeysLink.Get(r, "state"), Code = KeysLink.Get(r, "totp") };
            int left; int.TryParse(KeysLink.Get(r, "left"), out left); d.Left = left > 0 ? left : 30; r.Clear();
            LastScanDone = d; LastScan = null;
            ShowScan(Panels.ScanDone(this, d));
            if (scanTimer == null) { scanTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; scanTimer.Tick += (a, b) => ScanTick(); }
            scanTimer.Start();
            return d.State == "created" ? "Saved " + d.Title + " with 2FA." : d.State == "same" ? d.Title + " already had this 2FA key." : "Added 2FA to " + d.Title + ".";
        }
        async void ScanTick()
        {
            var d = LastScanDone; if (d == null || ScanPanel == null) { if (scanTimer != null) scanTimer.Stop(); return; }
            d.Left--;
            if (d.Left <= 0 && scanSt != null)
            {
                var url = scanSt.Tab.Core != null ? scanSt.Tab.Core.Source : scanSt.Tab.Url; d.Left = 30;
                var r = await Task.Run(() => KeysLink.AskTotp(url, d.Id, null));
                if (KeysLink.IsOk(r)) { d.Code = KeysLink.Get(r, "totp"); int l; if (int.TryParse(KeysLink.Get(r, "left"), out l) && l > 0) d.Left = l; r.Clear(); }
            }
            Panels.ScanDoneRefresh(ScanPanel, d);
        }
        // Fill it: the current code into this page's 2FA box (the usual 2FA fill: the pinned origin, the top frame)
        public async Task<string> ScanFill()
        {
            var d = LastScanDone; var st = scanSt; if (d == null || st == null) return "Nothing to fill.";
            var item = new KeysItem { Id = d.Id, Title = d.Title, Username = d.Username ?? "", Totp = true };
            var msg = await FillTotpPicked(st, item);
            if (msg.StartsWith("Filled")) ScanClose();
            return msg;
        }
        public void ScanCopy() { var d = LastScanDone; if (d != null) CopyCode(d.Code); }

        // --snap: the prompt (one login, several, none, a different key), the code after saving, locked / nothing found (made-up)
        public void SnapScan124(string what)
        {
            var t = Active; t.Url = "https://accounts.zqsite.example/settings/2fa"; UpdateBar();
            var one = new List<KeysScanItem> { new KeysScanItem { Id = "a", Title = "ZQ Site", Username = "player.one@example.com" } };
            var many = new List<KeysScanItem> { new KeysScanItem { Id = "a", Title = "ZQ Site", Username = "player.one@example.com", HasTotp = true }, new KeysScanItem { Id = "b", Title = "ZQ Site (work)", Username = "p.one@work.example" } };
            Func<List<KeysScanItem>, KeysScan> scan = items => new KeysScan { Token = "x", Issuer = "ZQ Site", Account = "player.one@example.com", Site = "zqsite.example", Host = "accounts.zqsite.example", NewTitle = "ZQ Site", Items = items };
            StackPanel sp;
            if (what == "one") sp = Panels.ScanPrompt(this, scan(one), "a");
            else if (what == "pick") sp = Panels.ScanPrompt(this, scan(many), "a");
            else if (what == "new") sp = Panels.ScanPrompt(this, scan(new List<KeysScanItem>()), "new");
            else if (what == "done") sp = Panels.ScanDone(this, new KeysScanDone { Id = "a", Title = "ZQ Site", Username = "player.one@example.com", State = "added", Code = "492039", Left = 21 });
            else { sp = new StackPanel(); sp.Children.Add(Panels.ScanMessage(what == "locked" ? "Hallow Keys is locked - unlock it, then scan again." : "No QR code found on this page. Scroll so the whole QR code shows, then try again.")); }
            SnapAddRight(Ui.Flyout(sp, 340), 150);
        }
    }

    public static partial class Panels
    {
        public static TextBlock ScanMessage(string text) { var m = Ui.Muted(text, 12); m.Margin = new Thickness(12, 8, 12, 8); return m; }
        static Button Choice(string title, string sub, bool on, Action pick)
        {
            var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) }); g.ColumnDefinitions.Add(new ColumnDefinition());
            var dot = new Ellipse { Width = 12, Height = 12, StrokeThickness = 1.5, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(2, 0, 0, 0) };
            dot.SetResourceReference(Shape.StrokeProperty, on ? "AccentBrush" : "Muted"); if (on) dot.SetResourceReference(Shape.FillProperty, "AccentBrush");
            g.Children.Add(dot);
            var tx = new StackPanel(); tx.Children.Add(Ui.T(title, 12.5, true, "Text")); if (!string.IsNullOrEmpty(sub)) tx.Children.Add(Ui.Muted(sub, 11.5));
            Grid.SetColumn(tx, 1); g.Children.Add(tx);
            var b = new Button { Content = g, Style = Ui.S("MenuRow"), Tag = on ? "on" : "off" };
            b.Click += (s, e) => pick();
            return b;
        }
        static StackPanel Buttons(params Button[] bs) { var r = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) }; foreach (var b in bs) { b.Margin = new Thickness(0, 0, 8, 4); r.Children.Add(b); } var sp = new StackPanel(); sp.Children.Add(r); return sp; }
        // "Add 2FA to <login>?" - which login (the code's account first), or a new login for the site
        public static StackPanel ScanPrompt(BrowserWindow w, KeysScan s, string pick)
        {
            var sp = new StackPanel { Margin = new Thickness(12, 10, 12, 8) };
            var it = s.Items.FirstOrDefault(i => i.Id == pick); bool single = s.Items.Count == 1;
            var who = string.Join(" · ", new[] { s.Issuer, s.Account }.Where(x => !string.IsNullOrEmpty(x)));
            sp.Children.Add(Ui.T(pick == "new" ? (s.Items.Count > 0 ? "Save as a new login?" : "No login for " + (s.Site.Length > 0 ? s.Site : s.Host) + " yet") : single ? "Add 2FA to " + it.Title + "?" : "Which login is this 2FA code for?", 14, true, "Text", 2));
            sp.Children.Add(Ui.Muted("Found a 2FA setup code" + (who.Length > 0 ? " for " + who : "") + ".", 11.5, 6));
            if (!single || pick == "new")
            {
                foreach (var i in s.Items) { var id = i.Id; sp.Children.Add(Choice(i.Title, i.Username, pick == id, () => w.ScanPick(id))); }
                sp.Children.Add(Choice("New login: " + (s.NewTitle.Length > 0 ? s.NewTitle : s.Site), s.Account.Length > 0 ? s.Account : "for " + s.Site, pick == "new", () => w.ScanPick("new")));
            }
            else sp.Children.Add(Choice(it.Title, it.Username, true, () => { }));
            if (it != null && it.Same) sp.Children.Add(Ui.T("This login already has this 2FA key.", 11.5, false, "AmberText"));
            else if (it != null && it.HasTotp) { var warn = Ui.T("This login already has a different 2FA key. Replacing it keeps the old one in the login as \"Old 2FA key\".", 11.5, false, "AmberText"); warn.Margin = new Thickness(0, 6, 0, 0); sp.Children.Add(warn); }
            var go = new Button { Content = it != null && it.HasTotp && !it.Same ? "Replace 2FA key" : it != null && it.Same ? "Show the code" : pick == "new" ? "Save login with 2FA" : "Add 2FA", Style = Ui.S("Accent"), Tag = "go" };
            go.Click += async (a, b) => { var m = await w.ScanSave(); if (w.LastScanDone == null) w.Toast(m, 5); };
            var no = new Button { Content = "Not now", Style = Ui.S("Ghost"), Tag = "cancel" }; no.Click += (a, b) => w.ScanCancel();
            sp.Children.Add(Buttons(go, no));
            if (single && pick != "new") { var l = new Button { Content = "Save as a new login instead", Style = Ui.S("Ghost"), FontSize = 11.5, HorizontalAlignment = HorizontalAlignment.Left, Tag = "new" }; l.SetResourceReference(Control.ForegroundProperty, "Muted"); l.Click += (a, b) => w.ScanPick("new"); sp.Children.Add(l); }
            var note = Ui.Muted("Hallow Keys read the code on this PC - the browser never sees the key.", 10.5); note.Margin = new Thickness(0, 6, 0, 0); sp.Children.Add(note);
            return sp;
        }
        // after saving: the current code to type, with Fill it / Copy
        public static StackPanel ScanDone(BrowserWindow w, KeysScanDone d)
        {
            var sp = new StackPanel { Margin = new Thickness(12, 10, 12, 8) };
            sp.Children.Add(Ui.T(d.State == "created" ? "Saved " + d.Title + " with 2FA" : d.State == "same" ? d.Title + " already had this 2FA key" : "2FA added to " + d.Title, 14, true, "Text", 2));
            sp.Children.Add(Ui.Muted("Type this code into the site's \"enter the code\" box:", 11.5, 4));
            var code = Ui.T(KeysLink.Spaced(d.Code), 28, true, "Text"); code.Tag = "code"; sp.Children.Add(code);
            var left = Ui.Muted("New code in " + d.Left + " s", 11.5); left.Tag = "left"; sp.Children.Add(left);
            var fill = new Button { Content = "Fill it", Style = Ui.S("Accent"), Tag = "go", ToolTip = "Fills the code into this page's 2FA box" };
            fill.Click += async (a, b) => { var m = await w.ScanFill(); w.Toast(m, 5); };
            var copy = new Button { Content = "Copy", Style = Ui.S("Ghost"), Tag = "copy", ToolTip = "Copies the code (cleared from the clipboard in 30 seconds)" }; copy.Click += (a, b) => { w.ScanCopy(); w.Toast("2FA code copied - it's cleared from the clipboard in 30 seconds.", 4); };
            var done = new Button { Content = "Done", Style = Ui.S("Ghost"), Tag = "done" }; done.Click += (a, b) => w.ScanClose();
            sp.Children.Add(Buttons(fill, copy, done));
            return sp;
        }
        public static void ScanDoneRefresh(StackPanel sp, KeysScanDone d)
        {
            if (sp == null) return;
            foreach (var t in sp.Children.OfType<TextBlock>()) { if ((t.Tag as string) == "code") t.Text = KeysLink.Spaced(d.Code); if ((t.Tag as string) == "left") t.Text = "New code in " + Math.Max(0, d.Left) + " s"; }
        }
        // the key menu's row (https pages, Keys unlocked)
        static void KeysMenu124(BrowserWindow w, KeysFlyoutState st, StackPanel sp)
        {
            if (!KeysFill.IsHttps(st.Tab.Url)) return;
            if (sp.Children.Count > 1) sp.Children.Add(Sep());
            var r = Ui.MenuRow("expand", "Scan QR code on this page", null, null); r.ToolTip = "Adds this site's 2FA setup QR code to its login in Hallow Keys";
            r.Click += async (a, b) => { if (st.Popup != null) st.Popup.IsOpen = false; var msg = await w.ScanQrPicked(st); if (msg != null) w.Toast(msg, 6); };
            sp.Children.Add(r);
        }
    }
}
