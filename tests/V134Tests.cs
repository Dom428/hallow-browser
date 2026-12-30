// Hallow Browser 1.34 - the Graphite look: no purple left in the theme or the browser's own pages, readable text in dark and light,
// tabs that fit their strip, private windows still purple.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;

namespace HallowBrowser.Tests
{
    public static class V134
    {
        static void Ok(bool c, string what) { Run.Ok(c, what); }

        // a dark or pale grey with a violet tint (what the old look was made of): blue and red both clearly over green
        static bool PurpleGrey(int r, int g, int b) { int mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b)); return b > g + 2 && r > g + 2 && mx - mn < 60; }
        static List<string> Purples(string text)
        {
            var bad = new List<string>();
            foreach (Match m in Regex.Matches(text, "#(?:[0-9A-Fa-f]{2})?([0-9A-Fa-f]{6})(?![0-9A-Fa-f])"))
            {
                int v = Convert.ToInt32(m.Groups[1].Value, 16);
                if (PurpleGrey(v >> 16, (v >> 8) & 255, v & 255)) bad.Add(m.Value);
            }
            foreach (Match m in Regex.Matches(text, "rgba\\((\\d+),(\\d+),(\\d+)"))
                if (PurpleGrey(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value))) bad.Add(m.Value);
            return bad.Distinct().ToList();
        }
        static string Res(string name) { using (var r = new StreamReader(typeof(Program).Assembly.GetManifestResourceStream(name))) return r.ReadToEnd(); }

        public static void All()
        {
            Ok(Purples("#14101B").Count == 1 && Purples("#EEEAF5").Count == 1 && Purples("rgba(26,21,35,.6)").Count == 1 && Purples("#0F1114 #EBEDF1 #F07820 rgba(22,25,29,.6)").Count == 0, "1.34 look: the check knows the old purple greys from the new ones");
            var dark = Res("HallowBrowser.Theme.xaml"); var light = Look.LightXaml(dark, "#F07820");
            foreach (var t in new[] { Tuple.Create("dark theme", dark), Tuple.Create("light theme", light),
                Tuple.Create("new tab page", Regex.Replace(Engine.NewTabHtml("duckduckgo", "#F07820", false), "GR=\\[\\[.*?\\]\\]", "")), Tuple.Create("new tab page, light", Regex.Replace(Engine.NewTabHtml("duckduckgo", "#F07820", true), "GR=\\[\\[.*?\\]\\]", "")),
                Tuple.Create("HTTPS-only page", HttpsPage(false)), Tuple.Create("HTTPS-only page, light", HttpsPage(true)),
                Tuple.Create("Twitch pieces", Res("HallowBrowser.hallow-twitch.js")), Tuple.Create("Hallow Keys pieces", Res("HallowBrowser.keys-fill.js")) })
            {
                var bad = Purples(t.Item2);
                Ok(bad.Count == 0, "1.34 look: no purple grey in the " + t.Item1 + (bad.Count == 0 ? "" : " (" + string.Join(" ", bad) + ")"));
            }
            foreach (var g in NtLook.Gradients) Ok(Purples(g[4] + " " + g[7]).Count == 0, "1.34 look: the " + g[1] + " background stands on a neutral base");
            // text on every surface, dark and light
            foreach (var t in new[] { Tuple.Create("dark", dark), Tuple.Create("light", light) })
            {
                var rd = (ResourceDictionary)XamlReader.Parse(Accent.ApplyTo(t.Item2, "#F07820"));
                Func<string, string> col = k => Look.H(((SolidColorBrush)rd[k]).Color);
                var low = new List<string>();
                foreach (var fg in new[] { "Text", "Muted", "Lilac" })
                    foreach (var bg in new[] { "Bg", "Strip", "Bar", "Panel", "PanelHi", "TabOn", "TabHover", "FieldBg", "FieldFocus", "Rail" })
                        if (Look.Contrast(col(fg), col(bg)) < 4.5) low.Add(fg + " on " + bg + " " + Look.Contrast(col(fg), col(bg)).ToString("0.00"));
                Ok(low.Count == 0, "1.34 look: " + t.Item1 + " text >= 4.5:1 on every surface" + (low.Count == 0 ? "" : " - " + string.Join(", ", low)));
                Ok(Look.Contrast(col("Knob"), col("SwitchOff")) >= 3 && Look.Contrast(col("SwitchOff"), col("Panel")) >= 2, "1.34 look: " + t.Item1 + " - a switch that's off is easy to see");
                Ok(col("TabOn") != col("Strip"), "1.34 look: " + t.Item1 + " - the open tab stands out from the strip");
            }
            // privacy keeps its colour
            var p = BrowserWindow.PrivatePalette;
            Ok(p["Bg"] == "#1B1029" && p["Lilac"] == "#CDAEFF" && Engine.PrivateTabHtml("duckduckgo").Contains("#1B1029"), "1.34 look: private windows are still purple");
        }
        static string HttpsPage(bool light) { return HttpsRules.Interstitial("shop.example", "http://shop.example/", "it doesn't answer on a secure connection", light); }
    }
}
