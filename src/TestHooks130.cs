// Hallow Browser 1.30 - developer test commands (only with HALLOW_BROWSER_TESTDIR, like the others): the Hallow Keys list's icons (what
// each login row shows and where it came from), the 2FA code on a step that appears without a new page, local devices, Open and fill.
// Nothing reported here is ever a password or a code.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace HallowBrowser
{
    public static partial class TestHooks
    {
        static string V130(BrowserWindow w, string cmd, string arg)
        {
            switch (cmd)
            {
                case "state":
                    return Program.OnUi(w, () =>
                    {
                        var k = w.Kf; var icons = new List<string>();
                        if (k != null) foreach (var r in k.Rows.Where(x => x.Item != null && (x.Kind == "login" || x.Kind == "other")))
                        {
                            var tile = BrowserWindow.KfTile129(r, 16, k.Url) as FrameworkElement; string at;
                            icons.Add((r.Item.Title ?? "") + "|" + KeysIcon130.Pick(r.Item, k.Url, out at) + "|" + (tile == null ? "" : tile.Tag as string) + "|" + (r.Item.IconKind ?? "") + "|" + (r.Item.Origin ?? ""));
                        }
                        var t = w.Active;
                        return "ok " + js.Serialize(new Dictionary<string, object> {
                            { "otpEvents", BrowserWindow.OtpEvents }, { "waits", BrowserWindow.TotpWaits }, { "allowAsks", BrowserWindow.TotpAllowAsks }, { "suggests", BrowserWindow.TotpSuggests },
                            { "openFills", BrowserWindow.OpenFills }, { "last", BrowserWindow.Totp130Last }, { "totpAuto", BrowserWindow.TotpAutoFills }, { "toast", w.LastToast }, { "toastActions", w.LastToastActions },
                            { "totpNext", t == null || t.TotpNext == null ? null : t.TotpNext.Title }, { "icons", icons }, { "open", k != null && k.Panel != null } });
                    });
                case "toast":     // <label...>: press a button on the toast (as a click)
                    return Program.OnUi(w, () => w.PressToastAction(arg) ? "ok" : "error no such button");
                case "favicon":   // <url>: is an icon kept for it (or a parent domain)?
                    return "ok " + (SiteIcons.Image(arg) != null ? "yes" : "no") + " " + (SiteIcons.HasExact(arg) ? "exact" : "-");
            }
            return "error unknown test command";
        }
    }
}
