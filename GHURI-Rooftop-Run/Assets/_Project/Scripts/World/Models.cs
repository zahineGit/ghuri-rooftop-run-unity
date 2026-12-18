using UnityEngine;

namespace Ghuri
{
    /// <summary>
    /// Procedural low-poly meshes built once at boot: sky dome, kite tokens, pigeons, the runaway kite and so on.
    /// Rooftops come from Kit and props from imported models. Metres; lanes at x = -2.2, 0, 2.2, roof top at y = 0.
    /// </summary>
    public class Models
    {
        public const float RoofHalfWidth = 3.9f;
        public const float ChunkLength = 20f;

        public Mesh[] Tokens;
        public Mesh KiteWind, Pigeon, PigeonWing, RunawayKite;
        public Mesh SkyDome, Blob;

        readonly MeshBuilder _b = new MeshBuilder();

        public void BuildAll()
        {
            Tokens = new Mesh[Palette.Kites.Length];
            for (int i = 0; i < Tokens.Length; i++) Tokens[i] = BuildToken(i);
            KiteWind = BuildKiteWind();
            Pigeon = BuildPigeon();
            PigeonWing = BuildPigeonWing();
            RunawayKite = BuildRunawayKite();
            SkyDome = BuildSkyDome();
            Blob = BuildBlob();
        }

        // ---------- Pickups, birds and the runaway kite ----------

        Mesh BuildToken(int variant)
        {
            var b = _b;
            var a = Palette.Kites[variant % Palette.Kites.Length];
            var c = Palette.Kites[(variant + 2) % Palette.Kites.Length];
            b.Kite(Vector3.zero, 0.55f, 0.7f, a, c);
            b.Box(new Vector3(-0.015f, -0.55f, -0.015f), new Vector3(0.015f, -0.25f, 0.015f), c, c);
            return b.BuildAndClear("Token" + variant, true);   // kept readable because the confetti particles draw it
        }

        Mesh BuildKiteWind()
        {
            var b = _b;
            b.Kite(Vector3.zero, 0.9f, 1.15f, Palette.Hex("#7FE7FF"), Palette.Hex("#FFFFFF"));
            // tail bows
            for (int i = 0; i < 3; i++)
            {
                float y = -0.55f - i * 0.25f;
                b.Box(new Vector3(-0.1f, y - 0.03f, -0.02f), new Vector3(0.1f, y + 0.03f, 0.02f), Palette.Hex("#7FE7FF"), Palette.Hex("#7FE7FF"));
            }
            return b.BuildAndClear("KiteWind");
        }

        Mesh BuildPigeon()
        {
            var b = _b;
            var g = Palette.Pigeon;
            b.Box(new Vector3(-0.09f, 0.08f, -0.16f), new Vector3(0.09f, 0.22f, 0.12f), g, Palette.Shade(g, 1.1f));
            b.Box(new Vector3(-0.06f, 0.2f, 0.08f), new Vector3(0.06f, 0.32f, 0.2f), Palette.PigeonNeck, Palette.PigeonNeck);
            b.Box(new Vector3(-0.015f, 0.24f, 0.2f), new Vector3(0.015f, 0.27f, 0.25f), Palette.Hex("#E8B04B"), Palette.Hex("#E8B04B"));
            b.Box(new Vector3(-0.05f, 0.1f, -0.26f), new Vector3(0.05f, 0.14f, -0.16f), Palette.Shade(g, 0.7f), Palette.Shade(g, 0.7f));
            b.Box(new Vector3(-0.05f, 0f, -0.02f), new Vector3(-0.03f, 0.08f, 0f), Palette.Hex("#C0505A"), Palette.Hex("#C0505A"));
            b.Box(new Vector3(0.03f, 0f, -0.02f), new Vector3(0.05f, 0.08f, 0f), Palette.Hex("#C0505A"), Palette.Hex("#C0505A"));
            return b.BuildAndClear("Pigeon");
        }

        Mesh BuildPigeonWing()
        {
            var b = _b;
            var g = Palette.Shade(Palette.Pigeon, 0.92f);
            // hinge at x = 0, wing extends to +x
            b.Quad(new Vector3(0, 0, -0.1f), new Vector3(0, 0, 0.1f), new Vector3(0.3f, 0, 0.04f), new Vector3(0.3f, 0, -0.12f), g);
            b.Quad(new Vector3(0.3f, 0, -0.12f), new Vector3(0.3f, 0, 0.04f), new Vector3(0, 0, 0.1f), new Vector3(0, 0, -0.1f), Palette.Shade(g, 0.8f));
            return b.BuildAndClear("PigeonWing");
        }

        Mesh BuildRunawayKite()
        {
            var b = _b;
            b.Kite(Vector3.zero, 1.8f, 2.3f, Palette.Hex("#FF3B5C"), Palette.Hex("#FFD23F"));
            b.Box(new Vector3(-0.03f, -0.88f, -0.03f), new Vector3(0.03f, 1.43f, 0.03f), Palette.Wood, Palette.Wood);
            b.Box(new Vector3(-0.9f, -0.03f, -0.03f), new Vector3(0.9f, 0.03f, 0.03f), Palette.Wood, Palette.Wood);
            for (int i = 0; i < 5; i++)
            {
                float y = -1.2f - i * 0.45f;
                float x = Mathf.Sin(i * 1.3f) * 0.25f;
                var c = (i % 2 == 0) ? Palette.Hex("#FFD23F") : Palette.Hex("#FF3B5C");
                b.Box(new Vector3(x - 0.16f, y - 0.05f, -0.02f), new Vector3(x + 0.16f, y + 0.05f, 0.02f), c, c);
            }
            return b.BuildAndClear("RunawayKite");
        }

        // ---------- Sky ----------

        Mesh BuildSkyDome()
        {
            var b = _b;
            const int lon = 24, lat = 10;
            for (int y = 0; y < lat; y++)
            {
                float a0 = Mathf.Lerp(-0.35f, 1f, y / (float)lat) * Mathf.PI * 0.5f;
                float a1 = Mathf.Lerp(-0.35f, 1f, (y + 1) / (float)lat) * Mathf.PI * 0.5f;
                for (int x = 0; x < lon; x++)
                {
                    float b0 = x / (float)lon * Mathf.PI * 2f, b1 = (x + 1) / (float)lon * Mathf.PI * 2f;
                    Vector3 P(float lat_, float lon_) => new Vector3(Mathf.Cos(lat_) * Mathf.Cos(lon_), Mathf.Sin(lat_), Mathf.Cos(lat_) * Mathf.Sin(lon_));
                    b.Quad(P(a0, b0), P(a1, b0), P(a1, b1), P(a0, b1), Color.white);
                }
            }
            return b.BuildAndClear("SkyDome");
        }

        // ---------- Misc ----------

        Mesh BuildBlob()
        {
            var b = _b;
            var c = new Color(0.08f, 0.05f, 0.12f, 1f);
            b.Quad(new Vector3(-0.5f, 0, -0.5f), new Vector3(-0.5f, 0, 0.5f), new Vector3(0.5f, 0, 0.5f), new Vector3(0.5f, 0, -0.5f), c, 0.55f);
            return b.BuildAndClear("Blob");
        }
    }
}
