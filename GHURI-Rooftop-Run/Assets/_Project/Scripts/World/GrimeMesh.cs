using System.Collections.Generic;
using UnityEngine;

namespace Ghuri
{
    /// <summary>
    /// The grime layer laid over a rooftop floor: one mesh of soft transparent quads cut from the grime atlas
    /// (moss, damp stains with tide marks, dirt and soot, algae bands along the wall bases). It breaks up large
    /// even areas of floor texture at one draw call per roof. Several variants are built at start; each roof
    /// picks one and may turn it round, so no two neighbouring roofs weather the same way.
    /// </summary>
    public static class GrimeMesh
    {
        // atlas cells (u0, v0); each cell is 0.5 x 0.5
        static readonly Vector2 Moss = new Vector2(0f, 0f), Stain = new Vector2(0.5f, 0f),
                                Dirt = new Vector2(0f, 0.5f), Band = new Vector2(0.5f, 0.5f);

        /// <param name="inner">|x| of the inner wall faces</param>
        /// <param name="length">roof length along z (mesh spans z = 0..length)</param>
        /// <param name="laneW">lane spacing: worn paths run down the lane centres, seam lines between lanes</param>
        public static Mesh Build(int seed, float inner, float length, float laneW)
        {
            var rng = new System.Random(seed);
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var col = new List<Color>();
            var tri = new List<int>();
            float y = 0.018f;
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            // algae bands along the wall bases, broken into runs with gaps
            for (int side = -1; side <= 1; side += 2)
            {
                float z = R(-0.5f, 2.5f);
                while (z < length - 1.5f)
                {
                    float len = Mathf.Min(R(2.4f, 5.5f), length - 0.3f - z);
                    if (len > 1.4f && rng.NextDouble() < 0.8)
                    {
                        float w = R(0.7f, 1.5f);
                        float x0 = side * inner, x1 = side * (inner - w);
                        // v = 1 is the dark edge, against the wall
                        var a = new Vector3(x0, y, z); var b = new Vector3(x0, y, z + len);
                        var c = new Vector3(x1, y, z + len); var d = new Vector3(x1, y, z);
                        Quad(v, uv, col, tri, side < 0 ? new[] { a, b, c, d } : new[] { d, c, b, a },
                            side < 0 ? new[] { UV(Band, 0, 1), UV(Band, 1, 1), UV(Band, 1, 0), UV(Band, 0, 0) }
                                     : new[] { UV(Band, 0, 0), UV(Band, 1, 0), UV(Band, 1, 1), UV(Band, 0, 1) },
                            Tint(rng, 0.75f, 1f));
                    }
                    z += len + R(0.6f, 3.5f);
                }
                y += 0.0008f;
            }

            // lane cues: a foot-worn path down the middle of each lane, broken into runs, and a thin seam
            // between lanes, so you can read which lane you are in and where the next obstacle sits
            for (int lane = -1; lane <= 1; lane++)
            {
                float z = R(0f, 1.2f);
                while (z < length - 1f)
                {
                    float len = Mathf.Min(R(3.5f, 7.5f), length - 0.2f - z);
                    if (len > 1f)
                        Strip(v, uv, col, tri, Dirt, lane * laneW + R(-0.06f, 0.06f), z, R(0.75f, 0.95f), len, y,
                            new Color(0.62f, 0.55f, 0.48f, R(0.6f, 0.75f)));
                    z += len + R(0.25f, 1.0f);
                }
                y += 0.0008f;
            }
            for (int side = -1; side <= 1; side += 2)
            {
                float z = R(0f, 0.5f);
                while (z < length - 0.5f)
                {
                    // a tile seam: a dark grout line with a sun-caught lip beside it, in long runs
                    float len = Mathf.Min(R(5f, 11f), length - 0.1f - z);
                    if (len > 0.6f)
                    {
                        float sx = side * laneW * 0.5f;
                        Solid(v, uv, col, tri, sx, z, 0.06f, len, y, new Color(0.22f, 0.17f, 0.15f, R(0.5f, 0.62f)));
                        Solid(v, uv, col, tri, sx + 0.055f, z, 0.04f, len, y + 0.0004f, new Color(1f, 0.92f, 0.8f, 0.16f));
                    }
                    z += len + R(0.08f, 0.3f);
                }
                y += 0.0008f;
            }

            // big damp stains and dirt smears anywhere, including the running lanes
            int stains = 4 + rng.Next(3), dirts = 3 + rng.Next(3), moss = 9 + rng.Next(6);
            for (int i = 0; i < stains; i++)
            {
                float s = R(2.6f, 5.4f);
                // spread along the roof so every stretch of floor gets some
                float zc = (i + (float)rng.NextDouble()) / stains * length;
                Patch(v, uv, col, tri, rng, Stain, R(-inner + 1f, inner - 1f), Mathf.Clamp(zc, s * 0.5f, length - s * 0.5f), s, s * R(0.7f, 1.2f), y, Tint(rng, 0.8f, 1f));
                y += 0.0008f;
            }
            for (int i = 0; i < dirts; i++)
            {
                float s = R(1.4f, 3.2f);
                Patch(v, uv, col, tri, rng, Dirt, R(-inner + 0.8f, inner - 0.8f), Mathf.Clamp(R(0, length), s * 0.5f, length - s * 0.5f), s * R(1f, 1.6f), s, y, Tint(rng, 0.75f, 1f));
                y += 0.0008f;
            }
            // moss grows in the damp: mostly near the walls and in the corners, some out on the open floor,
            // each clump trailing a few small tufts so it spreads instead of sitting as one stamp
            for (int i = 0; i < moss; i++)
            {
                float s = R(0.9f, 2.6f);
                int side = rng.NextDouble() < 0.5 ? -1 : 1;
                float x = rng.NextDouble() < 0.7 ? side * (inner - R(0.3f, 1.4f)) : R(-inner + 1f, inner - 1f);
                // spread along the roof by index so the clumps never bunch at one end
                float z = Mathf.Clamp((i + R(0.1f, 0.9f)) * length / moss, s * 0.5f, length - s * 0.5f);
                Patch(v, uv, col, tri, rng, Moss, x, z, s, s * R(0.8f, 1.25f), y, Tint(rng, 0.85f, 1f));
                y += 0.0008f;
                int tufts = 2 + rng.Next(3);
                for (int k = 0; k < tufts; k++)
                {
                    float t = s * R(0.25f, 0.5f);
                    float tx = Mathf.Clamp(x + R(-s, s), -inner + t * 0.5f, inner - t * 0.5f);
                    float tz = Mathf.Clamp(z + R(-s * 1.2f, s * 1.2f), t * 0.5f, length - t * 0.5f);
                    Patch(v, uv, col, tri, rng, Moss, tx, tz, t, t * R(0.8f, 1.25f), y, Tint(rng, 0.75f, 1f));
                    y += 0.0008f;
                }
            }

            var m = new Mesh { name = "Grime" + seed };
            m.SetVertices(v);
            m.SetUVs(0, uv);
            m.SetColors(col);
            m.SetTriangles(tri, 0);
            var n = new Vector3[v.Count];
            for (int i = 0; i < n.Length; i++) n[i] = Vector3.up;
            m.normals = n;
            m.RecalculateBounds();
            m.UploadMeshData(true);
            return m;
        }

