using System.Collections.Generic;
using UnityEngine;

namespace Ghuri
{
    /// <summary>
    /// Small helper for flat-shaded, vertex-coloured low-poly meshes, used by Models at boot.
    /// It allocates, so keep it out of the per-frame path.
    /// </summary>
    public class MeshBuilder
    {
        readonly List<Vector3> _v = new List<Vector3>(1024);
        readonly List<Vector3> _n = new List<Vector3>(1024);
        readonly List<Color> _c = new List<Color>(1024);
        readonly List<Vector2> _uv = new List<Vector2>(1024);
        readonly List<int> _t = new List<int>(2048);

        public Matrix4x4 M = Matrix4x4.identity;

        public void Clear()
        {
            _v.Clear(); _n.Clear(); _c.Clear(); _uv.Clear(); _t.Clear();
            M = Matrix4x4.identity;
        }

        public void SetTRS(Vector3 pos, Quaternion rot, Vector3 scale) => M = Matrix4x4.TRS(pos, rot, scale);
        public void ResetMatrix() => M = Matrix4x4.identity;

        static Color Lin(Color c, float alpha)
        {
            var l = c.linear;
            l.a = alpha;
            return l;
        }

        /// <summary>Adds a flat quad; a, b, c, d go clockwise seen from the front, as Unity expects.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color ca, Color cb, Color cc, Color cd, float alpha = 0,
            Vector2? uva = null, Vector2? uvb = null, Vector2? uvc = null, Vector2? uvd = null)
        {
            a = M.MultiplyPoint3x4(a); b = M.MultiplyPoint3x4(b); c = M.MultiplyPoint3x4(c); d = M.MultiplyPoint3x4(d);
            var n = Vector3.Cross(b - a, c - a).normalized;
            int i = _v.Count;
            _v.Add(a); _v.Add(b); _v.Add(c); _v.Add(d);
            _n.Add(n); _n.Add(n); _n.Add(n); _n.Add(n);
            _c.Add(Lin(ca, alpha)); _c.Add(Lin(cb, alpha)); _c.Add(Lin(cc, alpha)); _c.Add(Lin(cd, alpha));
            _uv.Add(uva ?? new Vector2(0, 0)); _uv.Add(uvb ?? new Vector2(1, 0)); _uv.Add(uvc ?? new Vector2(1, 1)); _uv.Add(uvd ?? new Vector2(0, 1));
            _t.Add(i); _t.Add(i + 1); _t.Add(i + 2);
            _t.Add(i); _t.Add(i + 2); _t.Add(i + 3);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col, float alpha = 0)
            => Quad(a, b, c, d, col, col, col, col, alpha);

        public void Tri(Vector3 a, Vector3 b, Vector3 c, Color col, float alpha = 0)
        {
            a = M.MultiplyPoint3x4(a); b = M.MultiplyPoint3x4(b); c = M.MultiplyPoint3x4(c);
            var n = Vector3.Cross(b - a, c - a).normalized;
            int i = _v.Count;
            _v.Add(a); _v.Add(b); _v.Add(c);
            _n.Add(n); _n.Add(n); _n.Add(n);
            var l = Lin(col, alpha);
            _c.Add(l); _c.Add(l); _c.Add(l);
            _uv.Add(Vector2.zero); _uv.Add(Vector2.zero); _uv.Add(Vector2.zero);
            _t.Add(i); _t.Add(i + 1); _t.Add(i + 2);
        }

