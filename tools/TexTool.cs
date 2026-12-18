// GHURI texture tool, driven by tools/make-textures.ps1.
//   tile    makes a generated texture tile by crossfading its borders with a half-offset copy
//   normal  tangent-space normal map from the albedo's luminance, blurred as a height field then Sobel
//   decal   cuts a decal painted on black out of its background, alpha taken from brightness
//   grime   paints the procedural rooftop grime atlas
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

public static class TexTool
{
    static float[] Load(string path, out int w, out int h, int size) { return Load(path, out w, out h, size, 0f); }

    /// <summary>Loads and resizes to size x size. crop trims that fraction off every edge first, for generated images that come with a frame.</summary>
    static float[] Load(string path, out int w, out int h, int size, float crop)
    {
        using (var src = new Bitmap(path))
        using (var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb))
        {
            using (var g = Graphics.FromImage(bmp))
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                int cx = (int)(src.Width * crop), cy = (int)(src.Height * crop);
                g.DrawImage(src, new Rectangle(0, 0, size, size), new Rectangle(cx, cy, src.Width - 2 * cx, src.Height - 2 * cy), GraphicsUnit.Pixel);
            }
            w = size; h = size;
            var data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            var bytes = new byte[w * h * 4];
            Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
            bmp.UnlockBits(data);
            var f = new float[w * h * 4];
            for (int i = 0; i < bytes.Length; i++) f[i] = bytes[i] / 255f; // BGRA
            return f;
        }
    }

    static void Save(string path, float[] f, int w, int h)
    {
        var bytes = new byte[w * h * 4];
        for (int i = 0; i < bytes.Length; i++) bytes[i] = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(f[i] * 255f)));
        using (var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb))
        {
            var data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            Marshal.Copy(bytes, 0, data.Scan0, bytes.Length);
            bmp.UnlockBits(data);
            bmp.Save(path, ImageFormat.Png);
        }
    }

    static float Smooth(float t) { t = Math.Max(0, Math.Min(1, t)); return t * t * (3 - 2 * t); }

    /// <summary>Makes the texture tile, both ways or horizontally only, by crossfading the borders into a copy shifted by half its size.</summary>
    public static void Tile(string src, string dst, int size, float border, bool vertical, float crop)
    {
        int w, h;
        var a = Load(src, out w, out h, size, crop);
        var o = new float[a.Length];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float wx = Smooth(Math.Min(x, w - 1 - x) / (border * w));
                float wy = vertical ? Smooth(Math.Min(y, h - 1 - y) / (border * h)) : 1f;
                float k = wx * wy;
                int sx = (x + w / 2) % w, sy = vertical ? (y + h / 2) % h : y;
                int i = (y * w + x) * 4, j = (sy * w + sx) * 4;
                for (int c = 0; c < 3; c++) o[i + c] = a[i + c] * k + a[j + c] * (1 - k);
                o[i + 3] = 1f;
            }
        Save(dst, o, w, h);
    }

    /// <summary>Normal map from luminance; strength sets how deep cracks and grout look. Sampling wraps so the result still tiles.</summary>
    public static void Normal(string src, string dst, int size, float strength, int blur)
    {
        int w, h;
        var a = Load(src, out w, out h, size);
        var hgt = new float[w * h];
        for (int i = 0; i < w * h; i++) hgt[i] = a[i * 4 + 2] * 0.3f + a[i * 4 + 1] * 0.59f + a[i * 4] * 0.11f;
        // two passes of a wrapped, separable box blur so relief follows shapes rather than pixel noise
        var tmp = new float[w * h];
        for (int pass = 0; pass < 2; pass++)
        {
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float s = 0;
                    for (int k = -blur; k <= blur; k++) s += hgt[y * w + ((x + k + w) % w)];
                    tmp[y * w + x] = s / (2 * blur + 1);
                }
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float s = 0;
                    for (int k = -blur; k <= blur; k++) s += tmp[((y + k + h) % h) * w + x];
                    hgt[y * w + x] = s / (2 * blur + 1);
                }
        }
        var o = new float[w * h * 4];
        Func<int, int, float> H = (x, y) => hgt[((y + h) % h) * w + ((x + w) % w)];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = (H(x + 1, y - 1) + 2 * H(x + 1, y) + H(x + 1, y + 1)) - (H(x - 1, y - 1) + 2 * H(x - 1, y) + H(x - 1, y + 1));
                float dy = (H(x - 1, y + 1) + 2 * H(x, y + 1) + H(x + 1, y + 1)) - (H(x - 1, y - 1) + 2 * H(x, y - 1) + H(x + 1, y - 1));
                // image rows run downwards but texture v runs up, hence the sign on dy
                float nx = -dx * strength, ny = dy * strength, nz = 1f;
                float len = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
                nx /= len; ny /= len; nz /= len;
                int i = (y * w + x) * 4;
                o[i + 2] = nx * 0.5f + 0.5f; // R
                o[i + 1] = ny * 0.5f + 0.5f; // G
                o[i + 0] = nz * 0.5f + 0.5f; // B
                o[i + 3] = 1f;
            }
        Save(dst, o, w, h);
    }

    // ------------------------------------------------------------------ grime atlas

    static float Hash(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / 16777215f;
        }
    }

    static float VNoise(float x, float y, int seed)
    {
        int xi = (int)Math.Floor(x), yi = (int)Math.Floor(y);
        float fx = x - xi, fy = y - yi;
        float u = fx * fx * (3 - 2 * fx), v = fy * fy * (3 - 2 * fy);
        float a = Hash(xi, yi, seed), b = Hash(xi + 1, yi, seed), c = Hash(xi, yi + 1, seed), d = Hash(xi + 1, yi + 1, seed);
        return (a + (b - a) * u) + ((c + (d - c) * u) - (a + (b - a) * u)) * v;
    }

    static float Fbm(float x, float y, int seed, int oct)
    {
        float s = 0, amp = 0.5f, norm = 0;
        for (int o = 0; o < oct; o++) { s += VNoise(x, y, seed + o * 17) * amp; norm += amp; x *= 2.03f; y *= 2.03f; amp *= 0.5f; }
        return s / norm;
    }

    /// <summary>Sparse round dots on a jittered grid, returned as 0..1 coverage. keep is the fraction of cells left empty.</summary>
    static float Dot(float x, float y, float freq, int seed, float keep)
    {
        float gx = x * freq, gy = y * freq;
        int ix = (int)Math.Floor(gx), iy = (int)Math.Floor(gy);
        if (Hash(ix, iy, seed) < keep) return 0f;
        float ox = 0.3f + 0.4f * Hash(ix, iy, seed + 1), oy = 0.3f + 0.4f * Hash(ix, iy, seed + 2);
        float rad = 0.18f + 0.17f * Hash(ix, iy, seed + 3);
        float d = (float)Math.Sqrt((gx - ix - ox) * (gx - ix - ox) + (gy - iy - oy) * (gy - iy - oy));
        return 1f - SStep(rad * 0.6f, rad, d);
    }

    static float Lerp(float a, float b, float t) { return a + (b - a) * t; }
    static float SStep(float a, float b, float x) { return Smooth((x - a) / (b - a)); }

    /// <summary>
    /// Paints the 2x2 rooftop grime atlas with soft alpha. Bottom left is a moss clump, bottom right a damp
    /// stain with a tide mark, top left a dirt and soot smear, and top right an algae band for wall bases
    /// that is darkest along the top edge of the atlas.
    /// </summary>
    public static void Grime(string dst, int size)
    {
        int w = size, h = size, cs = size / 2;
        var o = new float[w * h * 4];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                // cell index and 0..1 coords inside the cell, with ly running up like texture v
                int cx = x / cs, cyImg = y / cs;
                float lx = (x % cs + 0.5f) / cs, ly = 1f - (y % cs + 0.5f) / cs;
                bool top = cyImg == 0;
                float r = (float)Math.Sqrt((lx - 0.5f) * (lx - 0.5f) + (ly - 0.5f) * (ly - 0.5f));
                float R = 0, G = 0, B = 0, A = 0;
                if (!top && cx == 0)
                {
                    // moss: domain-warped fbm for a clumpy outline, fine speckle, stray tufts round the edge
                    float wx = Fbm(lx * 3f, ly * 3f, 11, 3), wy = Fbm(lx * 3f + 5f, ly * 3f, 12, 3);
                    float m = Fbm(lx * 4f + wx * 1.6f, ly * 4f + wy * 1.6f, 13, 5);
                    float body = m * 1.1f + (1f - SStep(0.12f, 0.47f, r)) * 0.75f - 0.92f;
                    float fine = Fbm(lx * 40f, ly * 40f, 14, 3);
                    A = SStep(0f, 0.16f, body) * (0.55f + 0.45f * fine);
                    if (body > -0.2f && body < 0.02f) A = Math.Max(A, Dot(lx, ly, 110f, 15, 0.955f) * 0.8f);
                    float g = Fbm(lx * 16f, ly * 16f, 16, 4);
                    R = Lerp(0.13f, 0.38f, g); G = Lerp(0.19f, 0.47f, g); B = Lerp(0.06f, 0.12f, g);
                    if (fine > 0.68f) { R += 0.12f; G += 0.1f; }
                    A = Math.Min(0.96f, A) * (1f - SStep(0.44f, 0.5f, r));
                }
                else if (!top && cx == 1)
                {
                    // damp stain: a soft dark blotch with a darker tide mark at its edge
                    float m = Fbm(lx * 2.5f, ly * 2.5f, 21, 5);
                    float v = m * 0.75f + (1f - SStep(0.05f, 0.47f, r)) * 0.8f - 0.68f;
                    float inside = SStep(0f, 0.3f, v);
                    float rim = (float)Math.Exp(-Math.Pow((v - 0.015f) / 0.035f, 2));
                    float mott = Fbm(lx * 14f, ly * 14f, 22, 3);
                    A = inside * (0.55f + 0.3f * mott) + rim * 0.45f * (0.6f + 0.4f * mott);
                    float k = Math.Min(1f, rim);
                    R = Lerp(0.16f, 0.1f, k); G = Lerp(0.14f, 0.08f, k); B = Lerp(0.11f, 0.06f, k);
                    A *= 1f - SStep(0.45f, 0.5f, r);
                }
                else if (top && cx == 0)
                {
                    // dirt and soot, stretched vertically to look rain-streaked, with some grit
                    float m = Fbm(lx * 3f, ly * 9f, 31, 5);
                    float v = m * 1.0f + (1f - SStep(0.1f, 0.47f, r)) * 0.7f - 0.85f;
                    A = SStep(0f, 0.3f, v) * 0.75f;
                    float soot = Fbm(lx * 6f, ly * 6f, 32, 3);
                    R = Lerp(0.3f, 0.1f, soot); G = Lerp(0.24f, 0.09f, soot); B = Lerp(0.17f, 0.08f, soot);
                    float grit = v > -0.15f ? Dot(lx, ly, 150f, 33, 0.965f) : 0f;
                    if (grit > 0f) { A = Math.Max(A, 0.7f * grit); R = Lerp(R, 0.12f, grit); G = Lerp(G, 0.1f, grit); B = Lerp(B, 0.08f, grit); }
                    A *= 1f - SStep(0.44f, 0.5f, r);
                }
                else
                {
                    // algae band, darkest where it meets the wall at the top edge and creeping out in drips
                    float reach = 0.35f + 0.4f * Fbm(lx * 5f, 0.5f, 41, 4);
                    float drip = Fbm(lx * 28f, ly * 2f, 42, 3);
                    reach += (drip > 0.62f ? (drip - 0.62f) * 1.6f : 0f);
                    float d = 1f - ly;                 // distance from the wall edge
                    float band = 1f - SStep(reach * 0.35f, reach, d);
                    float mott = Fbm(lx * 18f, ly * 18f, 43, 4);
                    A = band * (0.65f + 0.35f * mott);
                    A = Math.Min(0.92f, A) * SStep(0f, 0.12f, lx) * SStep(0f, 0.12f, 1f - lx) * SStep(0f, 0.02f, ly);
                    float g = Fbm(lx * 9f, ly * 9f, 44, 3);
                    float k = 1f - SStep(0f, 0.5f, d);
                    R = Lerp(0.2f, 0.07f, k) + g * 0.05f; G = Lerp(0.26f, 0.1f, k) + g * 0.07f; B = Lerp(0.09f, 0.05f, k);
                }
                int i = (y * w + x) * 4;
                o[i + 2] = R; o[i + 1] = G; o[i] = B; o[i + 3] = Math.Max(0f, Math.Min(1f, A));
                // solid white patch in the unused bottom-right corner, sampled by the crisp lane seams (GrimeMesh.Solid)
                if (x >= w - 24 && y >= h - 24) { o[i] = o[i + 1] = o[i + 2] = 1f; o[i + 3] = 1f; }
            }
        Save(dst, o, w, h);
    }

    /// <summary>Cuts a decal painted on black: alpha comes from brightness, and edge colour is brightened back up so it doesn't fringe grey.</summary>
    public static void Decal(string src, string dst, int size, float lo, float hi)
    {
        int w, h;
        var a = Load(src, out w, out h, size);
        for (int i = 0; i < w * h; i++)
        {
            int p = i * 4;
            float m = Math.Max(a[p], Math.Max(a[p + 1], a[p + 2]));
            float al = Smooth((m - lo) / (hi - lo));
            float boost = m > 0.01f ? Math.Min(1f / Math.Max(m, 0.35f), 2.5f) * Math.Min(1f, m * 3f) : 0f;
            // lift the semi-transparent edge pixels towards full colour, leave solid ones as painted
            for (int c = 0; c < 3; c++) a[p + c] = al < 0.98f ? Math.Min(1f, a[p + c] * Math.Max(1f, boost)) : a[p + c];
            a[p + 3] = al;
        }
        Save(dst, a, w, h);
    }
}
