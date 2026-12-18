// GHURI backdrop prep. Paints the birds out of the skyline painting and makes its two side strips tile,
// so the game can scroll the left side left and the right side right while the centre (sun, mosque,
// minaret) holds still. Driven by make-backdrop.ps1.
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

public static class BackdropTool
{
    static int W, H;
    static float[] R, G, B;

    static void Load(string path)
    {
        using (var bmp = new Bitmap(path))
        {
            W = bmp.Width; H = bmp.Height;
            R = new float[W * H]; G = new float[W * H]; B = new float[W * H];
            var d = bmp.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
            var row = new byte[d.Stride];
            for (int y = 0; y < H; y++)
            {
                Marshal.Copy(d.Scan0 + y * d.Stride, row, 0, d.Stride);
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    B[i] = row[x * 3]; G[i] = row[x * 3 + 1]; R[i] = row[x * 3 + 2];
                }
            }
            bmp.UnlockBits(d);
        }
    }

    static void Save(string path)
    {
        using (var bmp = new Bitmap(W, H, PixelFormat.Format24bppRgb))
        {
            var d = bmp.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
            var row = new byte[d.Stride];
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    row[x * 3] = Clamp(B[i]); row[x * 3 + 1] = Clamp(G[i]); row[x * 3 + 2] = Clamp(R[i]);
                }
                Marshal.Copy(row, 0, d.Scan0 + y * d.Stride, d.Stride);
            }
            bmp.UnlockBits(d);
            if (path.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase))
            {
                var enc = Array.Find(ImageCodecInfo.GetImageEncoders(), e => e.MimeType == "image/jpeg");
                var ps = new EncoderParameters(1);
                ps.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 96L);
                bmp.Save(path, enc, ps);
            }
            else bmp.Save(path, ImageFormat.Png);
        }
    }

    static byte Clamp(float v) { return (byte)Math.Max(0, Math.Min(255, (int)Math.Round(v))); }
    static float Lum(int i) { return R[i] * 0.3f + G[i] * 0.59f + B[i] * 0.11f; }

    // ---------------------------------------------------------------- bird removal

    /// Picks out small shapes in the box (the birds) wherever a pixel differs from a local blur by more
    /// than the threshold, then fills them in by diffusing the surrounding sky. Returns how many pixels it masked.
    public static int RemoveSpecks(int x0, int y0, int x1, int y1, float threshold)
    {
        int bw = x1 - x0, bh = y1 - y0;
        var mask = new bool[bw * bh];
        const int rad = 9;
        int count = 0;
        for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++)
            {
                float sr = 0, sg = 0, sb = 0; int n = 0;
                for (int dy = -rad; dy <= rad; dy += 3)
                    for (int dx = -rad; dx <= rad; dx += 3)
                    {
                        int xx = Math.Max(0, Math.Min(W - 1, x + dx)), yy = Math.Max(0, Math.Min(H - 1, y + dy));
                        int j = yy * W + xx; sr += R[j]; sg += G[j]; sb += B[j]; n++;
                    }
                int i = y * W + x;
                float d = Math.Abs(R[i] - sr / n) + Math.Abs(G[i] - sg / n) + Math.Abs(B[i] - sb / n);
                if (d > threshold) { mask[(y - y0) * bw + (x - x0)] = true; }
            }
        // grow the mask a few pixels so anti-aliased edges and soft shadows go as well
        for (int pass = 0; pass < 3; pass++)
        {
            var m2 = (bool[])mask.Clone();
            for (int y = 1; y < bh - 1; y++)
                for (int x = 1; x < bw - 1; x++)
                    if (mask[y * bw + x])
                    { m2[y * bw + x - 1] = m2[y * bw + x + 1] = m2[(y - 1) * bw + x] = m2[(y + 1) * bw + x] = true; }
            mask = m2;
        }
        // leave the box border alone, the fill uses it as its fixed boundary
        for (int y = 0; y < bh; y++) for (int x = 0; x < bw; x++)
            if (x == 0 || y == 0 || x == bw - 1 || y == bh - 1) mask[y * bw + x] = false;
        foreach (var m in mask) if (m) count++;

        // Laplace fill: repeatedly set each hole pixel to the mean of its four neighbours until it settles
        for (int it = 0; it < 900; it++)
        {
            for (int y = 1; y < bh - 1; y++)
                for (int x = 1; x < bw - 1; x++)
                {
                    if (!mask[y * bw + x]) continue;
                    int i = (y + y0) * W + (x + x0);
                    R[i] = (R[i - 1] + R[i + 1] + R[i - W] + R[i + W]) * 0.25f;
                    G[i] = (G[i - 1] + G[i + 1] + G[i - W] + G[i + W]) * 0.25f;
                    B[i] = (B[i - 1] + B[i + 1] + B[i - W] + B[i + W]) * 0.25f;
                }
        }
        // a little grain, otherwise the filled patch looks too clean next to the painted sky
        var rng = new Random(x0 * 31 + y0);
        for (int y = 1; y < bh - 1; y++)
            for (int x = 1; x < bw - 1; x++)
                if (mask[y * bw + x])
                {
                    int i = (y + y0) * W + (x + x0);
                    float g = (float)(rng.NextDouble() - 0.5) * 2.5f;
                    R[i] += g; G[i] += g; B[i] += g;
                }
        return count;
    }

    // ---------------------------------------------------------------- tiling side strips

    /// Rewrites columns [dst, dst + o) as a blend from A, the columns at srcA that naturally continue the
    /// strip's other end, into B, the columns at srcB. The cut follows a minimum-error seam so buildings get
    /// split along their edges, and in plain sky rows it widens into a soft crossfade.
    static void Quilt(int dst, int srcA, int srcB, int o)
    {
        var aR = new float[H * o]; var aG = new float[H * o]; var aB = new float[H * o];
        var bR = new float[H * o]; var bG = new float[H * o]; var bB = new float[H * o];
        for (int y = 0; y < H; y++) for (int x = 0; x < o; x++)
        {
            int s = y * W + srcA + x, k = y * o + x; aR[k] = R[s]; aG[k] = G[s]; aB[k] = B[s];
            s = y * W + srcB + x; bR[k] = R[s]; bG[k] = G[s]; bB[k] = B[s];
        }

        // squared colour difference between A and B
        var e = new float[H * o];
        for (int y = 0; y < H; y++) for (int x = 0; x < o; x++)
        {
            int k = y * o + x;
            float dr = aR[k] - bR[k], dg = aG[k] - bG[k], db = aB[k] - bB[k];
            e[k] = dr * dr + dg * dg + db * db;
        }
        // how much detail each row has, smoothed over 21 rows; sky rows come out low
        var busy = new float[H];
        for (int y = 0; y < H; y++)
        {
            float s = 0;
            for (int x = 1; x < o; x++)
            {
                int k = y * o + x;
                s += Math.Abs((bR[k] - bR[k - 1]) * 0.3f + (bG[k] - bG[k - 1]) * 0.59f + (bB[k] - bB[k - 1]) * 0.11f) + Math.Abs((aR[k] - aR[k - 1]) * 0.3f + (aG[k] - aG[k - 1]) * 0.59f + (aB[k] - aB[k - 1]) * 0.11f);
            }
            busy[y] = s / (2 * (o - 1));
        }
        var busyS = new float[H];
        for (int y = 0; y < H; y++)
        {
            float s = 0; int n = 0;
            for (int d = -10; d <= 10; d++) { int yy = y + d; if (yy < 0 || yy >= H) continue; s += busy[yy]; n++; }
            busyS[y] = s / n;
        }

        // dynamic-programming seam top to bottom, kept a few pixels clear of the overlap edges
        int lo = 4, hi = o - 5;
        var cost = new float[H * o]; var from = new int[H * o];
        for (int x = 0; x < o; x++) cost[x] = (x < lo || x > hi) ? 1e12f : e[x];
        for (int y = 1; y < H; y++)
            for (int x = 0; x < o; x++)
            {
                float best = float.MaxValue; int bi = x;
                for (int d = -1; d <= 1; d++)
                {
                    int px = x + d; if (px < 0 || px >= o) continue;
                    float c = cost[(y - 1) * o + px];
                    if (c < best) { best = c; bi = px; }
                }
                cost[y * o + x] = best + ((x < lo || x > hi) ? 1e12f : e[y * o + x]);
                from[y * o + x] = bi;
            }
        var seam = new int[H];
        { float best = float.MaxValue; for (int x = 0; x < o; x++) if (cost[(H - 1) * o + x] < best) { best = cost[(H - 1) * o + x]; seam[H - 1] = x; } }
        for (int y = H - 1; y > 0; y--) seam[y - 1] = from[y * o + seam[y]];

        for (int y = 0; y < H; y++)
        {
            // smooth rows get a wide crossfade centred in the overlap, busy rows a tight cut along the seam
            float smooth = Math.Max(0f, Math.Min(1f, (6f - busyS[y]) / 4f));
            float c = seam[y] + (o * 0.5f - seam[y]) * smooth;
            float f = 2.5f + (o * 0.5f - 2.5f) * smooth;
            for (int x = 0; x < o; x++)
            {
                float t = (x - (c - f)) / (2f * f);
                t = Math.Max(0f, Math.Min(1f, t));
                t = t * t * (3f - 2f * t);
                if (x == 0) t = 0f; if (x == o - 1) t = 1f;
                int j = y * W + dst + x, k = y * o + x;
                R[j] = aR[k] + (bR[k] - aR[k]) * t;
                G[j] = aG[k] + (bG[k] - aG[k]) * t;
                B[j] = aB[k] + (bB[k] - aB[k]) * t;
            }
        }
    }

    /// The left strip tiles over [0, splitL - o) and the right over [splitR + o, W). Columns between a split
    /// and its strip are left as painted, since that's where the shader crossfades the still centre into the moving sides.
    public static string Run(string src, string dst, float splitL, float splitR, int o, string boxes)
    {
        Load(src);
        string log = "";
        foreach (var bx in boxes.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var p = Array.ConvertAll(bx.Split(','), s => int.Parse(s.Trim()));
            log += "specks " + bx + " -> " + RemoveSpecks(p[0], p[1], p[2], p[3], p[4]) + " px\n";
        }
        int sl = (int)Math.Round(splitL * W), sr = (int)Math.Round(splitR * W);
        int bL = sl - o;          // left strip end
        int aR = sr + o;          // right strip start
        Quilt(0, bL, 0, o);            // left: the first columns pick up where column bL-1 leaves off, then become themselves
        Quilt(W - o, W - o, aR - o, o);  // right: the last columns start as themselves and end leading into column aR
        Save(dst);
        log += "W=" + W + " H=" + H + " splitL=" + sl + " splitR=" + sr + " stripLEnd=" + bL + " stripRStart=" + aR;
        return log;
    }
}
