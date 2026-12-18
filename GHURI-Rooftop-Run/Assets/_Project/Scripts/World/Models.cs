using UnityEngine;

namespace Ghuri
{
    /// <summary>
    /// Every mesh in the game, generated once at boot from code (no imported models).
    /// Units are metres. Track: lanes at x = -2.2, 0, 2.2; rooftop top surface at local y = 0.
    /// </summary>
    public class Models
    {
        public const float RoofHalfWidth = 3.9f;
        public const float ChunkLength = 20f;

        public Mesh[] Buildings;
        public Mesh[] Neighbours;
        public Mesh[] Tokens;
        public Mesh Tank, Parapet, Dish, Laundry, Plank, KiteWind, Pigeon, PigeonWing, RunawayKite, Wire;
        public Mesh SkyDome, Blob, Quad;
        public Mesh[] Skyline;
        // Kid parts
        public Mesh KidTorso, KidHead, KidArm, KidLeg, KidHem;

        readonly MeshBuilder _b = new MeshBuilder();

        public void BuildAll()
        {
            var rng = new System.Random(1971);
            Buildings = new Mesh[4];
            for (int i = 0; i < Buildings.Length; i++) Buildings[i] = BuildBuilding(rng, i);
            Neighbours = new Mesh[6];
            for (int i = 0; i < Neighbours.Length; i++) Neighbours[i] = BuildNeighbour(rng, i);
            Tank = BuildTank();
            Parapet = BuildParapet();
            Dish = BuildDish();
            Laundry = BuildLaundry(rng);
            Plank = BuildPlank();
            Tokens = new Mesh[Palette.Kites.Length];
            for (int i = 0; i < Tokens.Length; i++) Tokens[i] = BuildToken(i);
            KiteWind = BuildKiteWind();
            Pigeon = BuildPigeon();
            PigeonWing = BuildPigeonWing();
            RunawayKite = BuildRunawayKite();
            Wire = BuildWire();
            SkyDome = BuildSkyDome();
            Blob = BuildBlob();
            Quad = BuildQuad();
            Skyline = new Mesh[3];
            for (int i = 0; i < 3; i++) Skyline[i] = BuildSkyline(rng, i);
            BuildKid();
        }

        // ---------- Buildings ----------

        Mesh BuildBuilding(System.Random rng, int variant)
        {
            var b = _b;
            var wall = Palette.Plaster[variant % Palette.Plaster.Length];
            var roof = Palette.Shade(Color.Lerp(wall, Palette.Concrete, 0.55f), 1.05f);
            float w = RoofHalfWidth, L = ChunkLength, depth = -34f;
            b.Box(new Vector3(-w, depth, 0), new Vector3(w, 0, L), wall, roof, 0.55f);

            // roof floor details: faint tile seams
            for (int s = 1; s < 5; s++)
            {
                float z = s * 4f;
                b.Quad(new Vector3(-w, 0.005f, z - 0.05f), new Vector3(-w, 0.005f, z + 0.05f), new Vector3(w, 0.005f, z + 0.05f), new Vector3(w, 0.005f, z - 0.05f), Palette.Shade(roof, 0.9f));
            }
            // rims along both sides (outside the lanes)
            var rim = Palette.Shade(wall, 0.92f);
            b.Box(new Vector3(-w, 0, 0), new Vector3(-w + 0.28f, 0.45f, L), rim, Palette.Shade(wall, 1.08f));
            b.Box(new Vector3(w - 0.28f, 0, 0), new Vector3(w, 0.45f, L), rim, Palette.Shade(wall, 1.08f));

            // windows on sides and the front face (visible across gaps)
            for (int floor = 0; floor < 8; floor++)
            {
                float y = -2.4f - floor * 3.1f;
                for (int col = 0; col < 7; col++)
                {
                    float z = 1.6f + col * 2.75f;
                    Window(b, rng, new Vector3(-w - 0.02f, y, z), Vector3.left, 0.9f, 1.3f);
                    Window(b, rng, new Vector3(w + 0.02f, y, z), Vector3.right, 0.9f, 1.3f);
                }
                for (int col = 0; col < 3; col++)
                    Window(b, rng, new Vector3(-2.4f + col * 2.4f, y, -0.02f), Vector3.back, 0.9f, 1.3f);
            }
            // small balcony slabs on the front face for silhouette
            for (int floor = 0; floor < 3; floor++)
            {
                float y = -3.4f - floor * 3.1f;
                b.Box(new Vector3(-3.2f, y, -0.7f), new Vector3(-1.4f, y + 0.12f, 0), Palette.Concrete, Palette.Concrete);
                b.Box(new Vector3(1.4f, y, -0.7f), new Vector3(3.2f, y + 0.12f, 0), Palette.Concrete, Palette.Concrete);
            }
            // corner props on rims: plant pots and a little antenna
            b.Box(new Vector3(-w + 0.02f, 0.45f, 3f), new Vector3(-w + 0.26f, 0.75f, 3.3f), Palette.BrickOrange, Palette.Hex("#3E8E4F"));
            b.Box(new Vector3(w - 0.26f, 0.45f, 12f), new Vector3(w - 0.02f, 0.75f, 12.3f), Palette.BrickOrange, Palette.Hex("#3E8E4F"));
            b.Box(new Vector3(w - 0.18f, 0.45f, 17f), new Vector3(w - 0.1f, 2.6f, 17.08f), Palette.DarkMetal, Palette.DarkMetal);
            return b.BuildAndClear("Building" + variant);
        }

