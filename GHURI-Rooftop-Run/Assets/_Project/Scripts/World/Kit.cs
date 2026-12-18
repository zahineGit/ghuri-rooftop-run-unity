using System.Collections.Generic;
using UnityEngine;

namespace Ghuri
{
    /// <summary>
    /// The modular rooftop kit: grid-snapped pieces built in code with real UVs (metres / tile size), so the
    /// generated textures tile cleanly and every piece snaps to the 20 m chunk and 2.2 m lane grid.
    /// Every vertex carries a baked corner darkness in uv2.y (bottoms of walls, floor along walls), which the
    /// GHURI/Lit shader turns into soft contact shading, and tangents for the normal maps.
    /// </summary>
    public static class Kit
    {
        // building submeshes
        public const int SubFloor = 0, SubFacade = 1, SubWall = 2, SubCap = 3, SubMetal = 4, SubBrick = 5;
        public const int BuildingSubmeshes = 6;
        // older 3-submesh pieces (neighbours, parapet): floor, facade, trim
        public const int SubRoof = 0, SubTrim = 2;

        const float FacadeW = 4.4f;      // one facade repeat: two windows
        const float FacadeH = 3.6f;      // one floor
        const float TrimTile = 2.4f;
        const float BrickTile = 1.6f;

        public const float WallW = 0.26f, WallH = 0.92f, CapTop = 0.99f;

        // ------------------------------------------------------------------ mesh builder

        public class KitMesh
        {
            readonly List<Vector3> _v = new List<Vector3>(1024);
            readonly List<Vector3> _n = new List<Vector3>(1024);
            readonly List<Vector2> _uv = new List<Vector2>(1024);
            readonly List<Vector2> _uv2 = new List<Vector2>(1024);
            readonly List<int>[] _tris;

            public KitMesh(int submeshes)
            {
                _tris = new List<int>[submeshes];
                for (int i = 0; i < submeshes; i++) _tris[i] = new List<int>(512);
            }

            /// <summary>
            /// Quad p0..p3 (Unity: clockwise winding = front). sway0/1: cloth sway weight for the p0/p3 edge and
            /// the p1/p2 edge. dark: corner darkness per vertex (p0..p3), or null for none.
            /// </summary>
            public void Quad(int sub, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3,
                             Vector2 t0, Vector2 t1, Vector2 t2, Vector2 t3, float sway0 = 0, float sway1 = 0, Vector4? dark = null)
            {
                var n = Vector3.Cross(p1 - p0, p2 - p0).normalized;
                var d = dark ?? Vector4.zero;
                int i = _v.Count;
                _v.Add(p0); _v.Add(p1); _v.Add(p2); _v.Add(p3);
                _n.Add(n); _n.Add(n); _n.Add(n); _n.Add(n);
                _uv.Add(t0); _uv.Add(t1); _uv.Add(t2); _uv.Add(t3);
                _uv2.Add(new Vector2(sway0, d.x)); _uv2.Add(new Vector2(sway1, d.y));
                _uv2.Add(new Vector2(sway1, d.z)); _uv2.Add(new Vector2(sway0, d.w));
                var t = _tris[sub];
                t.Add(i); t.Add(i + 1); t.Add(i + 2);
                t.Add(i); t.Add(i + 2); t.Add(i + 3);
            }

            public void Box(int sub, Vector3 min, Vector3 max, float tile, Faces faces = Faces.All, float vOffset = 0f, float darkBottom = 0f)
                => Box(sub, min, max, new Vector2(tile, tile), faces, vOffset, darkBottom);