        static Vector2 UV(Vector2 cell, float u, float v) => new Vector2(cell.x + 0.004f + u * 0.492f, cell.y + 0.004f + v * 0.492f);

        static Color Tint(System.Random rng, float aMin, float aMax)
        {
            float k = 0.9f + (float)rng.NextDouble() * 0.2f;
            return new Color(k, k * (0.97f + (float)rng.NextDouble() * 0.06f), k * 0.97f, aMin + (float)rng.NextDouble() * (aMax - aMin));
        }

        static void Patch(List<Vector3> v, List<Vector2> uv, List<Color> col, List<int> tri, System.Random rng,
            Vector2 cell, float x, float z, float sx, float sz, float y, Color c)
        {
            float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
            var ax = new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)) * (sx * 0.5f);
            var az = new Vector3(-Mathf.Sin(ang), 0, Mathf.Cos(ang)) * (sz * 0.5f);
            var o = new Vector3(x, y, z);
            bool flip = rng.NextDouble() < 0.5;   // mirror the art (u), keep the quad facing up
            float u0 = flip ? 1f : 0f, u1 = flip ? 0f : 1f;
            Quad(v, uv, col, tri, new[] { o - ax - az, o - ax + az, o + ax + az, o + ax - az },
                new[] { UV(cell, u0, 0), UV(cell, u0, 1), UV(cell, u1, 1), UV(cell, u1, 0) }, c);
        }

        /// <summary>A strip along z, centred on x, from z to z + len.</summary>
        /// <summary>A line sampled from the solid patch in the atlas corner (no texture breakup).</summary>
        static void Solid(List<Vector3> v, List<Vector2> uv, List<Color> col, List<int> tri, float x, float z, float w, float len, float y, Color c)
        {
            float h = w * 0.5f;
            var s = new Vector2(0.988f, 0.012f);
            Quad(v, uv, col, tri, new[] { new Vector3(x - h, y, z), new Vector3(x - h, y, z + len), new Vector3(x + h, y, z + len), new Vector3(x + h, y, z) },
                new[] { s, s, s, s }, c);
        }

        static void Strip(List<Vector3> v, List<Vector2> uv, List<Color> col, List<int> tri, Vector2 cell, float x, float z, float w, float len, float y, Color c)
        {
            float h = w * 0.5f;
            Quad(v, uv, col, tri, new[] { new Vector3(x - h, y, z), new Vector3(x - h, y, z + len), new Vector3(x + h, y, z + len), new Vector3(x + h, y, z) },
                new[] { UV(cell, 0.3f, 0), UV(cell, 0.3f, 1), UV(cell, 0.7f, 1), UV(cell, 0.7f, 0) }, c);
        }

        /// <summary>Corners in order so the face points up (clockwise seen from above).</summary>
        static void Quad(List<Vector3> v, List<Vector2> uv, List<Color> col, List<int> tri, Vector3[] p, Vector2[] t, Color c)
        {
            int b = v.Count;
            for (int i = 0; i < 4; i++) { v.Add(p[i]); uv.Add(t[i]); col.Add(c); }
            // make sure the triangle winding faces +y whatever order the corners came in
            var nrm = Vector3.Cross(p[1] - p[0], p[2] - p[0]);
            if (nrm.y > 0f) { tri.Add(b); tri.Add(b + 1); tri.Add(b + 2); tri.Add(b); tri.Add(b + 2); tri.Add(b + 3); }
            else { tri.Add(b); tri.Add(b + 2); tri.Add(b + 1); tri.Add(b); tri.Add(b + 3); tri.Add(b + 2); }
        }
    }
}
