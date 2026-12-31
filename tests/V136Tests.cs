// Hallow Browser 1.36 - Settings' list: every section has its own icon, and it exists.
using System.Linq;

namespace HallowBrowser.Tests
{
    public static class V136
    {
        public static void All()
        {
            Run.Ok(SettingsLayout.Sections.All(s => Icons.Get(SettingsLayout.IconOf(s)) != null) && SettingsLayout.Sections.Select(SettingsLayout.IconOf).Distinct().Count() == SettingsLayout.Sections.Length, "1.36 settings: every section has its own icon");
        }
    }
}
