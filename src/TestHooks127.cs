// Hallow Browser 1.27 - developer test commands (only with HALLOW_BROWSER_TESTDIR, like the others): where the strong password came
// from, what Settings > Passwords shows about Hallow Keys, and the learn-as-you-go prompt - opened, read and answered through the same
// code the key's click and the prompt's buttons run (off-screen the prompt never opens on screen). Never a password.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace HallowBrowser
{
    public static partial class TestHooks
    {
        static string V127(BrowserWindow w, string cmd, string arg)
        {
            string rest; var first = Split(arg, out rest);
            switch (cmd)
            {
                case "state":   // the prompt, the counters, where the last strong password came from
                    return Program.OnUi(w, () =>
                    {
                        var o = w.Learn;
                        return "ok " + js.Serialize(new Dictionary<string, object> {
                            { "open", o != null }, { "prompt", o == null || o.Ns == null ? null : KeysLearn.Prompt(o.Ns) }, { "user", o == null || o.Ns == null ? null : o.Ns.Username },
                            { "site", o == null || o.Ns == null ? null : o.Ns.Site }, { "from", o == null ? null : o.FromSignIn ? "signin" : "menu" }, { "state", o == null ? null : o.State },
                            { "msg", o == null ? null : o.Msg }, { "canSave", o != null && o.CanSave }, { "shown", BrowserWindow.LearnShown }, { "added", BrowserWindow.LearnAdded },
                            { "refused", BrowserWindow.LearnRefused }, { "why", BrowserWindow.LearnLastWhy }, { "gen", BrowserWindow.KfLastGen }, { "toast", w.LastToast },
                            { "kfNote", w.Kf == null ? null : w.Kf.Note }, { "pendingSave", w.PendingLogin != null } });
                    });
                case "keymenu":   // the click on the key: the menu, then Keys' learn hint
                    return Async(w, async () => { if (w.Active == null) return "error no tab"; Panels.Keys(w, null); return "ok " + await w.LearnFromKeyMenu(w.Active); });
                case "answer":    // add | later | never | fill | done | save - as the prompt's buttons
                    return Async(w, async () => "ok " + await w.AnswerLearn(first));
                case "allowed":   // what Settings > Passwords shows about Hallow Keys (all of it)
                    return Async(w, async () =>
                    {
                        var a = await Task.Run(() => KeysLink.Running() ? KeysLink.Allowed() : new KeysAllow { State = "off" });
                        return "ok " + js.Serialize(new Dictionary<string, object> { { "state", a.State }, { "fromPrefs", a.FromPrefs }, { "logins", a.Logins }, { "totp", a.Totp }, { "cards", a.Cards },
                            { "contacts", a.Contacts }, { "instant", a.Instant }, { "saveNew", a.SaveNew }, { "saveUpdate", a.SaveUpdate }, { "lines", KeysLearn.AllowLines(a).Select(l => l.Item1).ToList() } });
                    });
            }
            return "error unknown test command";
        }
    }
}
