// Hallow Browser 1.31 - a faster start (a side-by-side benchmark against Brave 159, temporary profiles: Hallow 1.30 took 0.75 s
// from launch to the first page painted, Brave 0.36-0.40 s).
// Where 1.30's start went (test-perf marks, 3 starts): settings ~75 ms (mostly .NET's JSON reader meeting its types the first time),
// the window ~145 ms, then the first tab's engine view ~190 ms - the engine's own process only started then (~400 ms in), because
// creating the environment doesn't start it.
//  - The engine warm-up: right after the environment exists, a hidden engine view (a controller in a never-shown window, no page,
//    nothing loaded into it) starts the engine's process and loads the profile - Hallow Shield included, as installed - while the
//    window is still being built. The first tab's own view then attaches to a running engine. The warm-up is closed once the first
//    tab has its view (when the browser is next idle; 15 s at most), so it never stays around.
//  - The JSON reader's contracts for profiles.json, settings.json and session.json are built on a spare core from Main's first line.
//  - The JIT's start-up profile runs from right after the "already running?" check (1.9 started it after the settings were read).
//    It still starts only in the process that becomes the browser: a link handed to a running browser never rewrites the profile.
//  - One link from another app is handed to the running browser before the profiles are read (HandOffFast, below).
//  - One compacting collection a few seconds after the start (TidyAfterStart).
//  - Hallow Shield on the very first page: once installed, Shield is part of the profile and filters from the engine's start; only a
//    profile that has never had it (its very first start) makes the first page wait for the install (BrowserWindow.CreateView).
// Tests: HALLOW_BROWSER_SPEEDOFF=warm,prime,handoff,tidy turns each off (with a test folder only), so the benchmark can measure it;
// integration test v131.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Interop;
using Microsoft.Web.WebView2.Core;

namespace HallowBrowser
{
    public static partial class Engine
    {
        static CoreWebView2Controller warm; static HwndSource warmHost; static bool warmDone;
        public static async void WarmUp()
        {
            if (Speed19.Off("warm") || Starting == null) return;
            try
            {
                var env = await Starting; if (env == null || warmDone) return;
                // a hidden pop-up window (WS_POPUP, never shown): the engine needs a window to attach a view to
                warmHost = new HwndSource(new HwndSourceParameters("Hallow Browser warm-up") { WindowStyle = unchecked((int)0x80000000), Width = 1, Height = 1 });
                var name = BrowserSettings.WebViewProfile;
                CoreWebView2Controller c;
                if (name == null) c = await env.CreateCoreWebView2ControllerAsync(warmHost.Handle);
                else { var o = env.CreateCoreWebView2ControllerOptions(); o.ProfileName = name; c = await env.CreateCoreWebView2ControllerAsync(warmHost.Handle, o); }
                Mark("warm-ready");
                warm = c; c.IsVisible = false;
                if (warmDone) DropWarm(); else { await Task.Delay(15000); DropWarm(); }
            }
            catch { DropWarm(); }
        }
        // the first tab has its own view: the warm-up has done its job
        public static void DropWarm()
        {
            warmDone = true;
            var c = warm; warm = null; if (c != null) { try { c.Close(); } catch { } Mark("warm-closed"); }
            var h = warmHost; if (c != null || h == null) { warmHost = null; if (h != null) try { h.Dispose(); } catch { } }
        }
        // closed once the browser is idle - not in the middle of the first page's start
        public static void WarmNotNeeded(System.Windows.Threading.Dispatcher d)
        {
            if (warmDone) return; warmDone = true;
            d.BeginInvoke(new Action(DropWarm), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }
        // 1.31: start-up leaves garbage behind (settings and session read, the window built, the new tab page data): one compacting
        // collection a few seconds after the start, when the browser is idle, gives it back instead of keeping the heap at its start-up peak
        public static void TidyAfterStart()
        {
            if (Speed19.Off("tidy")) return;
            try { System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce; GC.Collect(2, GCCollectionMode.Forced, true, true); Mark("tidied"); } catch { }
        }
        public static bool WarmOpen { get { return warm != null; } }   // tests
    }

    public static partial class Program
    {
        // 1.31: one link from another app while the browser runs: handed to it before the profiles are read (1.30 read and checked
        // profiles.json first, ~25 ms of the helper's ~70). Only the start-with profile is read from the file; when that browser isn't
        // running, or anything is unusual (a --profile, an app, a jump-list item, several addresses), the normal path runs as before.
        // 1.31: .NET's JSON reader is slow the first time it meets a type (it builds the type's contract): reading profiles.json and
        // settings.json took ~70 ms of the start. The contracts for the three files read at start are built on a spare core from the
        // first line of Main (an empty object each, thrown away) while the main thread parses the command line and checks for a running
        // browser.
        public static void PrimeReaders()
        {
            if (Speed19.Off("prime")) return;
            Task.Run(() => { foreach (var t in new[] { typeof(ProfileStore), typeof(BrowserSettings), typeof(Session) }) try { using (var m = new MemoryStream(new byte[] { 0x7B, 0x7D })) new System.Runtime.Serialization.Json.DataContractJsonSerializer(t).ReadObject(m); } catch { } });
        }
        static bool HandOffFast(List<string> urls, string appUrl, string jump)
        {
            if (Speed19.Off("handoff") || jump != null || appUrl != null || urls.Count != 1) return false;
            try
            {
                var f = ProfileStore.FilePath; if (!File.Exists(f)) return false;
                var m = Regex.Match(File.ReadAllText(f), "\"StartWith\"\\s*:\\s*\"([A-Za-z0-9_-]{1,64})\"");
                var id = m.Success ? m.Groups[1].Value : ProfileStore.DefaultId;
                var leaf = BrowserSettings.TestDir != null ? "Test" + Path.GetFileName(BrowserSettings.TestDir.TrimEnd('\\')) : "";
                Mutex mx; if (!Mutex.TryOpenExisting(MutexName(id, leaf), out mx)) return false;
                mx.Dispose();
                return Family.Send(PipeApp(id), "open " + urls[0], 3000) != null;
            }
            catch { return false; }
        }
    }
}
