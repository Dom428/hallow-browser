// Hallow Browser 1.24 - developer test commands (only with HALLOW_BROWSER_TESTDIR, like the others): "Scan QR code on this page".
// They call the same code the key menu's row and the prompt's buttons call; nothing here reads the real screen or clipboard.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Controls;

namespace HallowBrowser
{
    public static partial class TestHooks
    {
        // the prompt on screen as text: titles, choices ("on|" / "off|" + title), warnings, buttons ("btn:" + text)
        static List<string> ScanLines(StackPanel sp)
        {
            var o = new List<string>(); if (sp == null) return o;
            foreach (var c in sp.Children)
            {
                var tb = c as TextBlock; var b = c as Button; var inner = c as StackPanel;
                if (tb != null) o.Add(tb.Text);
                else if (b != null && b.Content is Grid) o.Add((b.Tag as string) + "|" + string.Join(" / ", ((Grid)b.Content).Children.OfType<StackPanel>().SelectMany(s => s.Children.OfType<TextBlock>()).Select(t => t.Text)));
                else if (b != null) o.Add("btn:" + b.Content);
                else if (inner != null) foreach (var wp in inner.Children.OfType<WrapPanel>()) foreach (var bb in wp.Children.OfType<Button>()) o.Add("btn:" + bb.Content);
            }
            return o;
        }
        static string V124(BrowserWindow w, string cmd, string arg)
        {
            switch (cmd)
            {
                case "scan":    // the key menu's "Scan QR code on this page" (after test-keys-click opened the menu)
                    return Async(w, async () => { var st = Panels.LastKeys; if (st == null) return "error no menu"; var m = await w.ScanQrPicked(st); return "ok " + js.Serialize(new Dictionary<string, object> { { "msg", m }, { "lines", ScanLines(w.ScanPanel) } }); });
                case "state":
                    return Program.OnUi(w, () =>
                    {
                        var s = w.LastScan; var d = w.LastScanDone;
                        return "ok " + js.Serialize(new Dictionary<string, object> {
                            { "scan", s == null ? null : new Dictionary<string, object> { { "issuer", s.Issuer }, { "account", s.Account }, { "site", s.Site }, { "items", s.Items.Select(i => i.Title + "|" + i.Username + "|" + i.HasTotp + "|" + i.Same).ToList() }, { "token", s.Token.Length } } },
                            { "done", d == null ? null : new Dictionary<string, object> { { "title", d.Title }, { "state", d.State }, { "code", d.Code }, { "left", d.Left } } },
                            { "note", w.LastScanNote }, { "lines", ScanLines(w.ScanPanel) }, { "rowShown", w.Active != null && w.Active.KeysScan }, { "copied", w.LastCopiedNote }, { "toast", w.LastToast } });
                    });
                case "pick":    // <n> | new
                    return Program.OnUi(w, () => { var s = w.LastScan; if (s == null) return "error nothing scanned"; int n; w.ScanPick(arg == "new" ? "new" : int.TryParse(arg, out n) && n < s.Items.Count ? s.Items[n].Id : "new"); return "ok " + js.Serialize(ScanLines(w.ScanPanel)); });
                case "add":     // the prompt's main button
                    return Async(w, async () => { var m = await w.ScanSave(); return "ok " + js.Serialize(new Dictionary<string, object> { { "msg", m }, { "lines", ScanLines(w.ScanPanel) } }); });
                case "cancel": return Program.OnUi(w, () => { w.ScanCancel(); return "ok"; });
                case "fill": return Async(w, async () => "ok " + await w.ScanFill());
                case "copy": return Program.OnUi(w, () => { w.ScanCopy(); return "ok " + w.LastCopiedNote; });
            }
            return "error unknown test command";
        }
    }
}