            /// <summary>
            /// Axis-aligned box with world-scaled UVs (tile.x across, tile.y up the side faces). darkBottom darkens
            /// the bottom edge of the side faces (where a wall meets the floor).
            /// </summary>
            public void Box(int sub, Vector3 min, Vector3 max, Vector2 tile, Faces faces, float vOffset, float darkBottom = 0f)
            {
                float x0 = min.x, y0 = min.y, z0 = min.z, x1 = max.x, y1 = max.y, z1 = max.z;
                var tt = new Vector2(tile.x, tile.x);
                var sd = new Vector4(darkBottom, 0, 0, darkBottom);
                if ((faces & Faces.Top) != 0)
                    Quad(sub, new Vector3(x0, y1, z0), new Vector3(x0, y1, z1), new Vector3(x1, y1, z1), new Vector3(x1, y1, z0),
                        UV(x0, z0, tt), UV(x0, z1, tt), UV(x1, z1, tt), UV(x1, z0, tt));
                if ((faces & Faces.Bottom) != 0)
                    Quad(sub, new Vector3(x0, y0, z0), new Vector3(x1, y0, z0), new Vector3(x1, y0, z1), new Vector3(x0, y0, z1),
                        UV(x0, z0, tt), UV(x1, z0, tt), UV(x1, z1, tt), UV(x0, z1, tt));
                if ((faces & Faces.Left) != 0)
                    Quad(sub, new Vector3(x0, y0, z1), new Vector3(x0, y1, z1), new Vector3(x0, y1, z0), new Vector3(x0, y0, z0),
                        UV(-z1, y0 + vOffset, tile), UV(-z1, y1 + vOffset, tile), UV(-z0, y1 + vOffset, tile), UV(-z0, y0 + vOffset, tile), 0, 0, sd);
                if ((faces & Faces.Right) != 0)
                    Quad(sub, new Vector3(x1, y0, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z1), new Vector3(x1, y0, z1),
                        UV(z0, y0 + vOffset, tile), UV(z0, y1 + vOffset, tile), UV(z1, y1 + vOffset, tile), UV(z1, y0 + vOffset, tile), 0, 0, sd);
                if ((faces & Faces.Front) != 0)
                    Quad(sub, new Vector3(x0, y0, z0), new Vector3(x0, y1, z0), new Vector3(x1, y1, z0), new Vector3(x1, y0, z0),
                        UV(x0, y0 + vOffset, tile), UV(x0, y1 + vOffset, tile), UV(x1, y1 + vOffset, tile), UV(x1, y0 + vOffset, tile), 0, 0, sd);
                if ((faces & Faces.Back) != 0)
                    Quad(sub, new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), new Vector3(x0, y0, z1),
                        UV(-x1, y0 + vOffset, tile), UV(-x1, y1 + vOffset, tile), UV(-x0, y1 + vOffset, tile), UV(-x0, y0 + vOffset, tile), 0, 0, sd);
            }

            /// <summary>A floor strip from x0 to x1 (top at y), darkness d0 at x0 and d1 at x1.</summary>
            public void FloorStrip(int sub, float x0, float x1, float y, float z0, float z1, float tile, float d0, float d1)
            {
                var tt = new Vector2(tile, tile);
                Quad(sub, new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0),
                    UV(x0, z0, tt), UV(x0, z1, tt), UV(x1, z1, tt), UV(x1, z0, tt), 0, 0, new Vector4(d0, d0, d1, d1));
            }

            static Vector2 UV(float a, float b, Vector2 tile) => new Vector2(a / tile.x, b / tile.y);

            public Mesh Build(string name)
            {
                var m = new Mesh { name = name };
                if (_v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(_v);
                m.SetNormals(_n);
                m.SetUVs(0, _uv);
                m.SetUVs(1, _uv2);
                m.subMeshCount = _tris.Length;
                for (int i = 0; i < _tris.Length; i++) m.SetTriangles(_tris[i], i, false);
                m.RecalculateBounds();
                m.RecalculateTangents();
                m.UploadMeshData(true);
                return m;
            }
        }

        [System.Flags]
        public enum Faces { None = 0, Top = 1, Bottom = 2, Left = 4, Right = 8, Front = 16, Back = 32, All = 63, Sides = Left | Right | Front | Back }

        // ------------------------------------------------------------------ rooftop styles

        public enum WallStyle { Plaster, Brick, Railing }