        /// <summary>Axis-aligned box. Sides fade darker towards the bottom, a cheap stand-in for ambient occlusion.</summary>
        public void Box(Vector3 min, Vector3 max, Color side, Color top, float bottomShade = 0.82f, bool skipBottom = true)
        {
            var bot = Palette.Shade(side, bottomShade);
            var x0 = min.x; var y0 = min.y; var z0 = min.z;
            var x1 = max.x; var y1 = max.y; var z1 = max.z;
            // top
            Quad(new Vector3(x0, y1, z0), new Vector3(x0, y1, z1), new Vector3(x1, y1, z1), new Vector3(x1, y1, z0), top);
            // front (-z)
            Quad(new Vector3(x0, y0, z0), new Vector3(x0, y1, z0), new Vector3(x1, y1, z0), new Vector3(x1, y0, z0), bot, side, side, bot);
            // back (+z)
            Quad(new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), new Vector3(x0, y0, z1), bot, side, side, bot);
            // left (-x)
            Quad(new Vector3(x0, y0, z1), new Vector3(x0, y1, z1), new Vector3(x0, y1, z0), new Vector3(x0, y0, z0), bot, side, side, bot);
            // right (+x)
            Quad(new Vector3(x1, y0, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z1), new Vector3(x1, y0, z1), bot, side, side, bot);
            if (!skipBottom)
                Quad(new Vector3(x0, y0, z1), new Vector3(x0, y0, z0), new Vector3(x1, y0, z0), new Vector3(x1, y0, z1), bot);
        }

        public void Box(Vector3 center, Vector3 size, Color col) => Box(center - size * 0.5f, center + size * 0.5f, col, col, 0.9f, false);

        /// <summary>Vertical prism standing in for a cylinder, flat-shaded. topRadius below 0 means same as radius.</summary>
        public void Cylinder(Vector3 baseCenter, float radius, float height, int sides, Color side, Color top, bool cap = true, float topRadius = -1)
        {
            if (topRadius < 0) topRadius = radius;
            var bot = Palette.Shade(side, 0.85f);
            for (int s = 0; s < sides; s++)
            {
                float a0 = (s / (float)sides) * Mathf.PI * 2f;
                float a1 = ((s + 1) / (float)sides) * Mathf.PI * 2f;
                var d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0));
                var d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                var p0 = baseCenter + d0 * radius;
                var p1 = baseCenter + d1 * radius;
                var q0 = baseCenter + d0 * topRadius + Vector3.up * height;
                var q1 = baseCenter + d1 * topRadius + Vector3.up * height;
                Quad(p0, q0, q1, p1, bot, side, side, bot);
                if (cap)
                    Tri(baseCenter + Vector3.up * height, q1, q0, top);
            }
        }

        /// <summary>Cone or pyramid with the given number of sides. A negative height points it down.</summary>
        public void Cone(Vector3 baseCenter, float radius, float height, int sides, Color col)
        {
            var apex = baseCenter + Vector3.up * height;
            for (int s = 0; s < sides; s++)
            {
                float a0 = (s / (float)sides) * Mathf.PI * 2f;
                float a1 = ((s + 1) / (float)sides) * Mathf.PI * 2f;
                var p0 = baseCenter + new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * radius;
                var p1 = baseCenter + new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * radius;
                Tri(apex, p1, p0, col);
            }
        }

        /// <summary>Flat two-sided kite diamond facing -z. c is where the spars cross, with 62% of h above it.</summary>
        public void Kite(Vector3 c, float w, float h, Color a, Color b)
        {
            var top = c + new Vector3(0, h * 0.62f, 0);
            var bottom = c + new Vector3(0, -h * 0.38f, 0);
            var left = c + new Vector3(-w * 0.5f, 0, 0);
            var right = c + new Vector3(w * 0.5f, 0, 0);
            // front
            Tri(top, left, c, a); Tri(top, c, right, b); Tri(c, left, bottom, b); Tri(c, bottom, right, a);
            // back
            Tri(top, c, left, a); Tri(top, right, c, b); Tri(c, bottom, left, b); Tri(c, right, bottom, a);
        }

        /// <param name="readable">keep the CPU copy; particle systems need it to draw a mesh</param>
        public Mesh ToMesh(string name, bool readable = false)
        {
            var m = new Mesh { name = name };
            if (_v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(_v);
            m.SetNormals(_n);
            m.SetColors(_c);
            m.SetUVs(0, _uv);
            m.SetTriangles(_t, 0);
            m.RecalculateBounds();
            m.UploadMeshData(!readable);
            return m;
        }

        public Mesh BuildAndClear(string name, bool readable = false)
        {
            var m = ToMesh(name, readable);
            Clear();
            return m;
        }
    }
}
