// Hallow Browser 1.32 - the engine's preference files are written once, not on every start (from the 1.31 start-up notes).
// Before the engine starts, the browser puts three choices into each profile's "Preferences" (third-party cookies twice, Do Not
// Track). 1.31 read, parsed and wrote the whole file back on every start - it grows to hundreds of KB with use. Now a quick look
// at the text: when each key is there exactly once, compact as Chromium and the browser write it, with the wanted value, the file is
// left alone (not parsed, not written). Anything else - a changed choice, a key missing or there twice, another layout - takes 1.31's
// full path, so a change always gets in. The same for the spelling words ("Custom Dictionary.txt", written only when they change)
// and "Local State" (not parsed when there's no secure DNS to take out).
using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace HallowBrowser
{
    public static partial class Engine
    {
        public static int PrefsSkipped, PrefsWritten;   // tests: files left alone / written this process
        static int Count(string text, string key, out string value)
        {
            value = null; int n = 0, i = 0;
            var k = "\"" + key + "\":";
            while ((i = text.IndexOf(k, i, StringComparison.Ordinal)) >= 0)
            {
                n++; i += k.Length;
                var m = Regex.Match(text.Substring(i, Math.Min(12, text.Length - i)), "^(true|false|-?[0-9]+)");
                value = m.Success ? m.Value : "?";
            }
            return n;
        }
        // true = the Preferences text already has exactly what WritePrefs would put in
        public static bool PrefsMatch(string text, BrowserSettings s)
        {
            if (string.IsNullOrEmpty(text) || s == null) return false;
            string v;
            if (Count(text, "cookie_controls_mode", out v) != 1 || v != (s.BlockThirdPartyCookies ? "1" : "0")) return false;
            if (Count(text, "block_third_party_cookies", out v) != 1 || v != (s.BlockThirdPartyCookies ? "true" : "false")) return false;
            if (Count(text, "enable_do_not_track", out v) != 1 || v != (s.DoNotTrack ? "true" : "false")) return false;
            // the two cookie keys belong inside "profile"; Do Not Track at the top: a quick check that "profile" is an object before them
            int p = text.IndexOf("\"profile\":{", StringComparison.Ordinal);
            return p >= 0 && p < text.IndexOf("\"cookie_controls_mode\":", StringComparison.Ordinal) && p < text.IndexOf("\"block_third_party_cookies\":", StringComparison.Ordinal);
        }
        public static bool SameText(string file, string text)
        {
            try { var fi = new FileInfo(file); if (!fi.Exists || fi.Length > 4 * 1024 * 1024) return false; return File.ReadAllText(file, Encoding.UTF8) == text; } catch { return false; }
        }
    }
}