        static void Window(MeshBuilder b, System.Random rng, Vector3 c, Vector3 normal, float w, float h)
        {
            bool lit = rng.NextDouble() < 0.45;
            float a = lit ? (0.55f + (float)rng.NextDouble() * 0.45f) : 0f;
            var right = Vector3.Cross(normal, Vector3.up).normalized * (w * 0.5f);
            var up = Vector3.up * (h * 0.5f);
            // quad facing "normal"
            b.Quad(c - right - up, c - right + up, c + right + up, c + right - up, Palette.Glass, a);
        }

        Mesh BuildNeighbour(System.Random rng, int variant)
        {
            var b = _b;
            var wall = Palette.Plaster[(variant + 2) % Palette.Plaster.Length];
            var roof = Color.Lerp(wall, Palette.Concrete, 0.6f);
            float hw = 3.5f, L = 14f, depth = -40f;
            b.Box(new Vector3(-hw, depth, 0), new Vector3(hw, 0, L), wall, roof, 0.5f);
            for (int floor = 0; floor < 9; floor++)
            {
                float y = -1.8f - floor * 3.1f;
                for (int col = 0; col < 5; col++)
                {
                    float z = 1.4f + col * 2.8f;
                    Window(b, rng, new Vector3(-hw - 0.02f, y, z), Vector3.left, 0.9f, 1.3f);
                    Window(b, rng, new Vector3(hw + 0.02f, y, z), Vector3.right, 0.9f, 1.3f);
                }
                for (int col = 0; col < 2; col++)
                    Window(b, rng, new Vector3(-1.4f + col * 2.8f, y, -0.02f), Vector3.back, 0.9f, 1.3f);
            }
            // rooftop furniture: water tank, stair hut or dish
            switch (variant % 3)
            {
                case 0:
                    b.Box(new Vector3(-1.5f, 0, 4f), new Vector3(1.5f, 2.4f, 7f), Palette.Shade(wall, 0.95f), roof);
                    b.Cylinder(new Vector3(0.5f, 2.4f, 5.5f), 0.7f, 1.4f, 8, Palette.Hex("#2B2B33"), Palette.Hex("#3A3A44"));
                    break;
                case 1:
                    b.Box(new Vector3(-0.6f, 0, 8f), new Vector3(0.6f, 1.6f, 9.2f), Palette.Concrete, Palette.Concrete);
                    b.Cylinder(new Vector3(-1.6f, 0, 3f), 0.8f, 1.8f, 8, Palette.TankTeal, Palette.Shade(Palette.TankTeal, 1.1f));
                    break;
                default:
                    b.Box(new Vector3(-2.2f, 0, 2f), new Vector3(-2.1f, 4f, 2.1f), Palette.DarkMetal, Palette.DarkMetal);
                    b.Box(new Vector3(-2.9f, 3.5f, 2.02f), new Vector3(-1.4f, 3.56f, 2.08f), Palette.DarkMetal, Palette.DarkMetal);
                    b.Box(new Vector3(1.0f, 0, 9f), new Vector3(3.0f, 0.9f, 11f), Palette.Brick, Palette.BrickLight);
                    break;
            }
            // rims
            b.Box(new Vector3(-hw, 0, 0), new Vector3(hw, 0.5f, 0.25f), Palette.Shade(wall, 0.9f), wall);
            b.Box(new Vector3(-hw, 0, L - 0.25f), new Vector3(hw, 0.5f, L), Palette.Shade(wall, 0.9f), wall);
            return b.BuildAndClear("Neighbour" + variant);
        }

