// Hallow Browser 1.25 - the new tab page itself: one local file (newtab\index.html, shown through the made-up https://newtab.hallow
// host - nothing is loaded from the network), its settings inline so it paints at once, data.json / family.json read after the first
// paint, and the customise panel. Both looks are in the page (CSS variables), so switching light / dark in the panel is instant.
// The widgets' place keeps 1.6's id ("hf"); the game news card keeps 1.4's ("gc").
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace HallowBrowser
{
    public static partial class Engine
    {
        // tests and older callers: the default settings with this search engine
        public static string NewTabHtml(string engine, string accent, bool light = false)
        {
            var s = new BrowserSettings { Search = engine }; s.Fix();
            return NewTabHtml(s, accent, light);
        }
        static string Flat(string code) { return Regex.Replace(code, @"\r?\n\s*", ""); }   // one line: no raw line breaks or tabs in the page

        public static string NewTabHtml(BrowserSettings s, string accent, bool light)
        {
            var js = new JavaScriptSerializer();
            var cfg = NtConfig.Page(s, light);
            bool isLight = (string)cfg["look"] == "light";
            string acctD = accent, acctL = Look.TextAccent(accent), fillD = Look.FillOf(accent), fillL = Look.FillOf(acctL);
            var css = Flat(Css)
                .Replace("$ACC", accent).Replace("$ACTD", acctD).Replace("$ACTL", acctL).Replace("$FILD", fillD).Replace("$FILL", fillL)
                .Replace("$ONFD", Look.TextOnFill(fillD)).Replace("$ONFL", Look.TextOnFill(fillL));
            var name = (string)cfg["engName"];
            var widgets = NtWidgetSet.All.Select(w => new[] { w[0], w[1], w[2] }).ToList();
            return "<!DOCTYPE html><html lang=en" + (isLight ? " class=light" : "") + "><head><meta charset=utf-8><meta name=color-scheme content=" + (isLight ? "light" : "dark") + "><title>New tab</title><style>" + css + "</style></head>" +
                "<body class=\"bg-" + s.NtBg + " d-" + s.NtDensity + " a-" + s.NtAlign + "\"><div id=bg></div><div id=vg></div>" +
                "<header id=top><div class=brand id=brand><span class=bn><b>Hallow</b> Browser</span><span class=sh title=\"Hallow Shield blocks ads and trackers on every page\"><i></i>Shield on</span></div>" +
                "<button id=cz type=button title=\"Customise this page\" aria-label=\"Customise this page\" aria-controls=pn aria-expanded=false></button></header>" +
                "<main><div id=dh role=region aria-label=\"Default browser\"></div><section id=hero aria-label=Clock><div id=clk></div><div id=sub></div></section>" +
                "<form id=f role=search><div class=sb><span class=si></span><input id=q name=q autocomplete=off placeholder=\"Search " + System.Net.WebUtility.HtmlEncode(name) + " or type an address\" aria-label=\"Search or type an address\" autofocus><span id=eng></span></div><ul id=sg role=listbox hidden></ul></form>" +
                "<div id=dial></div><div id=hf></div></main><footer><div id=t></div></footer>" +
                "<aside id=pn hidden aria-label=\"Customise this page\"><div class=ph><h3>Customise</h3><button id=pnx type=button title=Close aria-label=Close></button></div><div id=pnb class=sc></div></aside>" +
                "<div id=ed hidden role=dialog aria-modal=true aria-labelledby=edT><form id=edF class=dlg><h3 id=edT>Add shortcut</h3>" +
                "<label>Name<input id=edN maxlength=60 autocomplete=off></label><label>Address<input id=edU maxlength=2000 autocomplete=off placeholder=example.com></label>" +
                "<label>Icon <small>(optional: one or two letters or an emoji - empty shows the site's logo)</small><input id=edI maxlength=8 autocomplete=off></label><div id=edE class=err role=alert></div>" +
                "<div class=dbtn><button type=button id=edR class=btn>Remove</button><span class=grow></span><button type=button id=edC class=btn>Cancel</button><button type=submit class=\"btn pri\">Save</button></div></form></div>" +
                "<script>var C=" + js.Serialize(cfg) + ",GR=" + js.Serialize(NtLook.Gradients) + ",WL=" + js.Serialize(widgets) + ";" + Flat(Script) + "</script></body></html>";
        }

        // $ACC accent; $ACTD / $ACTL the accent as text (dark / light); $FILD / $FILL the accent as a fill; $ONFD / $ONFL text on it
        const string Css = @"
:root{--acc:$ACC;--acct:$ACTD;--accf:$FILD;--onf:$ONFD;--bg:#0F1114;--fg:#ECEEF1;--mut:#8F959F;--dim:#8F959F;--line:#292E35;--card:#16191D;--cardh:#1F2329;--off:#555B66;--hov:rgba(255,255,255,.06);
--field:#1A1D22;--panel:#16191D;--glass:rgba(22,25,29,.66);--glass2:rgba(22,25,29,.78);--sh:0 10px 30px rgba(0,0,0,.35);--scrim:rgba(8,9,11,.55)}
html.light{--acct:$ACTL;--accf:$FILL;--onf:$ONFL;--bg:#F5F6F8;--fg:#16181C;--mut:#5F6570;--dim:#5F6570;--line:#D9DDE3;--card:#FFFFFF;--cardh:#EBEDF1;--off:#7D838E;--hov:rgba(22,24,28,.05);
--field:#FFFFFF;--panel:#FFFFFF;--glass:rgba(255,255,255,.72);--glass2:rgba(255,255,255,.8);--sh:0 1px 2px rgba(22,24,28,.06),0 8px 24px rgba(22,24,28,.08);--scrim:rgba(22,24,28,.35)}
html{min-height:100%;background:var(--bg);scrollbar-color:var(--line) transparent;scrollbar-width:thin}
html,body{margin:0;color:var(--fg);font:14px 'Segoe UI Variable Text','Segoe UI',system-ui,sans-serif}
body{min-height:100vh;display:flex;flex-direction:column;background:transparent}
#bg{position:fixed;inset:-48px;z-index:-2;background:var(--bg) center/cover no-repeat;transition:filter .2s}
#vg{position:fixed;inset:0;z-index:-1;pointer-events:none}
button,input,select{font-family:inherit}
#top{display:flex;align-items:center;justify-content:space-between;gap:12px;padding:14px 16px 0 20px;min-height:38px}
.brand{display:flex;align-items:center;gap:10px;font-size:13px;min-width:0}.brand .bn{color:var(--mut);white-space:nowrap}.brand .bn b{color:var(--fg);font-weight:600}
.brand .sh{display:inline-flex;align-items:center;gap:6px;font-size:11.5px;color:var(--mut);padding:3px 10px 3px 8px;border-radius:999px;background:var(--glass);white-space:nowrap}
.brand .sh i{width:7px;height:7px;border-radius:50%;background:#22C55E}
body.nobrand .brand{visibility:hidden}
[hidden]{display:none!important}
#cz{margin-left:auto;height:36px;padding:0 12px 0 10px;gap:8px;border-radius:12px;border:0;background:transparent;color:var(--fg);cursor:pointer;display:flex;align-items:center;opacity:.85;font:500 13px 'Segoe UI',sans-serif}
#cz:hover,#cz:focus-visible,#cz[aria-expanded=true]{background:var(--glass);opacity:1;outline:none}
main{flex:1;display:flex;flex-direction:column;align-items:center;padding:clamp(16px,10vh,120px) 20px 28px;box-sizing:border-box;width:100%}
#hero{display:flex;flex-direction:column;align-items:center;margin-bottom:28px;text-align:center}
#clk{font:200 88px/1 'Segoe UI Variable Display','Segoe UI',system-ui,sans-serif;letter-spacing:-.02em;font-variant-numeric:tabular-nums;display:flex;align-items:baseline;gap:10px}
#clk:empty{display:none}#clk small{font:500 20px 'Segoe UI',system-ui,sans-serif;color:var(--mut);letter-spacing:.02em}
#sub{margin-top:12px;font-size:15px;color:var(--mut)}#sub:empty{display:none}#sub b{color:var(--fg);font-weight:600}
body.onpic:not(.light-veil) #hero,body.onpic:not(.light-veil) .tl span,body.onpic:not(.light-veil) .brand .bn{text-shadow:0 1px 12px rgba(0,0,0,.55)}
form#f{position:relative;width:min(640px,100%)}
.sb{display:flex;align-items:center;gap:12px;height:54px;padding:0 18px;border-radius:16px;background:var(--field);box-shadow:var(--sh);border:1px solid transparent;box-sizing:border-box}
.sb:focus-within{border-color:var(--acct);box-shadow:0 0 0 4px $ACC33,var(--sh)}
.si{color:var(--mut);display:grid}#q{flex:1;min-width:0;border:0;background:transparent;color:var(--fg);font-size:16px;outline:none;padding:0}#q::placeholder{color:var(--mut)}
#eng{font-size:12px;color:var(--dim);white-space:nowrap}
#sg{position:absolute;left:0;right:0;top:58px;margin:0;padding:6px;list-style:none;background:var(--panel);border-radius:14px;box-shadow:var(--sh);z-index:5}
#sg li{padding:8px 12px;border-radius:10px;cursor:pointer;font-size:14px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}#sg li:hover,#sg li.on{background:var(--cardh)}
#dial{display:grid;grid-template-columns:repeat(auto-fill,100px);justify-content:center;gap:6px;width:min(848px,100%);margin-top:28px}#dial:empty{display:none}
.tl,.tla{position:relative;display:flex;flex-direction:column;align-items:center;gap:8px;padding:12px 4px 10px;border-radius:14px;color:var(--fg);text-decoration:none;font-size:12px;border:1px solid transparent;background:transparent;cursor:pointer;font-family:inherit}
.tl:hover,.tl:focus-within,.tla:hover,.tla:focus-visible{background:var(--hov);outline:none}.tl:focus-visible{border-color:var(--acct)}.tl.drag{opacity:.35}
.tl i,.tla i{width:48px;height:48px;border-radius:14px;display:grid;place-items:center;font:600 19px 'Segoe UI',sans-serif;font-style:normal;color:#fff;box-shadow:0 1px 3px rgba(0,0,0,.18)}
.tl i.lg{background:var(--card)!important}.tl i img{width:28px;height:28px}.tl i.own{background:var(--card)!important;color:var(--fg);font-size:22px}
.tla i{background:var(--glass);color:var(--mut);box-shadow:none}.tla span{color:var(--mut)}
.tl span,.tla span{max-width:88px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
.tl button{position:absolute;top:3px;width:22px;height:22px;border:0;border-radius:7px;background:var(--card);color:var(--mut);font-size:13px;padding:0;cursor:pointer;opacity:0;display:grid;place-items:center}
.tl:hover button,.tl:focus-within button{opacity:1}.tl button:hover{color:var(--fg);background:var(--cardh)}.tl .x{right:3px}.tl .pn{left:3px}.tl .ed{left:27px}.tl.pinned .pn{color:var(--acct)}
#hf{display:grid;grid-template-columns:repeat(auto-fill,minmax(300px,1fr));gap:16px;width:min(1000px,100%);margin-top:36px;align-items:start}#hf:empty{display:none}
.w{background:var(--card);border-radius:18px;padding:14px 16px 12px;min-width:0;box-sizing:border-box}.w.wide{grid-column:1/-1}.w.span2{grid-column:span 2}
body.bg-hallow .w,body.bg-hallow .sb{background:var(--glass2)}body.onpic .w,body.onpic .sb{background:var(--glass);-webkit-backdrop-filter:blur(18px) saturate(1.2);backdrop-filter:blur(18px) saturate(1.2)}
html.light body:not(.bg-plain) .sb{background:var(--field)}
.w h2{font:600 11px 'Segoe UI',system-ui,sans-serif;letter-spacing:.07em;text-transform:uppercase;color:var(--mut);margin:0 0 10px;display:flex;align-items:center;gap:8px;min-height:20px}
.w h2 .act{margin-left:auto;border:0;background:transparent;color:var(--mut);font:600 11.5px 'Segoe UI',sans-serif;letter-spacing:0;text-transform:none;cursor:pointer;padding:3px 8px;border-radius:7px}.w h2 .act:hover{background:var(--hov);color:var(--fg)}
.w .note{color:var(--mut);font-size:12.5px;padding:4px 0 6px}
.hr{display:flex;gap:10px;overflow-x:auto;overflow-y:hidden;padding:2px 2px 8px;scroll-snap-type:x proximity;scrollbar-width:thin;scrollbar-color:var(--line) transparent}.hr>.hc{scroll-snap-align:start}
.hc{flex:0 0 auto;width:184px;border-radius:14px;color:var(--fg);font-size:12.5px;cursor:pointer;position:relative;outline:none}
.hc .pic{height:103px;border-radius:14px;background:var(--cardh) center/cover no-repeat;display:flex;align-items:center;justify-content:center;font:600 24px 'Segoe UI',sans-serif;color:var(--mut);position:relative;transition:transform .15s}
.hc:hover .pic,.hc:focus-visible .pic{transform:translateY(-2px);box-shadow:0 6px 18px rgba(0,0,0,.3)}.hc:focus-visible .pic{outline:2px solid var(--acct);outline-offset:2px}
.hc .t{padding:7px 2px 1px;line-height:16px;max-height:32px;overflow:hidden;display:-webkit-box;-webkit-box-orient:vertical;-webkit-line-clamp:2;overflow-wrap:anywhere;font-weight:600}
.hc .m{padding:0 2px 2px;color:var(--mut);font-size:11px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}.hc .m.on{color:#22C55E}
.hc .pl{position:absolute;right:8px;bottom:8px;width:32px;height:32px;border-radius:16px;border:0;background:var(--accf);color:var(--onf);cursor:pointer;display:grid;place-items:center;opacity:0;transition:opacity .15s;box-shadow:0 2px 8px rgba(0,0,0,.35)}
.hc:hover .pl,.hc:focus-within .pl,.hc .pl:focus-visible{opacity:1}
.st{display:flex;align-items:center;gap:10px;padding:6px 0;font-size:13px;min-height:22px}.st b{font-weight:600;flex:none;min-width:70px}
.st span{color:var(--mut);margin-left:auto;text-align:right;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;min-width:0}
.dot{width:8px;height:8px;border-radius:50%;flex:none;background:var(--dim)}.dot.ok{background:#22C55E}.dot.warn{background:#F59E0B}.dot.off{background:var(--dim);opacity:.6}
.li{display:flex;align-items:center;gap:10px;padding:6px 8px;margin:0 -8px;border-radius:10px;color:var(--fg);text-decoration:none;font-size:13px;min-width:0}
a.li:hover,a.li:focus-visible{background:var(--hov);outline:none}.li .lt{flex:1;min-width:0;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}.li small{color:var(--mut);font-size:11.5px;white-space:nowrap;flex:none;max-width:45%;overflow:hidden;text-overflow:ellipsis}
.lq{width:22px;height:22px;border-radius:6px;display:grid;place-items:center;font:600 11px 'Segoe UI',sans-serif;color:#fff;flex:none}
.fi{color:var(--mut);display:grid;flex:none}.bar{height:3px;border-radius:2px;background:var(--line);margin:2px 0 4px 32px;overflow:hidden}.bar i{display:block;height:100%;background:var(--accf)}
.bks{display:flex;flex-wrap:wrap;gap:8px}.bk{display:inline-flex;align-items:center;gap:8px;padding:5px 10px 5px 6px;border-radius:10px;background:var(--hov);color:var(--fg);text-decoration:none;font-size:12.5px;max-width:200px}
.bk:hover,.bk:focus-visible{background:var(--cardh);outline:none}.bk span{overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
.td{display:flex;align-items:center;gap:10px;padding:5px 0;font-size:13px;cursor:pointer}.td span{flex:1;min-width:0;overflow-wrap:anywhere}.td.done span{color:var(--mut);text-decoration:line-through}
.td input{width:16px;height:16px;margin:0;accent-color:var(--accf);flex:none}.td .x{border:0;background:transparent;color:var(--mut);cursor:pointer;opacity:0;font-size:15px;border-radius:6px;width:22px;height:22px}.td:hover .x,.td .x:focus-visible{opacity:1}
.w input.add{width:100%;box-sizing:border-box;margin-top:6px;padding:8px 10px;border-radius:12px;border:1px solid transparent;background:var(--hov);color:var(--fg);font-size:13px;outline:none}.w input.add:focus{border-color:var(--acct)}
.wx{display:flex;align-items:center;gap:14px}.wx .wi{color:var(--fg);display:grid}.wx .tmp{font:300 40px/1 'Segoe UI Variable Display','Segoe UI',sans-serif}.wx .wd{font-size:13px}.wx .wd div+div{color:var(--mut);font-size:12px;margin-top:3px}
.cols{display:grid;grid-template-columns:repeat(auto-fit,minmax(260px,1fr));gap:4px 24px}.cols h3{font:600 12px 'Segoe UI',sans-serif;color:var(--mut);margin:2px 0 4px}
footer{display:flex;justify-content:center;padding:6px 0 14px;color:var(--dim);font-size:11.5px}footer:empty,#t:empty{display:none}
#dh{margin:0 0 20px;display:flex;flex-wrap:wrap;justify-content:center;align-items:center;gap:10px;padding:7px 8px 7px 16px;border-radius:14px;background:var(--card);color:var(--fg);font-size:13px;max-width:92vw;box-shadow:var(--sh)}#dh:empty{display:none}
#dh button{border:0;border-radius:10px;white-space:nowrap;font:600 12.5px 'Segoe UI',system-ui,sans-serif;cursor:pointer;padding:6px 12px}#dh .go{background:var(--accf);color:var(--onf)}#dh .go:hover,#dh .go:focus{filter:brightness(1.1);outline:2px solid var(--acct);outline-offset:2px}
#dh .x{background:transparent;color:var(--mut);font-size:16px;padding:2px 8px;line-height:20px}#dh .x:hover,#dh .x:focus{background:var(--cardh);color:var(--fg);outline:none}
#pn{position:fixed;top:0;right:0;bottom:0;width:min(380px,100vw);background:var(--panel);box-shadow:-16px 0 48px rgba(0,0,0,.35);transform:translateX(104%);transition:transform .18s ease;z-index:10;display:flex;flex-direction:column;box-sizing:border-box}
#pn.open{transform:none}#pn[hidden]{display:none}
.ph{display:flex;align-items:center;padding:16px 14px 6px 22px}.ph h3{margin:0;font:600 18px 'Segoe UI',sans-serif;flex:1}
#pnx,.ib{width:32px;height:32px;border:0;border-radius:10px;background:transparent;color:var(--mut);cursor:pointer;display:grid;place-items:center}#pnx:hover,.ib:hover{background:var(--cardh);color:var(--fg)}
.sc{overflow-y:auto;padding:0 22px 28px;flex:1;scrollbar-width:thin;scrollbar-color:var(--line) transparent}
.plab{font:600 11px 'Segoe UI',sans-serif;letter-spacing:.07em;text-transform:uppercase;color:var(--mut);margin:22px 0 8px}
.prow{display:flex;align-items:center;justify-content:space-between;gap:12px;min-height:38px;font-size:13px}.prow>.pl{min-width:0;flex:1}.pd{color:var(--mut);font-size:11.5px;margin-top:2px;line-height:1.4}
.pnote{color:var(--mut);font-size:11.5px;line-height:1.45;margin:4px 0 6px}
.seg{display:flex;background:var(--cardh);border-radius:12px;padding:3px;gap:2px;margin:4px 0}.seg button{flex:1;border:0;background:transparent;color:var(--mut);padding:6px 6px;border-radius:9px;font:500 12px 'Segoe UI',sans-serif;cursor:pointer;white-space:nowrap}
.seg button.on{background:var(--panel);color:var(--fg);box-shadow:0 1px 3px rgba(0,0,0,.18)}.seg button:focus-visible{outline:2px solid var(--acct)}.prow .seg{flex:none}
.sw{position:relative;flex:none;width:36px;height:20px;border-radius:10px;border:0;background:var(--off);cursor:pointer;padding:0}.sw:before{content:'';position:absolute;top:3px;left:3px;width:14px;height:14px;border-radius:50%;background:#fff;transition:left .12s}
.sw.on{background:var(--accf)}.sw.on:before{left:19px}.sw:disabled{opacity:.45;cursor:default}.sw:focus-visible{outline:2px solid var(--acct);outline-offset:2px}.vh{position:absolute;width:1px;height:1px;overflow:hidden;clip:rect(0 0 0 0)}
.sc select,.sc input[type=text],.dlg input{background:var(--cardh);color:var(--fg);border:1px solid transparent;border-radius:12px;padding:7px 10px;font-size:13px;outline:none;max-width:100%;box-sizing:border-box}.sc select:focus,.sc input[type=text]:focus,.dlg input:focus{border-color:var(--acct)}
.sc select{max-width:210px}.sc input[type=range]{accent-color:var(--accf);width:150px}
.swatches{display:flex;gap:10px;margin:8px 0 4px}.swc{width:34px;height:34px;border-radius:50%;border:2px solid transparent;cursor:pointer;padding:0;box-shadow:inset 0 0 0 1px rgba(255,255,255,.12)}.swc.on{border-color:var(--acct)}.swc:focus-visible{outline:2px solid var(--acct);outline-offset:2px}
.btn{border:0;border-radius:12px;background:var(--cardh);color:var(--fg);font:600 12.5px 'Segoe UI',sans-serif;padding:7px 12px;cursor:pointer;white-space:nowrap}.btn:hover{filter:brightness(1.08)}.btn:focus-visible{outline:2px solid var(--acct);outline-offset:2px}
.btn.pri{background:var(--accf);color:var(--onf)}.btns{display:flex;flex-wrap:wrap;gap:8px;margin:8px 0}
.wl{display:flex;flex-direction:column;gap:2px;margin-top:4px}.wr{border-radius:12px;padding:6px 6px 6px 2px}.wr:hover{background:var(--hov)}.wr.drag{opacity:.4}
.wr .wt{display:flex;align-items:center;gap:8px}.wr .pl{flex:1;min-width:0;font-size:13px}.grip{color:var(--dim);cursor:grab;display:grid;padding:2px}
.mv{border:0;background:transparent;color:var(--dim);cursor:pointer;width:22px;height:22px;border-radius:6px;opacity:0;font-size:12px;padding:0}.wr:hover .mv,.mv:focus-visible{opacity:1}.mv:hover{background:var(--cardh);color:var(--fg)}.mv:disabled{visibility:hidden}
.wsub{padding:6px 0 4px 30px;display:flex;flex-direction:column;gap:6px}.wsub .prow{min-height:30px}
.reset{margin-top:26px;padding-top:4px}.err{color:#EF4444;font-size:12px;min-height:0;margin:4px 0}.err:empty{display:none}
#ed{position:fixed;inset:0;background:var(--scrim);display:grid;place-items:center;z-index:20}#ed[hidden]{display:none}
.dlg{width:min(380px,92vw);background:var(--panel);border-radius:18px;padding:20px 20px 16px;box-shadow:var(--sh);display:flex;flex-direction:column;gap:12px;box-sizing:border-box}.dlg h3{margin:0;font:600 17px 'Segoe UI',sans-serif}
.dlg label{display:flex;flex-direction:column;gap:5px;font-size:12px;color:var(--mut)}.dlg label small{font-size:11px}.dlg input{width:100%}.dbtn{display:flex;gap:8px;align-items:center;margin-top:4px}.grow{flex:1}
.a-left main{align-items:flex-start;padding-left:clamp(20px,7vw,120px)}.a-left #hero{align-items:flex-start;text-align:left}.a-left #dial{justify-content:start;margin-left:-4px}
.d-compact main{padding-top:clamp(10px,5vh,60px)}.d-compact #hero{margin-bottom:18px}.d-compact #clk{font-size:60px}.d-compact #sub{margin-top:8px;font-size:13.5px}.d-compact .sb{height:44px;border-radius:12px}
.d-compact #dial{grid-template-columns:repeat(auto-fill,86px);gap:2px;margin-top:18px}.d-compact .tl,.d-compact .tla{padding:8px 2px 6px;gap:6px}.d-compact .tl i,.d-compact .tla i{width:40px;height:40px;border-radius:12px;font-size:16px}.d-compact .tl span{max-width:78px}
.d-compact #hf{gap:10px;margin-top:22px}.d-compact .w{padding:10px 12px 8px;border-radius:16px}.d-compact .hc{width:150px}.d-compact .hc .pic{height:84px}.d-compact .st{padding:4px 0}
@media (max-height:760px){main{padding-top:clamp(12px,6vh,64px)}#clk{font-size:68px}#hero{margin-bottom:20px}#dial{margin-top:20px}#hf{margin-top:26px}}
@media (max-width:700px){#clk{font-size:64px}.brand .sh,#cz .czt{display:none}.w.span2{grid-column:1/-1}}
@media (min-width:2400px){html{zoom:1.35}}@media (min-width:3400px){html{zoom:1.75}}
@media (prefers-reduced-motion:reduce){*{transition:none!important}}
";

        // the page's script (no // comments: it becomes one line). C = settings, D = data.json, F = family.json, W = weather
        const string Script = @"
var D={},F=null,W=null,TD=null,TDn=null,todoAt=0,lastCfg=JSON.stringify(C),dragEl=null,dragU=null,pend={},pT=null,tick=null,sgT=null,sgSel=-1,sgList=[],redrawLater=false;
function $(i){return document.getElementById(i);}
function el(t,k,x){var e=document.createElement(t);if(k)e.className=k;if(x!=null)e.textContent=x;return e;}
function post(m){try{chrome.webview.postMessage(m);}catch(e){}}
var IC={sliders:'<path d=\'M4 21v-7M4 10V3M12 21v-9M12 8V3M20 21v-5M20 12V3M1 14h6M9 8h6M17 16h6\'/>',search:'<circle cx=\'11\' cy=\'11\' r=\'7\'/><path d=\'m20 20-3.5-3.5\'/>',
play:'<path d=\'M8 5.5v13l10.5-6.5z\' fill=\'currentColor\' stroke=\'none\'/>',pen:'<path d=\'M12 20h9\'/><path d=\'M16.5 3.5a2.1 2.1 0 0 1 3 3L7 19l-4 1 1-4z\'/>',
grip:'<circle cx=\'9\' cy=\'6\' r=\'1.3\' fill=\'currentColor\'/><circle cx=\'15\' cy=\'6\' r=\'1.3\' fill=\'currentColor\'/><circle cx=\'9\' cy=\'12\' r=\'1.3\' fill=\'currentColor\'/><circle cx=\'15\' cy=\'12\' r=\'1.3\' fill=\'currentColor\'/><circle cx=\'9\' cy=\'18\' r=\'1.3\' fill=\'currentColor\'/><circle cx=\'15\' cy=\'18\' r=\'1.3\' fill=\'currentColor\'/>',
plus:'<path d=\'M12 5v14M5 12h14\'/>',x:'<path d=\'M18 6 6 18M6 6l12 12\'/>',file:'<path d=\'M14 3H6a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V9z\'/><path d=\'M14 3v6h6\'/>',
sun:'<circle cx=\'12\' cy=\'12\' r=\'4\'/><path d=\'M12 2v2M12 20v2M4.9 4.9l1.4 1.4M17.7 17.7l1.4 1.4M2 12h2M20 12h2M4.9 19.1l1.4-1.4M17.7 6.3l1.4-1.4\'/>',
moon:'<path d=\'M20 13.5A8 8 0 1 1 10.5 4a6.5 6.5 0 0 0 9.5 9.5z\'/>',cloud:'<path d=\'M17.5 19H8a5 5 0 1 1 1.1-9.9A6 6 0 0 1 20.5 12a3.5 3.5 0 0 1-3 7z\'/>',
partly:'<path d=\'M10 2.5v1.5M4.3 4.8l1 1M2.5 10.5H4M15.7 4.8l-1 1\'/><path d=\'M6.6 12.5a4 4 0 0 1 7.2-4.3\'/><path d=\'M17.5 21H9a4 4 0 1 1 .9-7.9A5 5 0 0 1 19.5 15a3 3 0 0 1-2 6z\'/>',
rain:'<path d=\'M16.5 14H8a4 4 0 1 1 .9-7.9A5 5 0 0 1 18.5 8a3 3 0 0 1-2 6z\'/><path d=\'M8 18l-1 3M12 18l-1 3M16 18l-1 3\'/>',
snow:'<path d=\'M16.5 14H8a4 4 0 1 1 .9-7.9A5 5 0 0 1 18.5 8a3 3 0 0 1-2 6z\'/><path d=\'M8 18h.01M12 18h.01M16 18h.01M10 21h.01M14 21h.01\'/>',
storm:'<path d=\'M16.5 14H8a4 4 0 1 1 .9-7.9A5 5 0 0 1 18.5 8a3 3 0 0 1-2 6z\'/><path d=\'m13 15-3 4h4l-3 4\'/>',fog:'<path d=\'M4 9h16M6 13h12M4 17h16M8 21h8\'/>'};
function svg(n,sz){var s=el('span','ico');s.innerHTML='<svg viewBox=\'0 0 24 24\' width=\''+(sz||18)+'\' height=\''+(sz||18)+'\' fill=\'none\' stroke=\'currentColor\' stroke-width=\'1.8\' stroke-linecap=\'round\' stroke-linejoin=\'round\' aria-hidden=\'true\'>'+IC[n]+'</svg>';s.style.display='grid';return s;}
function two(n){return (n<10?'0':'')+n;}
function fmtTime(d,c){c=c||C;var h=d.getHours();if(!c.h24){h=h%12;if(h===0)h=12;}return (c.pad?two(h):''+h)+':'+two(d.getMinutes())+(c.secs?':'+two(d.getSeconds()):'');}
function suffix(d,c){c=c||C;return c.h24?'':(d.getHours()<12?c.am:c.pm);}
function greeting(h){return h>=5&&h<12?'Good morning':h>=12&&h<18?'Good afternoon':'Good evening';}
function dateText(d){try{return d.toLocaleDateString(C.loc,{weekday:'long',day:'numeric',month:'long'});}catch(e){return d.toDateString();}}
function resolve(){C.h24=C.fmt==='24'?true:C.fmt==='12'?false:C.wh24;C.pad=C.fmt==='24'?true:C.fmt==='12'?false:C.wpad;C.look=C.theme==='follow'?(C.bl?'light':'dark'):C.theme;
var e=C.eng||C.bar;var E=C.engs.filter(function(x){return x[0]===e;})[0];
if(e==='custom'&&C.custom){C.su=C.custom;C.canSuggest=false;var h='your search';try{h=new URL(C.custom.split('%s').join('x')).hostname.replace(/^www\./,'');}catch(x){}C.engName=h;}else{if(!E)E=C.engs.filter(function(x){return x[0]===C.bar;})[0]||C.engs[0];C.su=E[2];C.engName=E[1];C.canSuggest=E[3];}
C.suggest=C.suggestOn&&C.canSuggest;}
function clock(){var d=new Date(),ce=$('clk'),sub=$('sub');ce.textContent='';sub.textContent='';
if(C.clock){ce.appendChild(document.createTextNode(fmtTime(d)));var sx=suffix(d);if(sx)ce.appendChild(el('small',null,sx));}
if(C.greet)sub.appendChild(el('b',null,greeting(d.getHours())));
if(C.date){if(C.greet)sub.appendChild(document.createTextNode(' · '));sub.appendChild(document.createTextNode(dateText(d)));}
$('hero').style.display=C.clock||C.greet||C.date?'':'none';$('t').textContent=C.clock?'':fmtTime(d)+(suffix(d)?' '+suffix(d):'');
clearTimeout(tick);tick=setTimeout(clock,C.secs?1005-d.getMilliseconds():(60-d.getSeconds())*1000-d.getMilliseconds()+30);}
function applyLook(){var light=C.look==='light',b=document.body,bg=$('bg'),vg=$('vg');document.documentElement.className=light?'light':'';
document.querySelector('meta[name=color-scheme]').content=light?'light':'dark';
var pic=C.bg==='image'?C.pic:C.bg==='game'?((F&&F.bg)||C.pic):null;
b.className='bg-'+C.bg+' d-'+C.dens+' a-'+C.align+(C.brand?'':' nobrand');bg.style.backgroundImage='';bg.style.filter='';bg.style.transform='';vg.style.background='';
if((C.bg==='game'||C.bg==='image')&&pic){bg.style.backgroundImage='url(\''+pic+'\')';if(C.blur){bg.style.filter='blur(22px) saturate(1.15)';bg.style.transform='scale(1.08)';}b.classList.add('onpic');var a=C.dim/100;
if(light){b.classList.add('light-veil');vg.style.background='linear-gradient(180deg,rgba(245,246,248,'+(0.35+a*0.6).toFixed(2)+'),rgba(245,246,248,'+(0.45+a*0.55).toFixed(2)+'))';}
else vg.style.background='radial-gradient(ellipse at 50% 30%,rgba(10,11,13,'+(a*0.55).toFixed(2)+') 0%,rgba(10,11,13,'+Math.min(0.95,a+0.3).toFixed(2)+') 100%)';}
else if(C.bg!=='plain'){var g=GR.filter(function(x){return x[0]===C.grad;})[0]||GR[0];
bg.style.backgroundImage=light?'radial-gradient(1100px 700px at 88% -10%,'+g[5]+',transparent 65%),radial-gradient(1000px 680px at -10% 110%,'+g[6]+',transparent 62%),linear-gradient('+g[7]+','+g[7]+')':'radial-gradient(1100px 700px at 88% -10%,'+g[2]+'66,transparent 62%),radial-gradient(1000px 680px at -10% 110%,'+g[3]+'5C,transparent 60%),linear-gradient(165deg,'+g[4]+',#0C0D0F)';}}
function applySearch(){$('q').placeholder='Search '+C.engName+' or type an address';$('eng').textContent=C.engName;if(!C.suggest)hideSg();}
function asAddr(v){if(/\s/.test(v))return null;if(/^https?:\/\//i.test(v))return v;if(/^(localhost|\d{1,3}(\.\d{1,3}){3})(:\d+)?([\/?#].*)?$/i.test(v)||/^([a-z0-9-]+\.)+[a-z]{2,}(:\d+)?([\/?#].*)?$/i.test(v))return 'https://'+v;return null;}
function searchUrl(v){return C.su.split('%s').join(encodeURIComponent(v));}
function hideSg(){var u=$('sg');u.hidden=true;u.textContent='';sgList=[];sgSel=-1;}
function drawSg(){var u=$('sg');u.textContent='';sgSel=-1;if(!sgList.length){u.hidden=true;return;}sgList.forEach(function(s){var li=el('li',null,s);li.setAttribute('role','option');li.onmousedown=function(e){e.preventDefault();location.href=searchUrl(s);};u.appendChild(li);});u.hidden=false;}
window.hallowSuggest=function(r){var v=$('q').value.trim();if(!r||r.q!==v||!C.suggest)return;sgList=r.s||[];drawSg();};
function maxTiles(){return 8*(C.rows||1);}
function tileIcon(s){var i=el('i',null,s.l);i.style.background=s.c;
if(s.ic){i.className='own';i.textContent=s.ic;}
else if(s.i&&s.i.indexOf('ico/')===0){i.textContent='';i.className='lg';var im=el('img');im.setAttribute('src',s.i);im.alt='';im.onerror=function(){i.className='';i.textContent=s.l;};i.appendChild(im);}
return i;}
function tbtn(k,txt,title,f){var b=el('button',k,txt);b.type='button';b.title=title;b.setAttribute('aria-label',title);b.onclick=function(e){e.preventDefault();e.stopPropagation();f();};return b;}
function drawTiles(){var g=$('dial');g.textContent='';if(!C.tiles)return;var T=D.tiles||[];
T.forEach(function(s){var a=el('a','tl'+(s.pin?' pinned':''));a.href=s.u;a.title=s.t+'\n'+s.u;a.draggable=true;a.dataset.u=s.u;a.appendChild(tileIcon(s));a.appendChild(el('span',null,s.t));
a.appendChild(tbtn('pn','★',s.pin?'Unpin':'Pin',function(){post((s.pin?'hallow:nt-unpin\t':'hallow:nt-pin\t')+s.u+'\t'+s.t);}));
var ed=tbtn('ed','','Edit shortcut',function(){openEdit(s);});ed.appendChild(svg('pen',13));a.appendChild(ed);
a.appendChild(tbtn('x','×',s.pin?'Remove shortcut':'Remove from this page',function(){post((s.pin?'hallow:nt-unpin\t':'hallow:nt-hide\t')+s.u);}));
a.ondragstart=function(e){dragEl=a;dragU=s.u;e.dataTransfer.effectAllowed='move';e.dataTransfer.setData('text/plain',s.u);setTimeout(function(){a.classList.add('drag');},0);};
a.ondragend=function(){a.classList.remove('drag');dragEl=null;};
a.ondragover=function(e){if(!dragEl||dragEl===a)return;e.preventDefault();var r=a.getBoundingClientRect();if(e.clientX>r.left+r.width/2)a.after(dragEl);else a.before(dragEl);};
g.appendChild(a);});
if(T.length<maxTiles()){var ad=el('button','tla');ad.type='button';ad.title='Add a shortcut';var ai=el('i');ai.appendChild(svg('plus',20));ad.appendChild(ai);ad.appendChild(el('span',null,'Add'));ad.onclick=function(){openEdit(null);};g.appendChild(ad);}
g.ondragover=function(e){if(dragEl)e.preventDefault();};
g.ondrop=function(e){if(!dragEl)return;e.preventDefault();var order=[].slice.call(g.querySelectorAll('.tl')).map(function(t){return [t.dataset.u,t.querySelector('span').textContent];});var u=dragU;dragEl.classList.remove('drag');dragEl=null;post('hallow:nt-order\t'+JSON.stringify(order)+'\t'+u);};}
function clean(v){return (v||'').replace(/[\t\r\n]/g,' ').trim();}
function openEdit(s){var d=$('ed');$('edT').textContent=s?'Edit shortcut':'Add shortcut';$('edN').value=s?s.t:'';$('edU').value=s?s.u:'';$('edI').value=s&&s.ic?s.ic:'';$('edR').hidden=!s;$('edE').textContent='';d.dataset.old=s?s.u:'';d.dataset.pin=s&&s.pin?'1':'';d.hidden=false;setTimeout(function(){(s?$('edN'):$('edU')).focus();},0);}
function closeEdit(){$('ed').hidden=true;}
$('edC').onclick=closeEdit;$('ed').onclick=function(e){if(e.target===$('ed'))closeEdit();};
$('edR').onclick=function(){var d=$('ed');post((d.dataset.pin?'hallow:nt-unpin\t':'hallow:nt-hide\t')+d.dataset.old);closeEdit();};
$('edF').onsubmit=function(e){e.preventDefault();var u=clean($('edU').value),n=clean($('edN').value),ic=clean($('edI').value);
if(!u||/\s/.test(u)||!(asAddr(u)||/^https?:\/\//i.test(u))){$('edE').textContent='Type a web address, like example.com';return;}
var old=$('ed').dataset.old;post(old?'hallow:nt-edit\t'+old+'\t'+u+'\t'+n+'\t'+ic:'hallow:nt-add\t'+u+'\t'+n+'\t'+ic);closeEdit();};
function wOn(id){return (C.widgets||[]).some(function(w){return w.id===id&&w.on;});}
function wName(id){var w=WL.filter(function(x){return x[0]===id;})[0];return w?w[1]:id;}
function card(id,wide,act){var s=el('section','w'+(wide?' '+(wide===true?'wide':wide):''));s.dataset.w=id;s.id=id==='news'?'gc':'w-'+id;var h=el('h2');h.appendChild(el('span',null,wName(id)));if(act)h.appendChild(act);s.appendChild(h);return s;}
function act(t,f){var b=el('button','act',t);b.type='button';b.onclick=f;return b;}
function lq(l,c){var q=el('span','lq',l);q.style.background=c;return q;}
function rowLink(u,t,small,lead){var a=el('a','li');a.href=u;a.title=t+'\n'+u;if(lead)a.appendChild(lead);a.appendChild(el('span','lt',t));if(small)a.appendChild(el('small',null,small));return a;}
function toggle(v,f,label){var b=el('button','sw'+(v?' on':''));b.type='button';b.setAttribute('role','switch');b.setAttribute('aria-checked',v?'true':'false');if(label){b.appendChild(el('span','vh',label));b.title=label;}b.onclick=function(){f(!v);};return b;}
var WD={
games:function(){var G=F&&F.on&&F.games;if(!G||!G.length)return null;var s=card('games',true);var r=el('div','hr');G.forEach(function(g){var c=el('div','hc');c.tabIndex=0;c.title=g.n+(g.on?' (playing)':'');
var p=el('div','pic',g.p?'':(g.n||'?').charAt(0));if(g.p)p.style.backgroundImage='url(\''+g.p+'\')';var b=el('button','pl');b.type='button';b.title='Play '+g.n;b.setAttribute('aria-label','Play '+g.n);b.appendChild(svg('play',16));
b.onclick=function(e){e.stopPropagation();post('hallow:nt-play\t'+g.id);};p.appendChild(b);c.appendChild(p);c.appendChild(el('div','t',g.n));c.appendChild(el('div','m'+(g.on?' on':''),g.on?'Playing now':'Steam'));
c.onkeydown=function(e){if(e.key==='Enter')b.click();};r.appendChild(c);});s.appendChild(r);return s;},
clips:function(){var L=F&&F.on&&F.clips;if(!L||!L.length)return null;var s=card('clips','span2');var r=el('div','hr');L.forEach(function(c0){var c=el('div','hc');c.tabIndex=0;c.title='Open this clip';
var p=el('div','pic',c0.p?'':'▶');if(c0.p)p.style.backgroundImage='url(\''+c0.p+'\')';c.appendChild(p);c.appendChild(el('div','t',c0.n));c.appendChild(el('div','m',[c0.w,c0.s].filter(Boolean).join(' - ')));
c.onclick=function(){post('hallow:nt-clip\t'+c0.id);};c.onkeydown=function(e){if(e.key==='Enter')c.onclick();};r.appendChild(c);});s.appendChild(r);return s;},
status:function(){var rows=[];(D.family||[]).forEach(function(c){var k=c.k==='SHIELD'?'Shield':c.k==='GUARD'?'Guard':c.k==='NOW PLAYING'?'Playing':null;if(k)rows.push({k:k,v:c.v,tone:'ok'});});
((F&&F.on&&F.status)||[]).forEach(function(r){rows.push(r);});var ov=F&&F.on&&F.overlay;if(!rows.length&&!ov)return null;
var s=card('status');rows.forEach(function(r){var d=el('div','st');d.appendChild(el('i','dot '+(r.tone||'off')));d.appendChild(el('b',null,r.k));var v=el('span',null,r.v);v.title=r.v;d.appendChild(v);s.appendChild(d);});
if(ov){var on=ov.running&&ov.visible;var d=el('div','st');d.appendChild(el('i','dot '+(on?'ok':'off')));d.appendChild(el('b',null,'Overlay'));d.appendChild(el('span',null,ov.running?(ov.visible?'On':'Off'):'Not running'));
var sw=toggle(on,function(){post('hallow:nt-overlay');},'Overlay: '+(ov.visible?'on':'off'));sw.classList.add('ov');sw.disabled=!ov.running;sw.title=ov.running?'Turn Hallow Overlay on or off':'Hallow Overlay isn\'t running';d.appendChild(sw);s.appendChild(d);}
return s;},
recent:function(){var s=card('recent',false,act('Reopen last',function(){post('hallow:nt-open\treopen');}));var L=D.recent||[];if(!L.length)s.appendChild(el('div','note','Tabs you close show up here.'));L.forEach(function(r){s.appendChild(rowLink(r.u,r.t,r.h,lq(r.l,r.c)));});return s;},
downloads:function(){var s=card('downloads',false,act('All downloads',function(){post('hallow:nt-open\tdownloads');}));var L=D.downloads||[];if(!L.length)s.appendChild(el('div','note','No downloads yet.'));
L.forEach(function(r){var d=el('div','li');d.appendChild(svg('file',18));d.firstChild.className='fi';d.appendChild(el('span','lt',r.n));d.appendChild(el('small',null,r.m));s.appendChild(d);if(r.p!=null){var b=el('div','bar');var i=el('i');i.style.width=r.p+'%';b.appendChild(i);s.appendChild(b);}});return s;},
reading:function(){var s=card('reading');var L=D.reading||[];if(!L.length)s.appendChild(el('div','note','Nothing saved for later. Use “Add to reading list” on a page.'));L.forEach(function(r){s.appendChild(rowLink(r.u,r.t,r.h));});return s;},
bookmarks:function(){var s=card('bookmarks','span2',act('Manage',function(){post('hallow:nt-open\tbookmarks');}));var L=D.bookmarks||[];if(!L.length){s.appendChild(el('div','note','Your bookmarks bar is empty.'));return s;}
var w=el('div','bks');L.forEach(function(b){var a=el('a','bk');a.href=b.u;a.title=b.t+'\n'+b.u;a.appendChild(lq(b.l,b.c));a.appendChild(el('span',null,b.t));w.appendChild(a);});s.appendChild(w);return s;},
notes:function(){if(TD===null)TD=[];var s=card('notes');TD.forEach(function(t,i){var r=el('label','td'+(t.d?' done':''));var cb=el('input');cb.type='checkbox';cb.checked=!!t.d;
cb.onchange=function(){t.d=cb.checked;saveTodos();};r.appendChild(cb);r.appendChild(el('span',null,t.t));r.appendChild(tbtn('x','×','Remove this note',function(){TD.splice(i,1);saveTodos();}));s.appendChild(r);});
var inp=el('input','add');inp.placeholder='Add a note and press Enter';inp.maxLength=200;inp.setAttribute('aria-label','Add a note');
inp.onkeydown=function(e){var v=clean(inp.value);if(e.key==='Enter'&&v){TD.push({t:v,d:false});while(TD.length>30)TD.shift();saveTodos(true);}};s.appendChild(inp);return s;},
weather:function(){var s=card('weather');if(!C.city){s.appendChild(el('div','note','Type your city in Customise to see its weather here.'));var b=el('button','btn','Set your city');b.type='button';b.onclick=function(){openPanel('weather');};s.appendChild(b);return s;}
if(!W){s.appendChild(el('div','note','Getting the weather for '+C.city+'…'));return s;}if(W.error){s.appendChild(el('div','note',W.error));return s;}
var x=el('div','wx');var ic=svg(W.kind||'cloud',38);ic.className='wi';x.appendChild(ic);x.appendChild(el('div','tmp',W.t+'°'));var d=el('div','wd');d.appendChild(el('div',null,W.text));
d.appendChild(el('div',null,(W.hi!=null?'H '+W.hi+'°  L '+W.lo+'° · ':'')+W.place));x.appendChild(d);s.appendChild(x);return s;},
news:function(){var G=D.games;if(!G)return null;var s=card('news',true);var c=el('div','cols');var a=el('div');a.appendChild(el('h3',null,'News for your games'));
(G.news||[]).forEach(function(n){a.appendChild(rowLink(n.u,n.t,n.g));});if(!(G.news||[]).length)a.appendChild(el('div','note','No news for the games in your Hallow Hub library.'));
var b=el('div');b.appendChild(el('h3',null,'Free games'));(G.free||[]).forEach(function(n){b.appendChild(rowLink(n.u,n.t,n.w));});if(!(G.free||[]).length)b.appendChild(el('div','note','No free games right now.'));if(G.note)b.appendChild(el('div','note',G.note));
c.appendChild(a);c.appendChild(b);s.appendChild(c);return s;}};
function saveTodos(refocus){todoAt=Date.now();post('hallow:nt-todo\t'+JSON.stringify(TD));drawWidgets(true);if(refocus){var n=document.querySelector('#w-notes input.add');if(n)n.focus();}}
function drawWidgets(force){var g=$('hf');if(!force&&g.contains(document.activeElement)&&document.activeElement.tagName==='INPUT'){redrawLater=true;return;}if(TDn){TD=TDn;TDn=null;}g.textContent='';
(C.widgets||[]).forEach(function(w){if(!w.on||!WD[w.id])return;var s=null;try{s=WD[w.id]();}catch(e){}if(s)g.appendChild(s);});}
document.addEventListener('focusout',function(){if(redrawLater)setTimeout(function(){if(redrawLater&&!($('hf').contains(document.activeElement)&&document.activeElement.tagName==='INPUT')){redrawLater=false;drawWidgets(true);}},0);});
function drawHint(){var dh=$('dh');dh.textContent='';var H=D.defaultHint;if(!H)return;dh.appendChild(el('span',null,'Make Hallow Browser your default browser?'+(H.name?' Your links open in '+H.name+' now.':'')));
var go=el('button','go','Choose in Windows Settings');go.title='Opens Windows’ Default apps page for Hallow Browser - you choose there';go.onclick=function(){post('hallow:nt-default');};dh.appendChild(go);
var hx=el('button','x','×');hx.title='Don’t show this again';hx.setAttribute('aria-label','Don’t show this again');hx.onclick=function(){dh.textContent='';post('hallow:nt-default-off');};dh.appendChild(hx);}
function draw(){drawTiles();drawHint();drawWidgets();}
function applyAll(){applyLook();applySearch();clock();draw();}
function set(o){for(var k in o)C[k]=o[k];resolve();applyAll();buildPanel();sendCfg(o);}
function sendCfg(o){for(var k in o)pend[k]=o[k];clearTimeout(pT);pT=setTimeout(function(){pT=null;var p=pend;pend={};post('hallow:nt-cfg\t'+JSON.stringify(p));},250);}
function seg(opts,val,f,label){var d=el('div','seg');d.setAttribute('role','radiogroup');if(label)d.setAttribute('aria-label',label);opts.forEach(function(o){var b=el('button',o[0]===val?'on':'',o[1]);b.type='button';b.setAttribute('role','radio');b.setAttribute('aria-checked',o[0]===val?'true':'false');if(o[2])b.title=o[2];b.onclick=function(){if(o[0]!==val)f(o[0]);};d.appendChild(b);});return d;}
function prow(label,desc,ctl){var r=el('div','prow');var t=el('div','pl');t.appendChild(el('div',null,label));if(desc)t.appendChild(el('div','pd',desc));r.appendChild(t);if(ctl)r.appendChild(ctl);return r;}
function btn(t,f,pri){var b=el('button','btn'+(pri?' pri':''),t);b.type='button';b.onclick=f;return b;}
function panelOpen(){return $('pn').classList.contains('open');}
function buildPanel(){var sc=$('pnb');if(!panelOpen())return;var top=sc.scrollTop;sc.textContent='';function add(x){sc.appendChild(x);return x;}function lab(t){add(el('div','plab',t));}
lab('Background');add(seg([['hallow','Hallow'],['game','Game art'],['image','Picture'],['plain','Plain']],C.bg,function(v){if(v==='image'&&!C.hasPic){post('hallow:nt-pickbg');return;}set({bg:v});},'Background'));
if(C.bg==='hallow'){var sw=add(el('div','swatches'));GR.forEach(function(g){var b=el('button','swc'+(g[0]===C.grad?' on':''));b.type='button';b.title=g[1];b.setAttribute('aria-label',g[1]);
b.style.background='radial-gradient(circle at 75% 20%,'+g[2]+',transparent 70%),radial-gradient(circle at 20% 90%,'+g[3]+',transparent 70%),'+g[4];b.onclick=function(){set({grad:g[0]});};sw.appendChild(b);});}
if(C.bg==='game'){var G=(F&&F.games)||[];var se=el('select');se.setAttribute('aria-label','Game');var o0=el('option',null,'The game you played last');o0.value='';se.appendChild(o0);G.forEach(function(g){var o=el('option',null,g.n);o.value=g.id;se.appendChild(o);});se.value=C.game||'';se.onchange=function(){set({game:se.value});};
add(prow('Game',null,se));add(el('div','pnote',G.length?'Art from Steam’s library cache or Hallow Hub on this PC.':'Your games come from Hallow Hub’s library on this PC.'));}
if(C.bg==='image')add(prow('Your picture','A copy is kept beside this page, on this PC',btn('Change…',function(){post('hallow:nt-pickbg');})));
if(C.bg==='game'||C.bg==='image'){add(prow('Blur',null,toggle(C.blur,function(v){set({blur:v});},'Blur')));var rg=el('input');rg.type='range';rg.min=0;rg.max=80;rg.step=5;rg.value=C.dim;rg.setAttribute('aria-label','Dim');
rg.oninput=function(){C.dim=+rg.value;applyLook();};rg.onchange=function(){sendCfg({dim:C.dim});};add(prow('Dim',null,rg));}
lab('Look');add(prow('Theme',null,seg([['follow','Browser'],['light','Light'],['dark','Dark']],C.theme,function(v){set({theme:v});},'Theme')));
add(prow('Density',null,seg([['comfortable','Roomy'],['compact','Compact']],C.dens,function(v){set({dens:v});},'Density')));
add(prow('Layout',null,seg([['center','Centred'],['left','Left']],C.align,function(v){set({align:v});},'Layout')));
add(prow('Hallow Browser and Shield at the top',null,toggle(C.brand,function(v){set({brand:v});},'Hallow Browser and Shield at the top')));
lab('Clock');add(prow('Show the clock',null,toggle(C.clock,function(v){set({clock:v});},'Show the clock')));
add(seg([['windows','Like Windows'],['12','12-hour'],['24','24-hour']],C.fmt,function(v){set({fmt:v});},'Time format'));add(el('div','pnote','Windows shows '+(C.wh24?'24-hour':'12-hour')+' time on this PC.'));
add(prow('Seconds',null,toggle(C.secs,function(v){set({secs:v});},'Seconds')));add(prow('Date',null,toggle(C.date,function(v){set({date:v});},'Date')));add(prow('Greeting',null,toggle(C.greet,function(v){set({greet:v});},'Greeting')));
lab('Search');var es=el('select');es.setAttribute('aria-label','Search engine');var e0=el('option',null,'Like the address bar ('+C.barName+')');e0.value='';es.appendChild(e0);
C.engs.forEach(function(x){var o=el('option',null,x[1]);o.value=x[0];es.appendChild(o);});var oc=el('option',null,'Your own…');oc.value='custom';es.appendChild(oc);es.value=C.eng==='custom'&&!C.custom?'':C.eng;
var cw=el('div','wsub');cw.style.paddingLeft='0';cw.hidden=true;es.onchange=function(){if(es.value==='custom'&&!C.custom){cw.hidden=false;ci.focus();return;}set({eng:es.value});};add(prow('Search with',null,es));
var ci=el('input');ci.type='text';ci.placeholder='https://example.com/search?q=%s';ci.value=C.custom||'';ci.setAttribute('aria-label','Your own search address');var ce=el('div','err');
function saveCustom(){var v=ci.value.trim();if(!/^https?:\/\/[^\s]+$/i.test(v)||v.indexOf('%s')<0){ce.textContent='Use a web address with %s where your search words go.';return;}ce.textContent='';set({custom:v,eng:'custom'});}
ci.onkeydown=function(e){if(e.key==='Enter')saveCustom();};cw.appendChild(ci);cw.appendChild(el('div','pnote','%s is replaced by what you type.'));cw.appendChild(ce);cw.appendChild(btn('Use this address',saveCustom));if(C.eng==='custom')cw.hidden=false;add(cw);
var st=toggle(C.suggestOn&&C.canSuggest,function(v){set({suggestOn:v,suggest:v});},'Suggestions as you type');st.disabled=!C.canSuggest;
add(prow('Suggestions as you type',C.canSuggest?(C.suggestOn?'On: what you type here goes to '+C.engName+' for suggestions.':'Off: nothing is sent while you type.'):C.engName+' has no suggestions here - nothing is sent.',st));
lab('Shortcuts');add(prow('Show shortcuts',null,toggle(C.tiles,function(v){set({tiles:v});},'Show shortcuts')));
add(prow('Fill with your most visited sites','From this PC’s history',toggle(C.fill,function(v){set({fill:v});},'Fill with your most visited sites')));
add(prow('Rows',null,seg([[1,'1'],[2,'2'],[3,'3']],C.rows,function(v){set({rows:v});},'Rows')));
var bs=add(el('div','btns'));bs.appendChild(btn('Add a shortcut',function(){openEdit(null);}));bs.appendChild(btn('Show hidden ones again',function(){post('hallow:nt-unhide');}));
lab('Widgets');add(el('div','pnote','Drag to change the order.'));var wl=add(el('div','wl'));var W2=C.widgets;
W2.forEach(function(w,i){var r=el('div','wr');r.draggable=true;r.dataset.id=w.id;r.id='pw-'+w.id;var t=el('div','wt');var gp=svg('grip',16);gp.className='grip';t.appendChild(gp);var info=WL.filter(function(x){return x[0]===w.id;})[0]||[w.id,w.id,''];
var pl=el('div','pl');pl.appendChild(el('div',null,info[1]));pl.appendChild(el('div','pd',info[2]));t.appendChild(pl);
function mv(d){var L=W2.slice();var j=i+d;if(j<0||j>=L.length)return;var x=L[i];L[i]=L[j];L[j]=x;set({widgets:L});}
var up=tbtn('mv','↑','Move up',function(){mv(-1);});up.disabled=i===0;var dn=tbtn('mv','↓','Move down',function(){mv(1);});dn.disabled=i===W2.length-1;t.appendChild(up);t.appendChild(dn);
t.appendChild(toggle(w.on,function(v){set({widgets:W2.map(function(x){return {id:x.id,on:x.id===w.id?v:x.on};})});},info[1]));r.appendChild(t);
if(w.id==='weather'&&w.on){var sub=el('div','wsub');var cy=el('input');cy.type='text';cy.placeholder='Your city';cy.value=C.city;cy.maxLength=80;cy.setAttribute('aria-label','City');cy.id='pcity';
cy.onchange=function(){set({city:cy.value.trim()});};cy.onkeydown=function(e){if(e.key==='Enter')cy.onchange();};sub.appendChild(prow('City',null,cy));
sub.appendChild(prow('Units',null,seg([['c','°C'],['f','°F']],C.units,function(v){set({units:v});},'Units')));
sub.appendChild(el('div','pnote','Hallow Browser asks Open-Meteo (open-meteo.com) for this city’s weather at most every 30 minutes while a new tab is showing. No account or key, nothing else is sent. Off by default.'));r.appendChild(sub);}
if(w.id==='news'&&w.on)r.appendChild(el('div','wsub pnote','Asks Steam for news about the games in your Hallow Hub library and Epic for its free games, about twice a day.'));
r.ondragstart=function(e){dragEl=r;e.dataTransfer.effectAllowed='move';e.dataTransfer.setData('text/plain',w.id);setTimeout(function(){r.classList.add('drag');},0);};
r.ondragover=function(e){if(!dragEl||dragEl===r||!dragEl.classList.contains('wr'))return;e.preventDefault();var b=r.getBoundingClientRect();if(e.clientY>b.top+b.height/2)r.after(dragEl);else r.before(dragEl);};
r.ondragend=function(){if(!dragEl)return;dragEl.classList.remove('drag');dragEl=null;var ids=[].slice.call(wl.children).map(function(x){return x.dataset.id;});set({widgets:ids.map(function(id){return W2.filter(function(x){return x.id===id;})[0];})});};
wl.appendChild(r);});
var rs=add(el('div','reset'));(function plain(){rs.textContent='';rs.appendChild(btn('Reset to default',function(){rs.textContent='';rs.appendChild(el('div','pnote','Reset the look, clock, search, shortcut and widget choices? Your shortcuts, notes, picture and city stay.'));
var bb=el('div','btns');bb.appendChild(btn('Reset',function(){post('hallow:nt-reset');},true));bb.appendChild(btn('Cancel',plain));rs.appendChild(bb);}));})();
sc.scrollTop=top;}
function openPanel(at){var p=$('pn');p.hidden=false;p.classList.add('open');$('cz').setAttribute('aria-expanded','true');buildPanel();
setTimeout(function(){var t=at?$('pw-'+at):null;if(t){t.scrollIntoView({block:'center'});var c=$('pcity');if(c)c.focus();}else{var f=p.querySelector('.sc button,.sc select,.sc input');if(f)f.focus();}},60);}
function closePanel(){var p=$('pn');p.classList.remove('open');$('cz').setAttribute('aria-expanded','false');setTimeout(function(){if(!panelOpen())p.hidden=true;},200);$('cz').focus();}
$('cz').appendChild(svg('sliders',18));$('cz').appendChild(el('span','czt','Customise'));$('pnx').appendChild(svg('x',18));$('f').querySelector('.si').appendChild(svg('search',19));
$('cz').onclick=function(){if(panelOpen())closePanel();else openPanel();};$('pnx').onclick=closePanel;
$('f').onsubmit=function(e){e.preventDefault();var v=$('q').value.trim();if(!v)return;var a=asAddr(v);location.href=a||searchUrl(v);};
$('q').oninput=function(){var v=this.value.trim();clearTimeout(sgT);if(!C.suggest||v.length<2||v.length>120||asAddr(v)){hideSg();return;}sgT=setTimeout(function(){post('hallow:nt-suggest\t'+v);},200);};
$('q').onkeydown=function(e){var u=$('sg');if(u.hidden)return;var n=sgList.length;if(e.key==='ArrowDown'||e.key==='ArrowUp'){e.preventDefault();sgSel=e.key==='ArrowDown'?Math.min(n-1,sgSel+1):Math.max(-1,sgSel-1);
[].forEach.call(u.children,function(li,i){li.className=i===sgSel?'on':'';});if(sgSel>=0)this.value=sgList[sgSel];}else if(e.key==='Escape'){hideSg();}};
$('q').onblur=function(){setTimeout(hideSg,150);};
document.addEventListener('keydown',function(e){if(e.key==='Escape'){if(!$('ed').hidden)closeEdit();else if(panelOpen())closePanel();}else if(e.key==='/'&&(document.activeElement===document.body||!document.activeElement)){e.preventDefault();$('q').focus();}});
window.hallowRefresh=function(){return fetch('data.json?'+Date.now(),{cache:'no-store'}).then(function(r){return r.json();}).then(function(j){D=j||{};
if(D.cfg){var n=JSON.stringify(D.cfg);if(n!==lastCfg&&!pT){lastCfg=n;C=D.cfg;resolve();applyLook();applySearch();clock();buildPanel();}}if(Date.now()-todoAt>4000)TDn=D.todos?D.todos.slice():[];draw();return (D.tiles||[]).length;}).catch(function(){return -1;});};
window.hallowFamily=function(){return fetch('family.json?'+Date.now(),{cache:'no-store'}).then(function(r){return r.json();}).then(function(j){F=j;if(C.bg==='game'){applyLook();buildPanel();}drawWidgets();return F&&F.on?1:0;}).catch(function(){return -1;});};
window.hallowWeather=function(w){W=w;if(wOn('weather'))drawWidgets();};
window.hallowPanel=function(at){openPanel(at);return panelOpen();};
function shown(){post('hallow:nt-shown');if(wOn('weather')&&C.city)post('hallow:nt-weather');}
resolve();applyLook();applySearch();clock();
if(location.hash==='#customise')openPanel();
hallowRefresh();
document.addEventListener('visibilitychange',function(){if(!document.hidden){hallowRefresh();if(window.hallowFamily)hallowFamily();shown();clock();}});
(function(){var done=false;function go(){if(done)return;done=true;setTimeout(function(){window.hallowFamily();if(!document.hidden)shown();},0);}
try{new PerformanceObserver(function(l){if(l.getEntries().some(function(e){return e.name==='first-contentful-paint';}))go();}).observe({type:'paint',buffered:true});}catch(e){}
setTimeout(function(){if(!document.hidden)go();},1500);})();
";
    }
}
