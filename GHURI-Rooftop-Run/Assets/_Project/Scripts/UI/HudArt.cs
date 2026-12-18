using UnityEngine;

namespace Ghuri
{
    /// <summary>
    /// HUD icons painted procedurally at startup and smoothed with 4x4 supersampling.
    /// They stay crisp at any screen size and add nothing to the download.
    /// </summary>
    public static class HudArt
    {
        static Sprite _kite, _trophy, _ring, _chevron, _disc;

        public static Sprite Kite => _kite != null ? _kite : (_kite = Make(128, KitePx));
        public static Sprite Trophy => _trophy != null ? _trophy : (_trophy = Make(128, TrophyPx));
        public static Sprite Ring => _ring != null ? _ring : (_ring = Make(128, RingPx));
        public static Sprite Chevron => _chevron != null ? _chevron : (_chevron = Make(128, ChevronPx));
        /// <summary>Translucent plum disc with a cream rim, used behind the touch buttons.</summary>
        public static Sprite Disc => _disc != null ? _disc : (_disc = Make(128, DiscPx));

        static readonly Color Pink = Palette.Hex("#FF5C7A");
        static readonly Color Yellow = Palette.Hex("#FFD23F");
        static readonly Color Cyan = Palette.Hex("#4FD8F0");
        static readonly Color Orange = Palette.Hex("#FF8A3D");
        static readonly Color Cream = Palette.Hex("#FFF4E0");
        static readonly Color Plum = Palette.Hex("#3B1B4A");
        static readonly Color GoldDark = Palette.Hex("#D9932B");

        delegate Color PixelFn(float x, float y);

        static Sprite Make(int size, PixelFn f)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color[size * size];
            const int ss = 4;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // average in premultiplied space, otherwise the transparent samples drag edges towards black
                float r = 0, g = 0, b = 0, a = 0;
                for (int sy = 0; sy < ss; sy++)
                for (int sx = 0; sx < ss; sx++)
                {
                    var c = f((x + (sx + 0.5f) / ss) / size, (y + (sy + 0.5f) / ss) / size);
                    r += c.r * c.a; g += c.g * c.a; b += c.b * c.a; a += c.a;
                }
                px[y * size + x] = a > 1e-4f ? new Color(r / a, g / a, b / a, a / (ss * ss)) : Color.clear;
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }

        // diamond kite in four colours with a plum outline, darker spars and a short cream tail
        static Color KitePx(float x, float y)
        {
            float dx = x - 0.5f, dy = y - 0.53f;
            float d = Mathf.Abs(dx) / 0.33f + Mathf.Abs(dy) / 0.43f;
            // wavy tail hanging below
            float tx = x - 0.5f - 0.05f * Mathf.Sin(y * 30f);
            if (y < 0.12f && y > 0.02f && Mathf.Abs(tx) < 0.012f) return Cream;
            if (d > 1.14f) return Color.clear;
            if (d > 1f) return Plum;
            Color c = dx < 0 ? (dy > 0 ? Pink : Cyan) : (dy > 0 ? Yellow : Orange);
            if (Mathf.Abs(dx) < 0.012f || Mathf.Abs(dy - 0.08f) < 0.012f) c = Color.Lerp(c, Plum, 0.55f);
            // soft highlight, upper left
            c = Color.Lerp(c, Color.white, Mathf.Clamp01(0.25f - (dx + 0.1f) * (dx + 0.1f) * 2f - (dy - 0.15f) * (dy - 0.15f) * 2f));
            return c;
        }

        // gold cup built from a half-ellipse bowl, two ring handles, a stem and a stepped base
        static Color TrophyPx(float x, float y)
        {
            float cx = x - 0.5f;
            bool cup = y <= 0.86f && y >= 0.40f && (cx / 0.30f) * (cx / 0.30f) + ((y - 0.86f) / 0.46f) * ((y - 0.86f) / 0.46f) <= 1f;
            float hd = Mathf.Min(Vector2.Distance(new Vector2(x, y), new Vector2(0.21f, 0.70f)), Vector2.Distance(new Vector2(x, y), new Vector2(0.79f, 0.70f)));
            bool handle = Mathf.Abs(hd - 0.11f) < 0.035f && Mathf.Abs(cx) > 0.22f;
            bool stem = Mathf.Abs(cx) < 0.05f && y > 0.24f && y <= 0.42f;
            bool baseTop = Mathf.Abs(cx) < 0.15f && y > 0.18f && y <= 0.25f;
            bool baseBot = Mathf.Abs(cx) < 0.22f && y > 0.08f && y <= 0.18f;
            if (!(cup || handle || stem || baseTop || baseBot)) return Color.clear;
            Color c = Color.Lerp(GoldDark, Yellow, Mathf.Clamp01((y - 0.1f) * 1.6f));
            if (cup && cx < -0.12f && cx > -0.19f && y > 0.55f) c = Color.Lerp(c, Color.white, 0.6f);   // shine
            if (cup && y > 0.83f) c = Color.Lerp(c, GoldDark, 0.5f);                                    // rim
            return c;
        }

        static Color RingPx(float x, float y)
        {
            float d = Vector2.Distance(new Vector2(x, y), new Vector2(0.5f, 0.5f));
            return d < 0.5f && d > 0.40f ? Color.white : Color.clear;
        }

        // Points up. The touch buttons rotate the Image for the other directions.
        static Color ChevronPx(float x, float y)
        {
            var p = new Vector2(x, y);
            float d = Mathf.Min(Seg(p, new Vector2(0.24f, 0.38f), new Vector2(0.5f, 0.66f)), Seg(p, new Vector2(0.76f, 0.38f), new Vector2(0.5f, 0.66f)));
            return d < 0.075f ? Color.white : Color.clear;
        }

        static Color DiscPx(float x, float y)
        {
            float d = Vector2.Distance(new Vector2(x, y), new Vector2(0.5f, 0.5f));
            if (d > 0.5f) return Color.clear;
            if (d > 0.455f) return new Color(1f, 0.96f, 0.88f, 0.85f);           // cream rim
            float shade = Mathf.Lerp(0.30f, 0.16f, (0.5f - y) + 0.5f);            // a bit more opaque towards the top
            return new Color(0.23f, 0.11f, 0.29f, 0.55f + shade * 0.3f);
        }

        static float Seg(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t);
        }
    }
}