        // ---------- Obstacles ----------

        Mesh BuildTank()
        {
            var b = _b;
            // stand
            var metal = Palette.DarkMetal;
            for (int i = 0; i < 4; i++)
            {
                float x = (i % 2 == 0) ? -0.6f : 0.5f;
                float z = (i < 2) ? -0.6f : 0.5f;
                b.Box(new Vector3(x, 0, z), new Vector3(x + 0.1f, 0.7f, z + 0.1f), metal, metal);
            }
            b.Box(new Vector3(-0.75f, 0.62f, -0.75f), new Vector3(0.75f, 0.72f, 0.75f), metal, metal);
            // tank body with ribs
            var teal = Palette.TankTeal;
            b.Cylinder(new Vector3(0, 0.72f, 0), 0.85f, 1.75f, 10, teal, Palette.Shade(teal, 1.15f), false);
            b.Cylinder(new Vector3(0, 1.15f, 0), 0.87f, 0.08f, 10, Palette.Shade(teal, 0.8f), teal, false);
            b.Cylinder(new Vector3(0, 1.85f, 0), 0.87f, 0.08f, 10, Palette.Shade(teal, 0.8f), teal, false);
            b.Cylinder(new Vector3(0, 2.47f, 0), 0.85f, 0.18f, 10, Palette.Shade(teal, 1.1f), Palette.Shade(teal, 1.2f), true, 0.45f);
            b.Cylinder(new Vector3(0, 2.65f, 0), 0.22f, 0.1f, 6, Palette.Shade(teal, 0.85f), Palette.Shade(teal, 1.25f));
            return b.BuildAndClear("Tank");
        }

        Mesh BuildParapet()
        {
            var b = _b;
            // 2.2 m wide low brick wall, 0.7 m tall, 0.4 deep, centred on lane
            b.Box(new Vector3(-1.1f, 0, -0.2f), new Vector3(1.1f, 0.62f, 0.2f), Palette.Brick, Palette.BrickLight, 0.75f);
            b.Box(new Vector3(-1.15f, 0.62f, -0.24f), new Vector3(1.15f, 0.72f, 0.24f), Palette.Concrete, Palette.Shade(Palette.Concrete, 1.1f));
            // brick courses
            for (int r = 0; r < 4; r++)
            {
                float y = 0.13f + r * 0.14f;
                b.Quad(new Vector3(-1.1f, y, -0.205f), new Vector3(-1.1f, y + 0.02f, -0.205f), new Vector3(1.1f, y + 0.02f, -0.205f), new Vector3(1.1f, y, -0.205f), Palette.Shade(Palette.Brick, 0.7f));
            }
            return b.BuildAndClear("Parapet");
        }

        Mesh BuildDish()
        {
            var b = _b;
            var white = Palette.DishWhite;
            b.Box(new Vector3(-0.3f, 0, -0.3f), new Vector3(0.3f, 0.12f, 0.3f), Palette.Concrete, Palette.Concrete);
            b.Box(new Vector3(-0.05f, 0.12f, -0.05f), new Vector3(0.05f, 0.55f, 0.05f), Palette.DarkMetal, Palette.DarkMetal);
            // dish: shallow cone tilted back toward the sky, facing the player
            b.SetTRS(new Vector3(0, 0.6f, 0), Quaternion.Euler(-60f, 0, 0), Vector3.one);
            b.Cone(Vector3.zero, 0.55f, -0.18f, 10, white);
            b.Cone(Vector3.zero, 0.55f, 0.06f, 10, Palette.Shade(white, 0.85f));
            b.Box(new Vector3(-0.02f, 0, -0.02f), new Vector3(0.02f, 0.45f, 0.02f), Palette.DarkMetal, Palette.DarkMetal);
            b.Box(new Vector3(-0.06f, 0.42f, -0.06f), new Vector3(0.06f, 0.5f, 0.06f), Palette.DarkMetal, Palette.DarkMetal);
            b.ResetMatrix();
            return b.BuildAndClear("Dish");
        }