        /// <summary>One rooftop variant. Terrace: extra floor beside the lanes on one side, with a stair hut and/or a tank stand.</summary>
        public struct RoofStyle
        {
            public WallStyle left, right;
            public float floorTile;     // metres per texture repeat of the floor
            public int terraceSide;     // -1 left, 1 right, 0 none
            public float terraceWidth;  // metres beyond the normal roof edge
            public bool hut, tankStand;
            public bool pillars;
        }

        /// <summary>Wall-top height on one side (plants and pigeons sit here), or -1 if the side has no flat top.</summary>
        public static float WallTop(WallStyle s) => s == WallStyle.Railing ? -1f : CapTop;

        /// <summary>
        /// A runnable rooftop: floor (top at y = 0) from z = 0 to length, facade down to depth, a wall or railing
        /// along each outer edge, and a cornice band. Submeshes: floor, facade, wall, cap (plaster), metal, brick.
        /// </summary>
        public static Mesh Building(float halfWidth, float length, float depth, RoofStyle s, string name)
        {
            var k = new KitMesh(BuildingSubmeshes);
            float xl = -halfWidth - (s.terraceSide < 0 ? s.terraceWidth : 0f);
            float xr = halfWidth + (s.terraceSide > 0 ? s.terraceWidth : 0f);
            float tile = s.floorTile > 0 ? s.floorTile : 4f;

            // floor in strips so the edges along the walls get contact shading
            const float fade = 0.85f, dark = 0.75f;
            float il = xl + WallW, ir = xr - WallW;
            k.FloorStrip(SubFloor, xl, il, 0, 0, length, tile, dark, dark);
            k.FloorStrip(SubFloor, il, il + fade, 0, 0, length, tile, dark, 0);
            k.FloorStrip(SubFloor, il + fade, ir - fade, 0, 0, length, tile, 0, 0);
            k.FloorStrip(SubFloor, ir - fade, ir, 0, 0, length, tile, 0, dark);
            k.FloorStrip(SubFloor, ir, xr, 0, 0, length, tile, dark, dark);
            // slab edge seen across gaps
            k.Box(SubCap, new Vector3(xl, -0.3f, 0), new Vector3(xr, 0, length), new Vector2(TrimTile, TrimTile), Faces.Front | Faces.Back, 0);

            Facade(k, xl, xr, depth, -0.3f, 0, length, Faces.Left | Faces.Right | Faces.Front);

            EdgeWall(k, s.left, xl, xl + WallW, length, s.pillars, -1);
            EdgeWall(k, s.right, xr - WallW, xr, length, s.pillars, 1);

            if (s.terraceSide != 0)
                Terrace(k, s, s.terraceSide < 0 ? xl + WallW : xr - WallW, s.terraceSide, length);

            // cornice band
            const float co = 0.14f;
            k.Box(SubCap, new Vector3(xl - co, -0.62f, -co), new Vector3(xl, -0.3f, length), TrimTile, Faces.Top | Faces.Bottom | Faces.Left | Faces.Front);
            k.Box(SubCap, new Vector3(xr, -0.62f, -co), new Vector3(xr + co, -0.3f, length), TrimTile, Faces.Top | Faces.Bottom | Faces.Right | Faces.Front);
            k.Box(SubCap, new Vector3(xl, -0.62f, -co), new Vector3(xr, -0.3f, 0), TrimTile, Faces.Top | Faces.Bottom | Faces.Front);
            return k.Build(name);
        }

