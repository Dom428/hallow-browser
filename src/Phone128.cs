// Hallow Browser 1.28 - pages between this PC and your phone, through Hallow Remote 1.28 (and Hallow Remote for Android 1.5):
//  - Send to phone (the menu's More tools, the tab's right-click menu, Ctrl+K): the page's address and title go to Hallow Remote over
//    the family pipe ("phone-link {"url","title"}"); Remote shows them as a notice in the phone app, which opens the page in the phone's
//    own browser when you tap it. Only http and https pages; nothing goes anywhere else (no server, no account).
//  - "open-url <address>" on the family pipe: Hallow Remote hands over a page you shared on the phone ("Open on PC in Hallow Browser").
//    Only http and https - never file:, javascript:, data: or anything else, and never an address with a user name or password in it. A
//    new tab, and the window comes forward (while a game runs it doesn't: the tab waits in the background).
// Addresses and titles never go into a log or status.json.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

namespace HallowBrowser
{
    public static class PhoneLink
    {
        public const int MaxUrl = 2048;
        // the one check for both directions (Hallow Remote does the same): the address as it will be used, or null
        public static string Check(string s)
        {
            if (string.IsNullOrEmpty(s)) return null;
            s = s.Trim();
            if (s.Length == 0 || s.Length > MaxUrl || s.Any(ch => char.IsControl(ch) || char.IsWhiteSpace(ch) || ch == '"' || ch == '<' || ch == '>' || ch == '\\' || ch == '^' || ch == '`' || ch == '{' || ch == '}' || ch == '|')) return null;
            Uri u; if (!Uri.TryCreate(s, UriKind.Absolute, out u)) return null;
            if (u.Scheme != Uri.UriSchemeHttp && u.Scheme != Uri.UriSchemeHttps) return null;
            if (!s.StartsWith(u.Scheme + "://", StringComparison.OrdinalIgnoreCase)) return null;
            if (string.IsNullOrEmpty(u.Host) || u.UserInfo.Length > 0) return null;
            if (u.Host.Equals(Omni.NewTabHost, StringComparison.OrdinalIgnoreCase) || u.Host.EndsWith(".hallow", StringComparison.OrdinalIgnoreCase)) return null;   // the browser's own pages
            return s;
        }
        // what goes over the pipe to Hallow Remote (one line: the serializer escapes line breaks)
        public static string Line(string url, string title)
        {
            var t = string.IsNullOrWhiteSpace(title) ? null : title.Trim(); if (t != null && t.Length > 200) t = t.Substring(0, 200);
            return "phone-link " + Family.Json(new Dictionary<string, object> { { "url", url }, { "title", t } });
        }
        // Hallow Remote's answer in words (null = sent)
        public static string Words(string reply)
        {
            if (reply == null) return "Hallow Remote isn't running on this PC - start it to send pages to your phone.";
            if (reply == "ok" || reply.StartsWith("ok ")) return null;
            if (reply.StartsWith("error unknown command")) return "Update Hallow Remote to 1.28 or newer to send pages to your phone.";
            return reply.StartsWith("error ") ? reply.Substring(6) : reply;
        }
        public static string Why(string url) { return Check(url) == null ? "Only web pages (http and https) can be sent to your phone." : null; }
        public static int Sent, Opened;   // tests: how many went each way this run (never which)
    }

    public partial class BrowserWindow
    {
        // ---- Send to phone (menu, tab menu, Ctrl+K)
        public async Task<string> SendToPhone(Tab t)
        {
            if (t == null) return "No page";
            var url = PhoneLink.Check(t.Url);
            if (url == null) { Toast(PhoneLink.Why(t.Url), 5); return "not-web"; }
            var title = t.Title;
            var reply = await Task.Run(() => Family.Send("Remote", PhoneLink.Line(url, title), 5000));
            var why = PhoneLink.Words(reply);
            if (why != null) { Toast(why, 7); return "error " + why; }
            PhoneLink.Sent++;
            Toast("Sent to your phone - tap the notice there to open it.", 5);
            return "ok";
        }
        public UIElement SendToPhoneRow128(Tab t, Action<Action> run)
        {
            if (t == null || PhoneLink.Check(t.Url) == null) return null;
            return Ui.MenuRow("mobile-screen", "Send to phone", null, () => run(() => { var _ = SendToPhone(t); }));
        }
        // ---- "open-url" from Hallow Remote (a page shared on the phone)
        public void OpenFromPhone(string url)
        {
            var playing = Game != null;
            NewTab(url, true);
            PhoneLink.Opened++;
            if (!playing) Program.ShowWindowFor(this); else Toast("A page from your phone opened in a new tab.", 6);
        }
    }

    public static partial class Program
    {
        public static void ShowWindowFor(BrowserWindow w) { ShowWindow(w); }
    }
}
