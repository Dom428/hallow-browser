// Hallow Browser 1.28.5 - developer test commands (only with HALLOW_BROWSER_TESTDIR, like the others): the page's account, the grouped list,
// "Couldn't fill this page - Copy password". Never a password: the copy is only described ("password (N characters)"), and in a test folder
// the real clipboard is never touched.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace HallowBrowser
{
    public static partial class TestHooks
    {
        static string V1285(BrowserWindow w, string cmd, string arg)
        {
            switch (cmd)
            {
                case "state":
                    return Program.OnUi(w, () =>
                    {
                        var k = w.Kf;
                        return "ok " + js.Serialize(new Dictionary<string, object> {
                            { "account", BrowserWindow.LastAccount }, { "from", BrowserWindow.LastAccountFrom }, { "listAccount", k == null ? null : k.Account },
                            { "rows", w.KfRowsShown() }, { "hi", k == null ? -1 : k.Rows.FindIndex(r => r.Hi) }, { "hiFocus", k != null && k.Panel != null && k.Panel.Children.OfType<System.Windows.Controls.Button>().Any(b => b.Uid == "hi") },
                            { "cantFills", BrowserWindow.KfCantFills }, { "why", BrowserWindow.LastCantFillWhy }, { "copies", BrowserWindow.PwCopies }, { "copied", w.LastCopiedNote },
                            { "toast", w.LastToast }, { "actions", w.LastToastActions }, { "fills", BrowserWindow.KfFills }, { "auto", BrowserWindow.KfAutoFills } });
                    });
                case "copy":      // a click on the toast's "Copy password"
                    return Program.OnUi(w, () => "ok " + w.PressToastAction("Copy password"));
                case "account":   // which account the active tab's page is for (the same code the list runs)
                    return Async(w, async () => { var t = w.Active; if (t == null || t.Core == null) return "error no page"; return "ok " + (await w.AccountFor(t, t.Core, t.Core.Source) ?? ""); });
                case "clearcopy": return Program.OnUi(w, () => { w.LastCopiedNote = null; return "ok"; });
            }
            return "error unknown test command";
        }
    }
}