        static void EdgeWall(KitMesh k, WallStyle style, float x0, float x1, float length, bool pillars, int side)
        {
            const float dk = 0.8f;
            switch (style)
            {
                case WallStyle.Plaster:
                    // weathered cement: one texture height over the wall (rain streaks at the top, moss at the foot)
                    k.Box(SubWall, new Vector3(x0, 0, 0), new Vector3(x1, WallH, length), new Vector2(3.2f, WallH), Faces.Sides, 0, dk);
                    Cap(k, x0, x1, length);
                    if (pillars) Pillars(k, x0, x1, length, SubBrick, BrickTile);
                    break;
                case WallStyle.Brick:
                    k.Box(SubBrick, new Vector3(x0, 0, 0), new Vector3(x1, WallH, length), BrickTile, Faces.Sides, 0, dk);
                    Cap(k, x0, x1, length);
                    if (pillars) Pillars(k, x0, x1, length, SubWall, 0); // plastered pillars on a brick wall
                    break;
                case WallStyle.Railing:
                    // low curb, posts every 2 m and an iron grille of thin bars
                    const float curb = 0.32f, top = 1.0f;
                    k.Box(SubWall, new Vector3(x0, 0, 0), new Vector3(x1, curb, length), new Vector2(3.2f, WallH), Faces.Sides, 0, dk);
                    k.Box(SubCap, new Vector3(x0 - 0.03f, curb, -0.01f), new Vector3(x1 + 0.03f, curb + 0.05f, length + 0.01f), 1.2f, Faces.All);
                    float cx = (x0 + x1) * 0.5f;
                    for (float z = 0.06f; z < length; z += 2f)
                        k.Box(SubMetal, new Vector3(cx - 0.04f, curb, z - 0.04f), new Vector3(cx + 0.04f, top + 0.04f, z + 0.04f), 0.5f, Faces.Sides | Faces.Top);
                    k.Box(SubMetal, new Vector3(cx - 0.035f, top - 0.03f, 0), new Vector3(cx + 0.035f, top + 0.02f, length), 0.5f, Faces.All);
                    k.Box(SubMetal, new Vector3(cx - 0.02f, curb + 0.14f, 0), new Vector3(cx + 0.02f, curb + 0.17f, length), 0.5f, Faces.All);
                    for (float z = 0.2f; z < length; z += 0.16f)
                        k.Box(SubMetal, new Vector3(cx - 0.011f, curb + 0.05f, z - 0.011f), new Vector3(cx + 0.011f, top - 0.03f, z + 0.011f), 0.5f, Faces.Left | Faces.Right | Faces.Front | Faces.Back);
                    break;
            }
        }

        static void Cap(KitMesh k, float x0, float x1, float length)
        {
            k.Box(SubCap, new Vector3(x0 - 0.04f, WallH, -0.02f), new Vector3(x1 + 0.04f, CapTop, length + 0.02f), 1.2f, Faces.All);
        }

        static void Pillars(KitMesh k, float x0, float x1, float length, int sub, float tile)
        {
            float cx = (x0 + x1) * 0.5f;
            for (float z = 2.5f; z < length; z += 5f)
            {
                var mn = new Vector3(cx - 0.24f, 0, z - 0.24f);
                var mx = new Vector3(cx + 0.24f, WallH + 0.32f, z + 0.24f);
                if (tile > 0) k.Box(sub, mn, mx, tile, Faces.Sides, 0, 0.7f);
                else k.Box(sub, mn, mx, new Vector2(3.2f, WallH + 0.32f), Faces.Sides, 0, 0.7f);
                k.Box(SubCap, new Vector3(cx - 0.28f, WallH + 0.32f, z - 0.28f), new Vector3(cx + 0.28f, WallH + 0.4f, z + 0.28f), 1.2f, Faces.All);
            }
        }