        Mesh BuildLaundry(System.Random rng)
        {
            var b = _b;
            float w = RoofHalfWidth - 0.2f;
            var pole = Palette.Wood;
            b.Box(new Vector3(-w - 0.06f, 0, -0.06f), new Vector3(-w + 0.06f, 2.15f, 0.06f), pole, pole);
            b.Box(new Vector3(w - 0.06f, 0, -0.06f), new Vector3(w + 0.06f, 2.15f, 0.06f), pole, pole);
            // line
            b.Box(new Vector3(-w, 1.95f, -0.015f), new Vector3(w, 1.98f, 0.015f), Palette.Wire, Palette.Wire);
            // cloths hang from 1.95 down to ~1.0 (slide clears, standing does not)
            float x = -w + 0.25f;
            int i = 0;
            while (x < w - 0.5f)
            {
                float cw = 0.55f + (float)rng.NextDouble() * 0.45f;
                float drop = 0.75f + (float)rng.NextDouble() * 0.2f;
                var col = Palette.Cloth[(i + rng.Next(3)) % Palette.Cloth.Length];
                var dark = Palette.Shade(col, 0.82f);
                float top = 1.95f, bot = top - drop;
                // front and back faces with sway weight in uv.y (0 at the peg, 1 at the hem)
                b.Quad(new Vector3(x, bot, -0.02f), new Vector3(x, top, -0.02f), new Vector3(x + cw, top, -0.02f), new Vector3(x + cw, bot, -0.02f),
                    dark, col, col, dark, 0, new Vector2(0, 1), new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1));
                b.Quad(new Vector3(x + cw, bot, 0.02f), new Vector3(x + cw, top, 0.02f), new Vector3(x, top, 0.02f), new Vector3(x, bot, 0.02f),
                    dark, col, col, dark, 0, new Vector2(0, 1), new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1));
                x += cw + 0.08f + (float)rng.NextDouble() * 0.12f;
                i++;
            }
            return b.BuildAndClear("Laundry");
        }

        Mesh BuildPlank()
        {
            var b = _b;
            // 1 m long unit plank, scaled along z to the gap length at placement time
            var wood = Palette.Wood;
            b.Box(new Vector3(-0.75f, -0.12f, 0), new Vector3(-0.05f, 0f, 1f), wood, Palette.Shade(wood, 1.12f));
            b.Box(new Vector3(0.05f, -0.12f, 0), new Vector3(0.75f, 0f, 1f), Palette.Shade(wood, 0.92f), Palette.Shade(wood, 1.05f));
            return b.BuildAndClear("Plank");
        }

        Mesh BuildToken(int variant)
        {
            var b = _b;
            var a = Palette.Kites[variant % Palette.Kites.Length];
            var c = Palette.Kites[(variant + 2) % Palette.Kites.Length];
            b.Kite(Vector3.zero, 0.55f, 0.7f, a, c);
            b.Box(new Vector3(-0.015f, -0.55f, -0.015f), new Vector3(0.015f, -0.25f, 0.015f), c, c);
            return b.BuildAndClear("Token" + variant, true);   // readable: the kite confetti particles draw it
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

        Mesh BuildWire()
        {
            var b = _b;
            // sagging cable from x=-1 to x=+1 (scaled at placement)
            const int segs = 8;
            for (int i = 0; i < segs; i++)
            {
                float t0 = i / (float)segs, t1 = (i + 1) / (float)segs;
                float x0 = Mathf.Lerp(-1, 1, t0), x1 = Mathf.Lerp(-1, 1, t1);
                float y0 = -Mathf.Sin(t0 * Mathf.PI) * 0.12f, y1 = -Mathf.Sin(t1 * Mathf.PI) * 0.12f;
                b.Quad(new Vector3(x0, y0 - 0.012f, 0), new Vector3(x0, y0 + 0.012f, 0), new Vector3(x1, y1 + 0.012f, 0), new Vector3(x1, y1 - 0.012f, 0), Palette.Wire);
                b.Quad(new Vector3(x1, y1 - 0.012f, 0), new Vector3(x1, y1 + 0.012f, 0), new Vector3(x0, y0 + 0.012f, 0), new Vector3(x0, y0 - 0.012f, 0), Palette.Wire);
            }
            return b.BuildAndClear("Wire");
        }

        // ---------- Sky & skyline ----------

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

        Mesh BuildSkyline(System.Random rng, int layer)
        {
            var b = _b;
            // depth stored in colour.r for the silhouette shader
            var depthCol = new Color(layer / 2f, 0, 0, 0);
            float span = 700f;
            float x = -span * 0.5f;
            float baseY = -60f;
            float scale = 1f + layer * 0.35f;
            while (x < span * 0.5f)
            {
                float w = (6f + (float)rng.NextDouble() * 14f) * scale;
                float h = (8f + (float)rng.NextDouble() * 24f) * scale;
                if (rng.NextDouble() < 0.12) h *= 1.6f;
                AddSilBox(b, rng, x, x + w, baseY, h, depthCol, layer);
                float top = h;
                double r = rng.NextDouble();
                if (r < 0.10)
                {
                    // minaret: tall slim tower with a pointed cap
                    float mx = x + w * 0.5f;
                    float mh = h + (18f + (float)rng.NextDouble() * 14f) * scale;
                    AddSilQuad(b, mx - 1.0f * scale, mx + 1.0f * scale, baseY, mh, depthCol);
                    AddSilQuad(b, mx - 1.8f * scale, mx + 1.8f * scale, mh - 3f * scale, mh - 2f * scale, depthCol);
                    AddSilTri(b, mx - 1.2f * scale, mx + 1.2f * scale, mh, mh + 5f * scale, depthCol);
                }
                else if (r < 0.22)
                {
                    // dome
                    float dx = x + w * 0.5f, dr = w * 0.35f;
                    for (int s = 0; s < 6; s++)
                    {
                        float a0 = s / 6f * Mathf.PI, a1 = (s + 1) / 6f * Mathf.PI;
                        b.Tri(new Vector3(dx, top, 0), new Vector3(dx + Mathf.Cos(a1) * dr, top + Mathf.Sin(a1) * dr, 0),
                            new Vector3(dx + Mathf.Cos(a0) * dr, top + Mathf.Sin(a0) * dr, 0), depthCol);
                    }
                    AddSilTri(b, dx - 0.3f, dx + 0.3f, top + dr, top + dr + 3f * scale, depthCol);
                }
                else if (r < 0.45)
                {
                    // water tank on legs
                    float tx = x + w * (0.3f + (float)rng.NextDouble() * 0.4f);
                    AddSilQuad(b, tx - 0.15f * scale, tx + 0.15f * scale, top, top + 2.5f * scale, depthCol);
                    AddSilQuad(b, tx + 1.6f * scale, tx + 1.9f * scale, top, top + 2.5f * scale, depthCol);
                    AddSilQuad(b, tx - 0.4f * scale, tx + 2.2f * scale, top + 2.5f * scale, top + 5f * scale, depthCol);
                }
                else if (r < 0.6)
                {
                    // antenna
                    float ax = x + w * 0.7f;
                    AddSilQuad(b, ax - 0.12f, ax + 0.12f, top, top + 7f * scale, depthCol);
                }
                x += w + (float)rng.NextDouble() * 2f * scale;
            }
            return b.BuildAndClear("Skyline" + layer);
        }

        static void AddSilQuad(MeshBuilder b, float x0, float x1, float y0, float y1, Color c, float alpha = 0)
        {
            b.Quad(new Vector3(x0, y0, 0), new Vector3(x0, y1, 0), new Vector3(x1, y1, 0), new Vector3(x1, y0, 0), c, alpha);
        }

        static void AddSilTri(MeshBuilder b, float x0, float x1, float y0, float y1, Color c)
        {
            b.Tri(new Vector3(x0, y0, 0), new Vector3((x0 + x1) * 0.5f, y1, 0), new Vector3(x1, y0, 0), c);
        }

        static void AddSilBox(MeshBuilder b, System.Random rng, float x0, float x1, float baseY, float h, Color c, int layer)
        {
            AddSilQuad(b, x0, x1, baseY, h, c);
            // lit windows: small quads slightly in front
            float ws = 1.1f + layer * 0.4f;
            for (float y = h - 3f; y > -8f; y -= 3.2f + layer)
            {
                for (float x = x0 + 1.2f; x < x1 - 1.2f; x += 2.4f + layer)
                {
                    if (rng.NextDouble() < 0.3)
                    {
                        var p0 = new Vector3(x, y, -0.05f);
                        b.Quad(p0, p0 + new Vector3(0, ws, 0), p0 + new Vector3(ws * 0.7f, ws, 0), p0 + new Vector3(ws * 0.7f, 0, 0), c, 1f);
                    }
                }
            }
        }

        // ---------- Misc ----------

        Mesh BuildBlob()
        {
            var b = _b;
            var c = new Color(0.08f, 0.05f, 0.12f, 1f);
            b.Quad(new Vector3(-0.5f, 0, -0.5f), new Vector3(-0.5f, 0, 0.5f), new Vector3(0.5f, 0, 0.5f), new Vector3(0.5f, 0, -0.5f), c, 0.55f);
            return b.BuildAndClear("Blob");
        }

        Mesh BuildQuad()
        {
            var b = _b;
            b.Quad(new Vector3(-0.5f, -0.5f, 0), new Vector3(-0.5f, 0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(0.5f, -0.5f, 0), Color.white, 1f);
            return b.BuildAndClear("Quad");
        }

        // ---------- The kid ----------

        void BuildKid()
        {
            var b = _b;
            // torso pivot at hips; kurta to mid-thigh drawn as hem separately
            b.Box(new Vector3(-0.2f, 0, -0.12f), new Vector3(0.2f, 0.52f, 0.12f), Palette.Kurta, Palette.Kurta, 0.9f, false);
            b.Box(new Vector3(-0.07f, 0.4f, -0.125f), new Vector3(0.07f, 0.52f, -0.12f), Palette.KurtaTrim, Palette.KurtaTrim);
            b.Box(new Vector3(-0.08f, 0.52f, -0.06f), new Vector3(0.08f, 0.6f, 0.06f), Palette.Skin, Palette.Skin);
            KidTorso = b.BuildAndClear("KidTorso");

            // head pivot at neck; authored facing -z then turned 180 degrees so the face looks forward (+z)
            b.SetTRS(Vector3.zero, Quaternion.Euler(0, 180f, 0), Vector3.one);
            b.Box(new Vector3(-0.15f, 0, -0.15f), new Vector3(0.15f, 0.3f, 0.15f), Palette.Skin, Palette.Skin, 0.95f, false);
            b.Box(new Vector3(-0.16f, 0.2f, -0.17f), new Vector3(0.16f, 0.35f, 0.16f), Palette.Hair, Palette.Hair, 1f, false);
            b.Box(new Vector3(-0.16f, 0.05f, 0.1f), new Vector3(0.16f, 0.3f, 0.17f), Palette.Hair, Palette.Hair, 1f, false);
            // eyes
            b.Box(new Vector3(-0.09f, 0.14f, -0.155f), new Vector3(-0.04f, 0.19f, -0.15f), Palette.Hair, Palette.Hair);
            b.Box(new Vector3(0.04f, 0.14f, -0.155f), new Vector3(0.09f, 0.19f, -0.15f), Palette.Hair, Palette.Hair);
            KidHead = b.BuildAndClear("KidHead");

            // arm pivot at shoulder, hangs down -y
            b.Box(new Vector3(-0.06f, -0.3f, -0.06f), new Vector3(0.06f, 0f, 0.06f), Palette.Kurta, Palette.Kurta, 0.9f, false);
            b.Box(new Vector3(-0.05f, -0.48f, -0.05f), new Vector3(0.05f, -0.3f, 0.05f), Palette.Skin, Palette.Skin, 0.9f, false);
            KidArm = b.BuildAndClear("KidArm");

            // leg pivot at hip, hangs down -y
            b.Box(new Vector3(-0.075f, -0.68f, -0.075f), new Vector3(0.075f, 0f, 0.075f), Palette.Pajama, Palette.Pajama, 0.85f, false);
            b.Box(new Vector3(-0.08f, -0.76f, -0.07f), new Vector3(0.08f, -0.68f, 0.14f), Palette.Sandal, Palette.Sandal, 0.9f, false);
            KidLeg = b.BuildAndClear("KidLeg");

            // kurta hem (skirt) pivot at hips, flutters on slide
            b.Box(new Vector3(-0.22f, -0.32f, -0.14f), new Vector3(0.22f, 0.02f, 0.14f), Palette.Kurta, Palette.Kurta, 0.8f, false);
            b.Box(new Vector3(-0.225f, -0.32f, -0.145f), new Vector3(0.225f, -0.27f, 0.145f), Palette.KurtaTrim, Palette.KurtaTrim);
            KidHem = b.BuildAndClear("KidHem");
        }
    }
}
