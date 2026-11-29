// Hallow Browser 1.25 - developer test commands for the new tab page (only with HALLOW_BROWSER_TESTDIR, like the others): its 1.25
// settings, made-up widget data (closed tabs, downloads, reading list, bookmarks - never yours), the picture "chosen" from a test file
// (never a real dialog), weather / suggestion counters (the tests point both at a local stand-in), and an off-screen render of the page
// with a script run before the picture (the customise panel open, made-up weather). Test profiles only.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace HallowBrowser
{
    public static partial class TestHooks
    {
        // boxes that must not overlap, sideways scrolling, the panel's parts that don't fit (clipped text)
        public const string NtChecker125 = @"(function(){
var sel=['#brand','#cz','#dh','#hero','#f','.tl','.tla','#hf>section','#t'];
var els=[];sel.forEach(function(s){document.querySelectorAll(s).forEach(function(e){if(els.indexOf(e)<0)els.push(e);});});
function name(e){return e.tagName.toLowerCase()+(e.id?'#'+e.id:'')+(e.className&&typeof e.className==='string'?'.'+e.className.split(' ').join('.'):'')+' '+JSON.stringify((e.textContent||'').trim().slice(0,24));}
var vis=els.filter(function(e){var cs=getComputedStyle(e);var r=e.getBoundingClientRect();return cs.display!=='none'&&cs.visibility!=='hidden'&&r.width>1&&r.height>1;});
var over=[];for(var i=0;i<vis.length;i++)for(var j=i+1;j<vis.length;j++){var a=vis[i],c=vis[j];if(a.contains(c)||c.contains(a))continue;var x=a.getBoundingClientRect(),y=c.getBoundingClientRect();var w=Math.min(x.right,y.right)-Math.max(x.left,y.left),h=Math.min(x.bottom,y.bottom)-Math.max(x.top,y.top);if(w>1&&h>1)over.push(name(a)+' x '+name(c)+' ('+Math.round(w)+'x'+Math.round(h)+')');}
var clipped=[].slice.call(document.querySelectorAll('#pn .seg button,#pn .btn,#pn .prow>.pl>div,.w h2 span,.w h2 .act,#dh span')).filter(function(e){return e.offsetParent&&e.scrollWidth>e.clientWidth+1;}).map(function(e){return e.textContent;});
var pn=document.getElementById('pn'),pr=pn.getBoundingClientRect(),sc=document.getElementById('pnb');
return JSON.stringify({vw:innerWidth,vh:innerHeight,n:vis.length,overlaps:over,hscroll:document.documentElement.scrollWidth>innerWidth+1,scrollH:document.documentElement.scrollHeight,
clipped:clipped,panel:pn.classList.contains('open')?{l:Math.round(pr.left),r:Math.round(pr.right),hs:sc.scrollWidth>sc.clientWidth+1}:null,
tiles:[].slice.call(document.querySelectorAll('.tl span')).map(function(d){return d.textContent;}),widgets:[].slice.call(document.querySelectorAll('#hf>section')).map(function(s){return s.dataset.w;}),
clock:document.getElementById('clk').textContent,sub:document.getElementById('sub').textContent,placeholder:document.getElementById('q').placeholder,cls:document.body.className,html:document.documentElement.className,
status:[].slice.call(document.querySelectorAll('#w-status .st')).map(function(d){return d.textContent;}),bgImage:document.getElementById('bg').style.backgroundImage.slice(0,60)});})()";

        static string V125(BrowserWindow w, string cmd, string arg)
        {
            switch (cmd)
            {
                case "cfg":   // <json>: as if the customise panel sent it
                    return Program.OnUi(w, () => { w.TestNewTabMessage("hallow:nt-cfg\t" + arg); return "ok " + NtConfig.PageJson(w.S, Look.IsLight); });
                case "msg":   // <message>: as if the new tab page sent it (the source is the new tab page)
                    return Program.OnUi(w, () => { w.TestNewTabMessage(arg.Replace("\\t", "\t")); return "ok"; });
                case "settings":
                    return Program.OnUi(w, () => "ok " + js.Serialize(new Dictionary<string, object> {
                        { "theme", w.S.NtTheme }, { "dens", w.S.NtDensity }, { "align", w.S.NtAlign }, { "bg", w.S.NtBg }, { "grad", w.S.NtGradient }, { "bgImage", w.S.NtBgImage }, { "bgGame", w.S.NtBgGame },
                        { "fmt", w.S.NtClockFormat }, { "secs", w.S.NtSeconds }, { "date", w.S.NtDate }, { "greet", w.S.NtGreeting }, { "clock", w.S.NewTabClock },
                        { "search", w.S.NtSearch }, { "custom", w.S.NtSearchCustom }, { "suggest", w.S.NtSuggest }, { "rows", w.S.NtRows }, { "fill", w.S.NtTopFill }, { "tiles", w.S.NewTabTopSites },
                        { "widgets", w.S.NtWidgets }, { "todos", w.S.NtTodos.Select(t => (t.Done ? "x " : "o ") + t.Text).ToList() }, { "city", w.S.NtWeatherCity }, { "units", w.S.NtWeatherUnits }, { "place", w.S.NtWeatherPlace },
                        { "pinned", w.S.NewTabPinned.Select(p => p.Url + "|" + p.Title + "|" + p.Icon).ToList() }, { "hidden", w.S.NewTabHidden.ToList() }, { "gameCorner", w.S.GameCorner } }));
                case "counts":
                    return "ok " + js.Serialize(new Dictionary<string, object> { { "weatherRequests", NtWeather.Requests }, { "weatherSends", BrowserWindow.NtWeatherSends }, { "suggestSends", BrowserWindow.NtSuggestSends }, { "picks", BrowserWindow.NtPicks } });
                case "pickfile":   // <path>: the file the "Choose a picture" dialog gives back in this test
                    BrowserWindow.PickPictureOverride = () => arg.Length == 0 ? null : arg; return "ok";
                case "fill":   // made-up widget data: closed tabs, downloads, reading list, bookmarks bar
                    return Program.OnUi(w, () => { w.FillNewTabForTest(); return "ok"; });
                case "write":
                    return Program.OnUi(w, () =>
                    {
                        var d = w.NewTabJson(); NewTabData.Write(d);
                        var f = NewTabFamily.Build(w.S, DateTime.Now); NewTabFamily.Write(f);
                        Engine.WriteNewTab(w.S, Program.AccentHex);
                        return "ok " + js.Serialize(new Dictionary<string, object> { { "data", d }, { "family", f } });
                    });
                case "render":   // <w> <h> <light 0|1> <png|-> [script]: the page off-screen at that size, the script run before the checks and the picture
                    return Async(w, async () =>
                    {
                        var a = arg.Split(new[] { ' ' }, 5); int W = int.Parse(a[0]), H = int.Parse(a[1]); bool light = a[2] == "1";
                        var png = a[3] == "-" ? null : a[3]; var script = a.Length > 4 ? a[4] : null;
                        var page = "test125-" + (light ? "light" : "dark") + ".html"; var pf = Path.Combine(Engine.NewTabDir, page);
                        File.WriteAllText(pf, Engine.NewTabHtml(w.S, Program.AccentHex, light), new UTF8Encoding(false));
                        var keepLook = Look.IsLight; Look.IsLight = light; NewTabData.Write(w.NewTabJson());   // the page's data in that look (the browser's own look is back after)
                        var win = new Window { WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, ShowActivated = false, WindowStartupLocation = WindowStartupLocation.Manual, Left = -32000, Top = -32000, Width = W, Height = H, Title = "Hallow test render" };
                        var v = new WebView2(); win.Content = v;
                        try
                        {
                            win.Show();
                            await Engine.Ensure(v); var c = v.CoreWebView2; c.IsMuted = true;   // muted before it loads anything
                            try { c.SetVirtualHostNameToFolderMapping(Omni.NewTabHost, Engine.NewTabDir, CoreWebView2HostResourceAccessKind.Deny); } catch { }
                            await Panels.NavigateAndWait(c, "https://" + Omni.NewTabHost + "/" + page);
                            await Panels.Eval(c, "hallowRefresh()"); await Panels.Eval(c, "window.hallowFamily?hallowFamily():0");
                            await Task.Delay(600);
                            if (!string.IsNullOrEmpty(script)) { await Panels.Eval(c, script); await Task.Delay(500); }
                            await Panels.Eval(c, "document.activeElement&&document.activeElement.blur&&document.activeElement.blur(),1");
                            await Task.Delay(150);
                            var r = await Panels.Eval(c, NtChecker125);
                            if (png != null) { Directory.CreateDirectory(Path.GetDirectoryName(png)); using (var fs = File.Create(png)) await c.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, fs); }
                            return "ok " + js.Deserialize<string>(r);
                        }
                        finally { try { win.Close(); } catch { } try { v.Dispose(); } catch { } try { File.Delete(pf); } catch { } Look.IsLight = keepLook; NewTabData.Write(w.NewTabJson()); }
                    });
            }
            return "error unknown test command";
        }
    }

    public partial class BrowserWindow
    {
        public void TestNewTabMessage(string m) { NewTabMessage(m, Omni.NewTabUrl); }
        public void FillNewTabForTest()
        {
            var now = DateTime.Now;
            closed.Clear();
            foreach (var t in new[] { Tuple.Create("https://patch.example.com/season-4", "Season 4 patch notes - Starfall Arena"), Tuple.Create("https://guides.example.org/neon-drift/tracks", "Every track in Neon Drift Rally, ranked"), Tuple.Create("https://squad.example.net/planner", "Squad planner"), Tuple.Create("https://video.example.com/watch/clip-of-the-week", "Clip of the week: the 1v5") })
                closed.Add(new SessionTab { Url = t.Item1, Title = t.Item2 });
            DownloadHistory.Use(new List<DownloadRecord> {
                new DownloadRecord { Name = "starfall-mod-pack-2.4.zip", File = Path.Combine(Engine.Downloads(), "starfall-mod-pack-2.4.zip"), State = "done", Size = 48 * 1048576L, Scan = "clean", Started = now.AddMinutes(-20).ToString("s") },
                new DownloadRecord { Name = "patch-notes-season-4.pdf", File = Path.Combine(Engine.Downloads(), "patch-notes-season-4.pdf"), State = "done", Size = 860 * 1024L, Scan = "clean", Started = now.AddHours(-3).ToString("s") },
                new DownloadRecord { Name = "controller-profile.json", File = Path.Combine(Engine.Downloads(), "controller-profile.json"), State = "done", Size = 12 * 1024L, Scan = "clean", Started = now.AddDays(-1).ToString("s") } });
            ReadingList.UseForSnap(new List<ReadItem> {
                new ReadItem { Url = "https://news.example.com/season-7", Title = "Season 7: everything new in Iron Vanguard", Added = now.AddHours(-3).ToString("s") },
                new ReadItem { Url = "https://guides.example.com/maps", Title = "The best routes on every map", Added = now.AddDays(-1).ToString("s") } });
            SnapBookmarks(false);
        }
    }
}