        /// <summary>The terrace beside the lanes: a stair hut (door facing the runner) and a raised tank stand.</summary>
        static void Terrace(KitMesh k, RoofStyle s, float outer, int side, float length)
        {
            // outer = inside face of the terrace's edge wall; items stand between it and the lanes
            if (s.hut)
            {
                const float hw = 2.4f, hl = 3.4f, hh = 2.5f;
                float a = outer - side * 0.05f, b = a - side * hw;
                float x0 = Mathf.Min(a, b), x1 = Mathf.Max(a, b);
                float z0 = 3f, z1 = z0 + hl;
                k.Box(SubWall, new Vector3(x0, 0, z0), new Vector3(x1, hh, z1), new Vector2(3.2f, hh), Faces.Sides, 0, 0.8f);
                k.Box(SubCap, new Vector3(x0 - 0.12f, hh, z0 - 0.12f), new Vector3(x1 + 0.12f, hh + 0.14f, z1 + 0.12f), 1.2f, Faces.All);
                // door on the lane side: a dark painted-metal panel in a plaster frame
                float fx = side < 0 ? x1 + 0.01f : x0 - 0.01f;
                float dz0 = z0 + 0.9f, dz1 = dz0 + 0.95f;
                if (side < 0)
                    k.Quad(SubMetal, new Vector3(fx, 0, dz0), new Vector3(fx, 2.0f, dz0), new Vector3(fx, 2.0f, dz1), new Vector3(fx, 0, dz1),
                        new Vector2(0, 0), new Vector2(0, 2f), new Vector2(1f, 2f), new Vector2(1f, 0));
                else
                    k.Quad(SubMetal, new Vector3(fx, 0, dz1), new Vector3(fx, 2.0f, dz1), new Vector3(fx, 2.0f, dz0), new Vector3(fx, 0, dz0),
                        new Vector2(0, 0), new Vector2(0, 2f), new Vector2(1f, 2f), new Vector2(1f, 0));
            }
            if (s.tankStand)
            {
                // a 0.7 m concrete stand for the water tank (the tank prop is placed on it by the track)
                float c = outer - side * 1.25f;
                k.Box(SubCap, new Vector3(c - 1.0f, 0, 12.5f), new Vector3(c + 1.0f, 0.7f, 14.5f), 1.2f, Faces.Sides | Faces.Top, 0, 0.7f);
            }
        }

        /// <summary>Where the tank sits on a terrace tank stand (local to the rooftop), mirrors Terrace().</summary>
        public static Vector3 TankStandSpot(float halfWidth, RoofStyle s)
        {
            float edge = s.terraceSide < 0 ? -halfWidth - s.terraceWidth + WallW : halfWidth + s.terraceWidth - WallW;
            return new Vector3(edge - s.terraceSide * 1.25f, 0.7f, 13.5f);
        }

        public const float RunWallSeg = 4.4f;   // one facade repeat
        public const float RunWallFace = 3.45f; // |x| of the face the kid runs on

        /// <summary>
        /// One 4.4 m segment of the tall building wall beside a wall-run gap. Its face (facade with windows, at
        /// local x = 0) looks towards the lanes; side -1 = the wall is on the left. Rises to 2.9 m above the roofs.
        /// Submeshes: facade, cap.
        /// </summary>
        public static Mesh RunWall(int side)
        {
            var k = new KitMesh(2);
            float x0 = side < 0 ? -3f : 0f, x1 = side < 0 ? 0f : 3f;
            Faces face = side < 0 ? Faces.Right : Faces.Left;
            k.Box(0, new Vector3(x0, -34f, 0), new Vector3(x1, 2.9f, RunWallSeg), new Vector2(FacadeW, FacadeH), face | Faces.Front | Faces.Back, FacadeH - 2.9f);
            k.Box(1, new Vector3(x0 - 0.1f, 2.9f, 0), new Vector3(x1 + 0.1f, 3.1f, RunWallSeg), 1.2f, Faces.All);
            k.Box(1, new Vector3(x0 - 0.12f, 2.1f, 0), new Vector3(x1 + 0.12f, 2.28f, RunWallSeg), 1.2f, Faces.Top | Faces.Bottom | face);
            return k.Build("RunWall" + side);
        }

