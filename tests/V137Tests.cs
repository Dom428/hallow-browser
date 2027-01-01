// Hallow Browser 1.37 - what counts as uploading, and the list of sites that never sleep (no page, made-up numbers).
using System;
using System.Collections.Generic;

namespace HallowBrowser.Tests
{
    public static class V137
    {
        static void Ok(bool c, string what) { Run.Ok(c, "1.37 " + what); }
        const long MB = 1024 * 1024;
        public static void All()
        {
            var t = new DateTime(2026, 12, 31, 20, 0, 0); var u = new UploadTracker();
            Ok(!u.Busy(t), "uploads: nothing sent - not uploading");
            u.Start("1", 900); Ok(u.Going == 0 && !u.Busy(t), "uploads: a small message isn't an upload");
            u.Start("2", 200 * 1024); Ok(!u.Busy(t), "uploads: 200 KB on its way isn't one yet");
            u.Start("3", 5000 * MB); Ok(u.Busy(t) && u.Busy(t.AddHours(5)), "uploads: one huge file counts for as long as it takes");
            u.End("3", t); Ok(u.Busy(t.AddSeconds(119)) && !u.Busy(t.AddSeconds(121)), "uploads: two more minutes after the last piece, then it may sleep");
            u = new UploadTracker();
            for (int i = 0; i < 5; i++) { u.Start("p" + i, 256 * 1024); u.End("p" + i, t.AddSeconds(i * 10)); }
            Ok(u.Busy(t.AddSeconds(60)), "uploads: many small pieces add up");
            u = new UploadTracker(); u.Owner("w", "1"); u.Start("1", 8 * MB); u.Start("2", 100 * 1024); u.Drop("w");
            Ok(!u.Busy(t) && u.Going == 1, "uploads: a worker that ended takes only its own requests along");
            u.Start("9", 8 * MB); u.Reset(); Ok(!u.Busy(t), "uploads: another page starts at nothing");
            u.Start("4", 8 * MB); u.End("4", t); Ok(u.Busy(t.AddSeconds(30)), "uploads: a piece that failed keeps it awake for the retry");
            u.End("nope", t); u.End(null, t); Ok(true, "uploads: unknown requests are ignored");
            Ok(UploadTracker.Length("{\"requestId\":\"7.1\",\"headers\":{\"Host\":\"nas\",\"Content-Length\":\"5242880\"}}") == 5 * MB && UploadTracker.Length("{\"headers\":{\"content-length\":\"12\"}}") == 12, "uploads: the size is read from the headers, either spelling");
            Ok(UploadTracker.Length("{\"headers\":{}}") == 0 && UploadTracker.Length(null) == 0 && UploadTracker.RequestId("{\"requestId\":\"7.1\",\"x\":1}") == "7.1", "uploads: no body - no size");

            Ok(AwakeRules.Clean("https://192.168.1.20:9443/desktop/#/login") == "192.168.1.20" && AwakeRules.Clean(" NAS.local ") == "nas.local" && AwakeRules.Clean("www.example.com") == "example.com", "awake sites: an address becomes the site's name");
            Ok(AwakeRules.Clean("") == null && AwakeRules.Clean("two words") == null && AwakeRules.Clean("file:///c:/x") == null && AwakeRules.Clean("hallow://settings") == null, "awake sites: anything else is refused");
            var l = new List<string> { "192.168.1.20" };
            Ok(AwakeRules.Has(l, "https://192.168.1.20:9443/x") && !AwakeRules.Has(l, "https://192.168.1.21/") && !AwakeRules.Has(l, Omni.NewTabUrl) && !AwakeRules.Has(null, "https://a.com"), "awake sites: any port, only that site");
            var s = new BrowserSettings { AwakeSites = new List<string> { "https://Nas.local/", "nas.local", "", null } }; s.Fix();
            Ok(s.AwakeSites.Count == 1 && s.AwakeSites[0] == "nas.local", "awake sites: the saved list is tidied");
        }
    }
}
