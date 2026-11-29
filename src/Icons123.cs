// Hallow Browser 1.23 - two more Font Awesome Free glyphs (CC BY 4.0, the same set as Icons.g.cs), copied from Hallow Keys' own icon map (no
// download): "credit-card" (cards in the key menu) and "address-card" (contact info).
using System.Collections.Generic;
namespace HallowBrowser
{
    public static partial class Icons
    {
        // tests: which name a drawn icon came from ("" if none)
        public static string NameOf(System.Windows.Media.Geometry g) { foreach (var kv in cache) if (ReferenceEquals(kv.Value, g)) return kv.Key; return ""; }
        public static IEnumerable<string> Names { get { return Data.Keys; } }
        static void Add123()
        {
            if (!Data.ContainsKey("credit-card")) Data["credit-card"] = "M0 0L0 0M576 512L576 512M64 32C28.7 32 0 60.7 0 96l0 32 576 0 0-32c0-35.3-28.7-64-64-64L64 32zM576 224L0 224 0 416c0 35.3 28.7 64 64 64l448 0c35.3 0 64-28.7 64-64l0-192zM112 352l64 0c8.8 0 16 7.2 16 16s-7.2 16-16 16l-64 0c-8.8 0-16-7.2-16-16s7.2-16 16-16zm112 16c0-8.8 7.2-16 16-16l128 0c8.8 0 16 7.2 16 16s-7.2 16-16 16l-128 0c-8.8 0-16-7.2-16-16z";
            if (!Data.ContainsKey("address-card")) Data["address-card"] = "M0 0L0 0M576 512L576 512M64 32C28.7 32 0 60.7 0 96L0 416c0 35.3 28.7 64 64 64l448 0c35.3 0 64-28.7 64-64l0-320c0-35.3-28.7-64-64-64L64 32zm80 256l64 0c44.2 0 80 35.8 80 80c0 8.8-7.2 16-16 16L80 384c-8.8 0-16-7.2-16-16c0-44.2 35.8-80 80-80zm-32-96a64 64 0 1 1 128 0 64 64 0 1 1 -128 0zm256-32l128 0c8.8 0 16 7.2 16 16s-7.2 16-16 16l-128 0c-8.8 0-16-7.2-16-16s7.2-16 16-16zm0 64l128 0c8.8 0 16 7.2 16 16s-7.2 16-16 16l-128 0c-8.8 0-16-7.2-16-16s7.2-16 16-16zm0 64l128 0c8.8 0 16 7.2 16 16s-7.2 16-16 16l-128 0c-8.8 0-16-7.2-16-16s7.2-16 16-16z";
        }
    }
}