        /// <summary>A neighbour building seen from the runner's roof: facade on every side, walls all round.</summary>
        public static Mesh Neighbour(float halfWidth, float halfLength, float depth, string name)
        {
            var k = new KitMesh(3);
            float w = halfWidth, l = halfLength;
            k.FloorStrip(SubRoof, -w, w, 0, -l, l, 4f, 0, 0);
            Facade(k, -w, w, depth, -0.05f, -l, l, Faces.Sides);
            const float c = 0.25f, h = 0.6f;
            var t = new Vector2(3.2f, WallH);
            k.Box(SubTrim, new Vector3(-w, 0, -l), new Vector3(w, h, -l + c), t, Faces.Top | Faces.Front | Faces.Back | Faces.Left | Faces.Right, 0, 0.7f);
            k.Box(SubTrim, new Vector3(-w, 0, l - c), new Vector3(w, h, l), t, Faces.Top | Faces.Front | Faces.Back | Faces.Left | Faces.Right, 0, 0.7f);
            k.Box(SubTrim, new Vector3(-w, 0, -l + c), new Vector3(-w + c, h, l - c), t, Faces.Top | Faces.Left | Faces.Right, 0, 0.7f);
            k.Box(SubTrim, new Vector3(w - c, 0, -l + c), new Vector3(w, h, l - c), t, Faces.Top | Faces.Left | Faces.Right, 0, 0.7f);
            if (halfWidth > 3.2f)
            {
                var hm = new Vector3(-w + 0.6f, 0, -l + 0.6f);
                k.Box(SubTrim, hm, hm + new Vector3(2.2f, 2.4f, 2.4f), new Vector2(3.2f, 2.4f), Faces.Top | Faces.Sides, 0, 0.7f);
            }
            return k.Build(name);
        }

        static void Facade(KitMesh k, float x0, float x1, float y0, float y1, float z0, float z1, Faces faces)
        {
            // v = 1 at the roof line, so the top floor's windows sit right under the cornice and floors stack down
            k.Box(SubFacade, new Vector3(x0, y0, z0), new Vector3(x1, y1, z1), new Vector2(FacadeW, FacadeH), faces, FacadeH);
        }

        /// <summary>Low wall across one lane (jump or vault over it). Centred on x, z; base at y = 0.</summary>
        public static Mesh Parapet()
        {
            var k = new KitMesh(3);
            k.Box(SubTrim, new Vector3(-1.0f, 0, -0.2f), new Vector3(1.0f, 0.64f, 0.2f), new Vector2(3.2f, 0.64f), Faces.Sides, 0, 0.75f);
            k.Box(SubRoof, new Vector3(-1.06f, 0.64f, -0.25f), new Vector3(1.06f, 0.72f, 0.25f), 1.2f, Faces.All);
            return k.Build("Parapet");
        }

        /// <summary>
        /// A raised tiled platform beside the lanes, where a prop cluster sits: tiled top (submesh 0), plaster
        /// sides darkened at the foot (submesh 1). Centred on x, from z = 0 to length, base at y = 0.
        /// </summary>
        public static Mesh Plinth(float width, float length, float height)
        {
            var k = new KitMesh(2);
            var min = new Vector3(-width * 0.5f, 0, 0); var max = new Vector3(width * 0.5f, height, length);
            k.Box(0, min, max, 1.35f, Faces.Top);
            k.Box(1, min, max, new Vector2(3.2f, WallH), Faces.Sides, 0, 0.65f);
            k.Box(1, new Vector3(min.x - 0.03f, height, -0.03f), new Vector3(max.x + 0.03f, height + 0.05f, length + 0.03f), 1.2f, Faces.Sides);
            return k.Build("Plinth");
        }

        /// <summary>
        /// A section of wooden decking laid over the roof: boards across the run with small gaps, 4 cm thick.
        /// Centred on x, from z = 0 to length. Visual only; the floor under it is the collision.
        /// </summary>
        public static Mesh Deck(float width, float length)
        {
            var k = new KitMesh(1);
            var rng = new System.Random(77);
            for (float z = 0f; z < length - 0.1f; z += 0.31f)
            {
                float y = 0.035f + (float)rng.NextDouble() * 0.012f;  // boards sit a little unevenly
                float inset = (float)rng.NextDouble() * 0.12f;
                k.Box(0, new Vector3(-width * 0.5f + inset, 0, z), new Vector3(width * 0.5f - inset * 0.5f, y, Mathf.Min(length, z + 0.28f)), 1.1f, Faces.Top | Faces.Front | Faces.Back | Faces.Left | Faces.Right);
            }
            return k.Build("Deck");
        }

