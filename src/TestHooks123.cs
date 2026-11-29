// Hallow Browser 1.23 - developer test commands (only with HALLOW_BROWSER_TESTDIR, like the others): 2FA codes, cards and contact info
// from Hallow Keys. Clicks in the key menu call the same code its rows call; a click on the in-page chip goes in through DevTools input
// (a real, trusted click inside the off-screen page - never the real mouse).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace HallowBrowser
{
    public static partial class TestHooks
    {
        static string V123(BrowserWindow w, string cmd, string arg)
        {
            string rest; var first = Split(arg, out rest);
            switch (cmd)
            {
                case "state":   // the active tab's Hallow Keys state (titles only)
                    return Program.OnUi(w, () =>
                    {
                        var t = w.Active; if (t == null) return "error no tab";
                        var cvc = w.CvcFor(t);
                        return "ok " + js.Serialize(new Dictionary<string, object> {
                            { "logins", t.KeysItems == null ? -1 : t.KeysItems.Count }, { "totp", t.KeysTotp == null ? new List<string>() : t.KeysTotp.Select(i => i.Title).ToList() },
                            { "cards", t.KeysCards == null ? new List<string>() : t.KeysCards.Select(c => c.Title + "|" + c.Sub + "|" + c.HasCvc).ToList() },
                            { "contacts", t.KeysContacts == null ? new List<string>() : t.KeysContacts.Select(c => c.Title + "|" + c.Sub).ToList() },
                            { "off", t.KeysOff ?? new List<string>() }, { "cvcPending", cvc == null ? null : cvc.Title }, { "totpNext", t.TotpNext == null ? null : t.TotpNext.Title },
                            { "chipOpens", BrowserWindow.KeyChipOpens }, { "totpAuto", BrowserWindow.TotpAutoFills }, { "copied", w.LastCopiedNote }, { "toast", w.LastToast }, { "key", w.KeyButtonShown } });
                    });
                case "totp":    // <n>: "Fill 2FA code" for the n-th login in the menu
                {
                    int n; if (!int.TryParse(first, out n)) return "error";
                    return Async(w, async () => { var st = Panels.LastKeys; if (st == null || st.Tab.KeysTotp == null || n >= st.Tab.KeysTotp.Count) return "error nothing to pick"; return "ok " + await w.FillTotpPicked(st, st.Tab.KeysTotp[n]); });
                }
                case "card":    // <n>: a card (first click)
                {
                    int n; if (!int.TryParse(first, out n)) return "error";
                    return Async(w, async () => { var st = Panels.LastKeys; if (st == null || st.Tab.KeysCards == null || n >= st.Tab.KeysCards.Count) return "error nothing to pick"; return "ok " + await w.FillCardPicked(st, st.Tab.KeysCards[n], false); });
                }
                case "cvc":     // the second click: "Fill the security code"
                    return Async(w, async () => { var st = Panels.LastKeys; if (st == null) return "error no menu"; var c = w.CvcFor(st.Tab); if (c == null) return "error no security code waiting"; return "ok " + await w.FillCardPicked(st, new KeysCard { Id = c.Id, Title = c.Title, HasCvc = true }, true); });
                case "cvc-forced":   // the security code asked for without the first fill (the menu has no such row: must not happen)
                    return Program.OnUi(w, () => { var st = Panels.LastKeys; return "ok " + (st == null || w.CvcFor(st.Tab) == null ? "no row" : "row"); });
                case "contact": // <n>: an Identity item
                {
                    int n; if (!int.TryParse(first, out n)) return "error";
                    return Async(w, async () => { var st = Panels.LastKeys; if (st == null || st.Tab.KeysContacts == null || n >= st.Tab.KeysContacts.Count) return "error nothing to pick"; return "ok " + await w.FillContactPicked(st, st.Tab.KeysContacts[n]); });
                }
                case "rows":    // the key menu's rows as text (opens it like a click on the key)
                    return Program.OnUi(w, () => { var st = Panels.Keys(w, null); if (st == null) return "error no tab"; return "ok " + js.Serialize(Panels.KeysRowsShown(st)); });
                case "click":   // <x> <y>: a trusted left click inside the active tab's page (DevTools input)
                {
                    double x, y; if (!double.TryParse(first, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out x) || !double.TryParse(rest, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out y)) return "error";
                    return Async(w, async () =>
                    {
                        var t = w.Active; if (t == null || t.Core == null) return "error no view";
                        foreach (var type in new[] { "mouseMoved", "mousePressed", "mouseReleased" })
                            await t.Core.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent", js.Serialize(new Dictionary<string, object> { { "type", type }, { "x", x }, { "y", y }, { "button", type == "mouseMoved" ? "none" : "left" }, { "buttons", type == "mousePressed" ? 1 : 0 }, { "clickCount", 1 } }));
                        await Task.Delay(400);
                        return "ok " + BrowserWindow.KeyChipOpens;
                    });
                }
                case "look":    // light | dark: the browser's look (the chip follows it)
                    return Program.OnUi(w, () => { Look.IsLight = arg == "light"; return "ok"; });
                case "recheck": // look at the active page again (as after a load)
                    return Async(w, async () => { var t = w.Active; if (t == null || t.Core == null) return "error no view"; await w.RecheckKeys(t); return "ok"; });
            }
            return "error unknown test command";
        }
    }
}
