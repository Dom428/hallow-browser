// Hallow Browser 1.31 - unit tests: the version, and the test-only switches of the faster start (Speed131.cs). The start itself
// (the engine warm-up, Shield on the first page, the fast link hand-off) is checked on the real browser by integration test v131.
using System;

namespace HallowBrowser.Tests
{
    public static class V131
    {
        static void Ok(bool c, string what) { Run.Ok(c, what); }
        static void Eq(object a, object b, string what) { Run.Eq(a, b, what); }
        public static void All() { Version(); Switches(); }

        static void Version()
        {
            Ok(Program.Version.StartsWith("1."), "1.31: version");
            var a = typeof(Program).Assembly;
            var fv = (System.Reflection.AssemblyFileVersionAttribute)Attribute.GetCustomAttribute(a, typeof(System.Reflection.AssemblyFileVersionAttribute));
            Eq(a.GetName().Version.ToString(), V129.Four(Program.Version), "1.31: assembly version");
            Eq(fv == null ? null : fv.Version, V129.Four(Program.Version), "1.31: file version");
        }
        static void Switches()
        {
            // outside a test folder the switches are never read: every 1.31 change is on
            if (BrowserSettings.TestDir == null)
                foreach (var w in new[] { "warm", "prime", "handoff", "tidy" }) Ok(!Speed19.Off(w), "1.31: '" + w + "' is on outside tests");
            Ok(!Engine.WarmOpen, "1.31: no engine warm-up in a process that never started the engine");
        }
    }
}