        /// <summary>A repaired patch of a different floor laid into the roof, edges darkened. Centred on x, z 0..length.</summary>
        public static Mesh FloorPatch(float width, float length, float tile)
        {
            var k = new KitMesh(1);
            k.FloorStrip(0, -width * 0.5f, width * 0.5f, 0.012f, 0, length, tile, 0.55f, 0.55f);
            return k.Build("FloorPatch");
        }

        /// <summary>A wooden plank 1 m long (scaled in z to the gap) and 1 m wide.</summary>
        public static Mesh Plank()
        {
            var k = new KitMesh(1);
            k.Box(0, new Vector3(-0.5f, -0.14f, 0), new Vector3(0.5f, 0f, 1f), 1.2f, Faces.All);
            return k.Build("Plank");
        }

        /// <summary>A decal quad (u along +x, v0..v1 up), front facing -z, base at y = 0, centred on x.</summary>
        public static Mesh DecalQuad(float width, float height, float v0, float v1)
        {
            var k = new KitMesh(1);
            float w = width * 0.5f;
            k.Quad(0, new Vector3(-w, 0, 0), new Vector3(-w, height, 0), new Vector3(w, height, 0), new Vector3(w, 0, 0),
                new Vector2(0, v0), new Vector2(0, v1), new Vector2(1, v1), new Vector2(1, v0));
            return k.Build("Decal");
        }

        /// <summary>
        /// A laundry line across the whole roof: two bamboo poles, a rope at 2.05 m and a row of colourful cloths
        /// (fabric texture strips) hanging to about 1.1 m. Submeshes: 0 cloth (double-sided, swaying), 1 poles and rope.
        /// </summary>
        public static Mesh Laundry(System.Random rng, string name)
        {
            var k = new KitMesh(2);
            const float rope = 2.05f, half = 3.5f;
            for (int s = -1; s <= 1; s += 2)
                k.Box(1, new Vector3(s * half - 0.05f, 0, -0.05f), new Vector3(s * half + 0.05f, rope + 0.25f, 0.05f), 0.5f, Faces.Sides | Faces.Top);
            k.Box(1, new Vector3(-half, rope - 0.015f, -0.015f), new Vector3(half, rope + 0.015f, 0.015f), 0.5f, Faces.Sides | Faces.Top | Faces.Bottom);

            float x = -half + 0.2f;
            while (x < half - 0.5f)
            {
                float w = 0.55f + (float)rng.NextDouble() * 0.5f;
                if (x + w > half - 0.15f) w = half - 0.15f - x;
                if (w < 0.35f) break;
                float hang = 0.78f + (float)rng.NextDouble() * 0.14f;
                int strip = rng.Next(4);
                float u0 = strip * 0.25f + 0.02f, u1 = u0 + 0.2f;
                float vTop = (float)rng.NextDouble() * 0.4f + 0.55f, vBot = vTop - 0.4f;
                // two rows so the sway bends the cloth
                float mid = rope - hang * 0.5f, bot = rope - hang;
                float sag = (float)rng.NextDouble() * 0.04f;
                k.Quad(0, new Vector3(x, mid, 0), new Vector3(x, rope - sag, 0), new Vector3(x + w, rope - sag, 0), new Vector3(x + w, mid, 0),
                    new Vector2(u0, (vTop + vBot) * 0.5f), new Vector2(u0, vTop), new Vector2(u1, vTop), new Vector2(u1, (vTop + vBot) * 0.5f), 0.5f, 0f);
                k.Quad(0, new Vector3(x, bot, 0), new Vector3(x, mid, 0), new Vector3(x + w, mid, 0), new Vector3(x + w, bot, 0),
                    new Vector2(u0, vBot), new Vector2(u0, (vTop + vBot) * 0.5f), new Vector2(u1, (vTop + vBot) * 0.5f), new Vector2(u1, vBot), 1f, 0.5f);
                x += w + 0.06f + (float)rng.NextDouble() * 0.12f;
            }
            return k.Build(name);
        }
    }
}
