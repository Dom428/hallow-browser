// Hallow Browser 1.28.4 - developer test commands (only with HALLOW_BROWSER_TESTDIR, like the others): the password change prompt and the
// "Unsaved password" reminder - read, picked and answered through the same code the prompt's rows and buttons run (off-screen the prompt never
// opens on screen). Never a password: only whether one is held, and how many secrets the crash reports leave out.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace HallowBrowser
{
    public partial class BrowserWindow
    {
        public void LoginTimedOut() { ClearLogin(); }   // tests: as the prompt's 3-minute timer does
    }

    public static partial class TestHooks
    {
        static string V1284(BrowserWindow w, string cmd, string arg)
        {
            string rest; var first = Split(arg, out rest);
            switch (cmd)
            {
                case "state":
                    return Program.OnUi(w, () =>
                    {
                        var x = Program.Windows.FirstOrDefault(y => y.PendingLogin != null) ?? w; var o = x.PendingLogin; var t = w.Active;
                        return "ok " + js.Serialize(new Dictionary<string, object> {
                            { "pending", o != null }, { "kind", o == null ? null : o.Kind }, { "state", o == null ? null : o.State }, { "user", o == null ? null : o.User },
                            { "head", o == null || o.Kind != "change" ? null : ChangeRules.Head(o) }, { "sub", o == null || o.Kind != "change" ? null : ChangeRules.Sub(o) },
                            { "action", o == null || o.Kind != "change" ? null : ChangeRules.Action(o) }, { "canAnswer", o != null && o.Kind == "change" && ChangeRules.CanAnswer(o) },
                            { "items", o == null ? new List<string>() : o.Items.Select(i => i.Username + "|" + i.Title).ToList() },
                            { "pick", o == null ? null : o.Pick == "new" || o.Pick == "" ? o.Pick : o.Items.FindIndex(i => i.Id == o.Pick).ToString() },
                            { "native", o != null && o.Native }, { "fromGen", o != null && o.FromGen }, { "hasCurrent", o != null && !string.IsNullOrEmpty(o.Current) }, { "hint", o == null ? null : o.Hint }, { "site", o == null ? null : o.Site },
                            { "offers", BrowserWindow.LoginOffers }, { "changeOffers", BrowserWindow.ChangeOffers }, { "note", w.LastLoginNote }, { "toast", w.LastToast },
                            { "genHeld", t != null && t.GenPw != null }, { "genSite", t == null ? null : t.GenSite }, { "genShown", w.GenShowsFor(t) }, { "genBtn", w.GenButtonShown }, { "keyShown", w.KeyButtonShown },
                            { "genRemembered", BrowserWindow.GenRemembered }, { "genOpens", BrowserWindow.GenReminderOpens }, { "genWhy", BrowserWindow.GenLastWhy },
                            { "secrets", Crash.Secrets.Length }, { "genSecret", t != null && t.GenPw != null && Crash.Secrets.Contains(t.GenPw) },
                            { "rows", w.KfRowsShown() } });
                    });
                case "pick":    // <n> | new: a click on that row of the picker
                    return Program.OnUi(w, () =>
                    {
                        var x = Program.Windows.FirstOrDefault(y => y.PendingLogin != null); if (x == null) return "error nothing asked"; var o = x.PendingLogin;
                        int n; if (first == "new") x.ChangePick("new"); else if (int.TryParse(first, out n) && n >= 0 && n < o.Items.Count) x.ChangePick(o.Items[n].Id); else return "error no such row";
                        return "ok " + o.Pick;
                    });
                case "user":    // <text>: typed into the username box
                    return Program.OnUi(w, () => { var x = Program.Windows.FirstOrDefault(y => y.PendingLogin != null); if (x == null) return "error nothing asked"; x.PendingLogin.User = arg; return "ok"; });
                case "answer":  // save | later | never: the prompt's buttons
                    return Async(w, async () => { var x = Program.Windows.FirstOrDefault(y => y.PendingLogin != null); if (x == null) return "error nothing asked"; return "ok " + await x.AnswerLogin(arg.Trim()); });
                case "gensave": // a click on "Unsaved password - save it"
                    return Async(w, async () => "ok " + (await w.SaveGenPassword(w.Active) ?? "offered"));
                case "expire":  // the prompt closes unanswered (its 3-minute timer)
                    return Program.OnUi(w, () => { var x = Program.Windows.FirstOrDefault(y => y.PendingLogin != null); if (x == null) return "error nothing asked"; x.LoginTimedOut(); return "ok"; });
                case "genage":  // <minutes>: the strong password was filled that long ago (then the 30-second check runs)
                    return Program.OnUi(w, () => { int n; if (w.Active == null || !int.TryParse(first, out n)) return "error"; w.Active.GenAt = DateTime.Now.AddMinutes(-n); w.GenTick(); return "ok"; });
            }
            return "error unknown test command";
        }
    }
}
