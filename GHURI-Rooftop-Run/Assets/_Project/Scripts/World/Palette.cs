using UnityEngine;

namespace Ghuri
{
    /// <summary>GHURI's colours, authored in sRGB. MeshBuilder converts vertex colours to linear when it builds.</summary>
    public static class Palette
    {
        public static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }

        // core palette from the design doc (section 5)
        public static readonly Color DuskGold    = Hex("#F6B26B");
        public static readonly Color BrickOrange = Hex("#E07A4F");
        public static readonly Color SunsetPink  = Hex("#D2556E");
        public static readonly Color Plum        = Hex("#5C2A6B");
        public static readonly Color NightIndigo = Hex("#1E1A3D");
        public static readonly Color TankTeal    = Hex("#3FA7B5");
        public static readonly Color WindowLight = Hex("#FFE27A");

        // Buildings
        public static readonly Color[] Plaster =
        {
            Hex("#E8D3B0"), Hex("#E3A99B"), Hex("#C9D3AE"), Hex("#B8C4CF"), Hex("#E9C48B"), Hex("#D9B8C9")
        };
        public static readonly Color Glass      = Hex("#2E3552");
        public static readonly Color Brick      = Hex("#B5523B");
        public static readonly Color BrickLight = Hex("#D0724F");
        public static readonly Color Concrete   = Hex("#A79C93");
        public static readonly Color DarkMetal  = Hex("#4A4A55");
        public static readonly Color Wood       = Hex("#9B6B43");
        public static readonly Color DishWhite  = Hex("#EDEDED");
        public static readonly Color Wire       = Hex("#2A2530");

        // Laundry cloth
        public static readonly Color[] Cloth =
        {
            Hex("#E84A5F"), Hex("#FECE3F"), Hex("#3F8EFC"), Hex("#3FBF7F"), Hex("#F4F1EA"), Hex("#B65FCF")
        };

        // Kite token colours
        public static readonly Color[] Kites =
        {
            Hex("#FF4D6D"), Hex("#FFD23F"), Hex("#3BCEAC"), Hex("#4D96FF"), Hex("#FF8C42")
        };

        // Character
        public static readonly Color Kurta  = Hex("#FFD23F");
        public static readonly Color KurtaTrim = Hex("#E84A5F");
        public static readonly Color Pajama = Hex("#F4F1EA");
        public static readonly Color Skin   = Hex("#B9784F");
        public static readonly Color Hair   = Hex("#1B1416");
        public static readonly Color Sandal = Hex("#5B3A29");

        public static readonly Color Pigeon      = Hex("#8C8FA3");
        public static readonly Color PigeonNeck  = Hex("#5E7D86");

        public static Color Shade(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);
    }
}
