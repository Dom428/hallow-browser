// Hallow Browser 1.35 - the update button's words.
using System;

namespace HallowBrowser.Tests
{
    public static class V135
    {
        public static void All()
        {
            Run.Eq(BrowserWindow.UpdateText135(null), "Check for updates", "1.35: no update - the button checks");
            Run.Eq(BrowserWindow.UpdateText135(new Version(1, 36)), "Update to 1.36", "1.35: an update - the button names it");
            Run.Eq(BrowserWindow.UpdateText135(new Version(1, 36, 2)), "Update to 1.36.2", "1.35: a patch release is named in full");
        }
    }
}
