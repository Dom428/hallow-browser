// Hallow Browser 1.28.3 - which saved website matched (with Hallow Keys 2.25): Keys only ever offers a login on a page when one of the websites
// saved IN that login matches the page, and since 2.25 its "match" answer says which one ("matched": the saved host). When the login's title
// names another site - a login titled "microsoft.com" offered on chatgpt.com because chatgpt.com is saved in it too - the inline list's second
// line and the key menu say so: "microsoft.com - saved for chatgpt.com". Titles that aren't site names, or name the same site, stay as they
// were; an older Keys (no "matched") changes nothing.
using System;
using System.Linq;

namespace HallowBrowser
{
    public static partial class KeysLink
    {
        // the site a title names ("microsoft.com", "https://Account.Microsoft.com/x", "Microsoft.com account"), as its registrable domain, or null
        public static string TitleSite(string title)
        {
            foreach (var raw in (title ?? "").Split(new[] { ' ', '\t', '(', ')', '[', ']', ',', ';', '|', '"', '\'' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var t = raw.Trim().TrimEnd('.', ':', '-').ToLowerInvariant();
                var s = t.IndexOf("://"); if (s >= 0) t = t.Substring(s + 3);
                var cut = t.IndexOfAny(new[] { '/', '?', '#', ':' }); if (cut >= 0) t = t.Substring(0, cut);
                if (t.StartsWith("www.")) t = t.Substring(4);
                var parts = t.Split('.'); if (parts.Length < 2 || parts.Any(p => p.Length == 0 || p.Length > 63)) continue;
                var tld = parts[parts.Length - 1]; if (tld.Length < 2 || tld.Length > 24 || !tld.All(char.IsLetter)) continue;
                if (!parts.All(p => p.All(c => char.IsLetterOrDigit(c) || c == '-'))) continue;
                return KeysFill.Registrable(t);
            }
            return null;
        }
        // "<title> - saved for <host>" when the matched website isn't the title's site; the title otherwise
        public static string SavedFor(string title, string matched)
        {
            title = title ?? ""; matched = (matched ?? "").Trim().ToLowerInvariant();
            if (matched.Length == 0) return title;
            var ts = TitleSite(title); if (ts == null) return title;
            var ms = KeysFill.Registrable(matched.StartsWith("www.") ? matched.Substring(4) : matched);
            return ms == null || string.Equals(ts, ms, StringComparison.OrdinalIgnoreCase) ? title : title + " - saved for " + matched;
        }
        public static string SavedFor(KeysItem it) { return it == null ? "" : SavedFor(it.Title, it.Matched); }
    }

    public partial class BrowserWindow
    {
        // ---- --snap: the key menu with a login whose title names another site (made-up names; nothing contacted)
        public void SnapKeyMenu1283()
        {
            var t = Active; t.Url = "https://shop.example/sign-in"; t.KeysNotOpen = false; t.KeysLocked = false;
            t.KeysItems = new System.Collections.Generic.List<KeysItem> { new KeysItem { Id = "a", Title = "microsoft.com", Username = "player@example.com", Matched = "shop.example" }, new KeysItem { Id = "b", Title = "Hallow Shop", Username = "alt.player@example.com", Matched = "shop.example" } };
            UpdateBar();
            var st = Panels.Keys(this, null);
            var f = Ui.Flyout(st.Panel, 340); SnapAddRight(f, 150);
        }
    }
}
