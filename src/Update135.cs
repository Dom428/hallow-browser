// Hallow Browser 1.35 - the update notice has its own button, and "Check for updates" turns into "Update to ..." when there is one.
using System;
using System.Threading.Tasks;
using System.Windows.Controls;

namespace HallowBrowser
{
    public partial class BrowserWindow
    {
        public static string UpdateText135(Version v) { return v == null ? "Check for updates" : "Update to " + Updater.Ver(v); }

        /// the notice: what is out, and the button that installs it
        public void OfferUpdate()
        {
            if (Update == null) return;
            ToastWith("Hallow Browser " + Updater.Ver(Update.Version) + " is out. It restarts with your tabs.", 20, Tuple.Create("Update now", "download", (Action)(() => Panels.DoUpdate(this))), Tuple.Create("Later", (string)null, (Action)(() => { })));
        }

        /// Settings > About: checks, then becomes the update button itself
        public ContentControl UpdateButton135()
        {
            var host = new ContentControl { Focusable = false }; Action draw = null;
            draw = () =>
            {
                if (Update != null) { host.Content = Ui.Btn(UpdateText135(Update.Version), () => Panels.DoUpdate(this), true, "download"); return; }
                host.Content = Ui.Btn(UpdateText135(null), () =>
                {
                    Toast("Checking...", 2);
                    Task.Run(() => Updater.Latest()).ContinueWith(r => Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (Updater.IsNewer(r.Result)) { Update = r.Result; draw(); OfferUpdate(); }
                        else Toast(r.Result == null ? "The update server couldn't be reached." : "You have the newest version.", 4);
                    })));
                }, false, "arrows-rotate");
            };
            draw(); return host;
        }
    }
}
