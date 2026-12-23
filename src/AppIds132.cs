// Hallow Browser 1.32 - an installed site's window gets its own taskbar button. Windows groups windows by their AppUserModelID; without
// one of its own, an app window (Hallow Browser.exe --app ...) sat in the browser's taskbar group with the browser's icon. Now:
//  - each app window sets its own ID (SHGetPropertyStoreForWindow: System.AppUserModel.ID "HallowBrowser.App.<profile>.<app>"), plus
//    the relaunch command, name and icon, so pinning the button pins the app (its own icon, "--app <url> --profile <id>"); cleared when
//    the window is destroyed, as Windows asks
//  - the app's Start menu shortcut carries the same ID (so the pinned / Start shortcut and the open window are one button). Apps
//    installed before 1.32 get the ID on their shortcut the first time their window opens - only a shortcut the browser made, in its
//    own "Hallow Browser Apps" folder (tests: the test folder's)
//  - the browser's own windows keep Windows' default (worked out from the exe), so its jump list and pins are unchanged
using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Interop;

namespace HallowBrowser
{
    public static class AppWindowId
    {
        public const string Prefix = "HallowBrowser.App.";
        public const int MaxLength = 128;   // Windows' limit for an AppUserModelID
        static string Clean(string s, int max)
        {
            var b = new StringBuilder();
            foreach (var c in s ?? "") if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '-') b.Append(c);
            var r = b.ToString(); return r.Length > max ? r.Substring(0, max) : r;
        }
        static string Hash(string s) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(s ?? "")), 0, 6).Replace("-", "").ToLowerInvariant(); }
        // the ID for an app in a profile: letters, digits and dashes only (no spaces, no dots inside the parts), at most 128 characters;
        // an address that isn't installed ("adhoc") gets one from its scope, so the same site is the same button
        public static string For(string profileId, InstalledApp a)
        {
            if (a == null) return null;
            var app = a.Id == "adhoc" || string.IsNullOrEmpty(Clean(a.Id, 60)) ? "site-" + Hash((a.Scope ?? a.Url ?? "").ToLowerInvariant()) : Clean(a.Id, 60);
            var prof = Clean(profileId, 40); if (prof.Length == 0) prof = "default";
            var id = Prefix + prof + "." + app;
            return id.Length > MaxLength ? id.Substring(0, MaxLength) : id;
        }
        public static bool IsOurs(string id) { return id != null && id.StartsWith(Prefix, StringComparison.Ordinal); }

        public static string LastError;
        // ---- a window's properties
        public static bool SetForWindow(IntPtr hwnd, string id, string relaunch, string name, string icon)
        {
            LastError = null; IPropertyStore ps = null;
            try
            {
                var iid = typeof(IPropertyStore).GUID;
                int hr = SHGetPropertyStoreForWindow(hwnd, ref iid, out ps); if (hr < 0 || ps == null) { LastError = "hr " + hr; return false; }
                // the relaunch properties first: Windows reads them with the ID
                if (relaunch != null && name != null)
                {
                    Set(ps, Key(2), relaunch); Set(ps, Key(4), name);
                    if (icon != null) Set(ps, Key(3), icon);
                }
                Set(ps, Key(5), id);
                ps.Commit();
                return true;
            }
            catch (Exception e) { LastError = e.GetType().Name + ": " + e.Message; return false; }
            finally { if (ps != null) Marshal.ReleaseComObject(ps); }
        }
        public static bool ClearForWindow(IntPtr hwnd)
        {
            IPropertyStore ps = null;
            try
            {
                var iid = typeof(IPropertyStore).GUID;
                if (SHGetPropertyStoreForWindow(hwnd, ref iid, out ps) < 0 || ps == null) return false;
                foreach (var pid in new uint[] { 5, 2, 4, 3 }) { var k = Key(pid); var pv = new PropVariant(); ps.SetValue(ref k, ref pv); }   // VT_EMPTY
                ps.Commit(); return true;
            }
            catch { return false; }
            finally { if (ps != null) Marshal.ReleaseComObject(ps); }
        }
        public static string ReadForWindow(IntPtr hwnd, uint pid = 5)
        {
            IPropertyStore ps = null;
            try
            {
                var iid = typeof(IPropertyStore).GUID;
                if (SHGetPropertyStoreForWindow(hwnd, ref iid, out ps) < 0 || ps == null) return null;
                return Get(ps, Key(pid));
            }
            catch { return null; }
            finally { if (ps != null) Marshal.ReleaseComObject(ps); }
        }

        // ---- a shortcut's ID (System.AppUserModel.ID on the .lnk)
        public static bool SetOnShortcut(string lnk, string id)
        {
            LastError = null; object link = null;
            try
            {
                if (lnk == null || !File.Exists(lnk)) { LastError = "no shortcut"; return false; }
                link = new CShellLink(); var pf = (IPersistFile)link;
                pf.Load(lnk, 2);   // STGM_READWRITE
                var ps = (IPropertyStore)link;
                if (Get(ps, Key(5)) == id) return true;
                Set(ps, Key(5), id); ps.Commit();
                pf.Save(lnk, true);
                return true;
            }
            catch (Exception e) { LastError = e.GetType().Name + ": " + e.Message; return false; }
            finally { if (link != null) Marshal.ReleaseComObject(link); }
        }
        public static string ReadFromShortcut(string lnk)
        {
            object link = null;
            try
            {
                if (lnk == null || !File.Exists(lnk)) return null;
                link = new CShellLink(); ((IPersistFile)link).Load(lnk, 0);
                return Get((IPropertyStore)link, Key(5));
            }
            catch { return null; }
            finally { if (link != null) Marshal.ReleaseComObject(link); }
        }

        // ---- COM
        static PROPERTYKEY Key(uint pid) { return new PROPERTYKEY(new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), pid); }   // System.AppUserModel.*: 5 ID, 2 RelaunchCommand, 3 RelaunchIconResource, 4 RelaunchDisplayNameResource
        static void Set(IPropertyStore ps, PROPERTYKEY k, string v) { var pv = PropVariant.FromString(v); try { ps.SetValue(ref k, ref pv); } finally { PropVariant.Clear(ref pv); } }
        static string Get(IPropertyStore ps, PROPERTYKEY k)
        {
            PropVariant pv; ps.GetValue(ref k, out pv);
            try { return pv.vt == 31 && pv.p != IntPtr.Zero ? Marshal.PtrToStringUni(pv.p) : null; } finally { PropVariant.Clear(ref pv); }
        }
        [DllImport("shell32.dll")] static extern int SHGetPropertyStoreForWindow(IntPtr hwnd, ref Guid riid, [MarshalAs(UnmanagedType.Interface)] out IPropertyStore ppv);
        [ComImport, Guid("00021401-0000-0000-C000-000000000046")] class CShellLink { }
        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99")]
        interface IPropertyStore
        {
            void GetCount(out uint cProps); void GetAt(uint iProp, out PROPERTYKEY pkey); void GetValue(ref PROPERTYKEY key, out PropVariant pv);
            void SetValue(ref PROPERTYKEY key, ref PropVariant pv); void Commit();
        }
        [StructLayout(LayoutKind.Sequential, Pack = 4)] struct PROPERTYKEY { public Guid fmtid; public uint pid; public PROPERTYKEY(Guid g, uint p) { fmtid = g; pid = p; } }
        [StructLayout(LayoutKind.Explicit, Size = 24)]
        struct PropVariant
        {
            [FieldOffset(0)] public ushort vt; [FieldOffset(8)] public IntPtr p;
            public static PropVariant FromString(string s) { return new PropVariant { vt = 31, p = Marshal.StringToCoTaskMemUni(s) }; }   // VT_LPWSTR
            [DllImport("ole32.dll")] static extern int PropVariantClear(ref PropVariant pvar);
            public static void Clear(ref PropVariant v) { try { PropVariantClear(ref v); } catch { } }
        }
    }

    public partial class BrowserWindow
    {
        public string AppWindowIdSet;   // 1.32: the ID this app window set (null = none / not an app window)
        public static int AppShortcutsTagged;   // tests
        // called once the window has its handle (MakeAppWindow hooks it)
        void ApplyAppId132()
        {
            if (snap || App == null) return;
            var h = new WindowInteropHelper(this).Handle; if (h == IntPtr.Zero) return;
            var id = AppWindowId.For(BrowserSettings.ProfileId, App);
            var relaunch = "\"" + Program.ExePath + "\" " + SiteApps.ShortcutArgs(App.Url, BrowserSettings.ProfileId);
            var icon = App.Ico != null && File.Exists(App.Ico) ? App.Ico : Program.ExePath + ",0";
            if (AppWindowId.SetForWindow(h, id, relaunch, App.Name ?? "App", icon)) AppWindowIdSet = id;
            var src = HwndSource.FromHwnd(h);
            if (src != null) src.AddHook((IntPtr hw, int msg, IntPtr wp, IntPtr lp, ref bool handled) => { if (msg == 0x0002 /* WM_DESTROY */ && AppWindowIdSet != null) { AppWindowId.ClearForWindow(hw); AppWindowIdSet = null; } return IntPtr.Zero; });
            // an app installed before 1.32: its shortcut gets the same ID (only the browser's own shortcut, in its own folder)
            var lnk = App.Shortcut;
            if (lnk != null && App.Id != "adhoc" && IsOwnAppShortcut(lnk))
            {
                var _ = Dispatcher.BeginInvoke(new Action(() => { try { if (AppWindowId.ReadFromShortcut(lnk) != id && AppWindowId.SetOnShortcut(lnk, id)) AppShortcutsTagged++; } catch { } }), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            }
        }
        public static bool IsOwnAppShortcut(string lnk)
        {
            try
            {
                var dir = Path.GetFullPath(SiteApps.StartMenuDir).TrimEnd('\\') + "\\";
                return lnk.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) && Path.GetFullPath(lnk).StartsWith(dir, StringComparison.OrdinalIgnoreCase) && File.Exists(lnk);
            }
            catch { return false; }
        }
    }
}
