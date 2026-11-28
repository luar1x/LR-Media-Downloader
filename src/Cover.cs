using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace LRMediaDownloader
{
    static class Cover
    {
        const int Tol = 18;
        static readonly double[] Shapes = { 1.0, 4 / 3.0, 3 / 4.0, 16 / 9.0, 9 / 16.0, 4 / 5.0, 5 / 4.0, 3 / 2.0, 2 / 3.0 };

        public static Rectangle Find(Bitmap bmp)
        {
            int w = bmp.Width, h = bmp.Height;
            if (w < 64 || h < 64) return Rectangle.Empty;
            int stride;
            var px = Pixels(bmp, out stride);
            var img = new Img { px = px, stride = stride };

            int y0 = 0, ch = h, x0 = 0, cw = w;
            var full = new Rectangle(0, 0, w, h);
            int t = Run(img, full, 2), b = Run(img, full, 3);
            bool letter = Math.Min(t, b) >= h * 0.06 && Math.Abs(t - b) <= h * 0.02 + 2 && Sharp(img, full, 2, t, 3, b);
            if (letter) { int m = (t + b) / 2; y0 = m; ch = h - 2 * m; }
            var mid = new Rectangle(0, y0, w, ch);
            int l = Run(img, mid, 0), r = Run(img, mid, 1);
            bool pillar = Math.Min(l, r) >= w * 0.06 && Math.Abs(l - r) <= w * 0.02 + 2 && Sharp(img, mid, 0, l, 1, r);
            if (pillar) { int m = (l + r) / 2; x0 = m; cw = w - 2 * m; }

            if (!pillar && w > ch * 1.15)
            {
                int s0, s1;
                if (Seams(img, w, y0, ch, out s0, out s1)) { pillar = true; x0 = s0; cw = s1 - s0; }
            }
            if (!letter && !pillar) return Rectangle.Empty;

            int have = pillar ? cw : ch, room = pillar ? w : h, best = -1;
            foreach (var k in Shapes)
            {
                int want = (int)Math.Round(pillar ? ch * k : cw / k);
                if (want > room) continue;
                bool near = Math.Abs(have - want) <= Math.Max(3, want * 0.03) || (!pillar && want > have && want - have <= want * 0.08);
                if (near && (best < 0 || Math.Abs(have - want) < Math.Abs(have - best))) best = want;
            }
            if (best > 0)
            {
                if (pillar) { cw = best; x0 = (w - cw) / 2; }
                else { ch = best; y0 = (h - ch) / 2; }
            }
            else if (!pillar) return Rectangle.Empty;
            if (cw < w * 0.2 || ch < h * 0.2) return Rectangle.Empty;
            return new Rectangle(x0, y0, cw, ch);
        }

        class Img { public byte[] px; public int stride; }

        static byte[] Pixels(Bitmap bmp, out int stride)
        {
            var data = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
            try
            {
                stride = data.Stride;
                var px = new byte[stride * bmp.Height];
                Marshal.Copy(data.Scan0, px, 0, px.Length);
                return px;
            }
            finally { bmp.UnlockBits(data); }
        }

        static int Off(Img m, Rectangle a, int side, int k, int i)
        {
            int x, y;
            switch (side)
            {
                case 0: x = a.Left + k; y = a.Top + i; break;
                case 1: x = a.Right - 1 - k; y = a.Top + i; break;
                case 2: x = a.Left + i; y = a.Top + k; break;
                default: x = a.Left + i; y = a.Bottom - 1 - k; break;
            }
            return y * m.stride + x * 3;
        }

        static bool Sharp(Img m, Rectangle a, int side0, int k0, int side1, int k1)
        {
            double e0 = Edge(m, a, side0, k0), e1 = Edge(m, a, side1, k1);
            return Math.Max(e0, e1) >= 0.6 && Math.Min(e0, e1) >= 0.2;
        }

        static double Edge(Img m, Rectangle a, int side, int k)
        {
            var px = m.px;
            int across = side < 2 ? a.Height : a.Width;
            int step = Math.Max(1, across / 240);
            long sr = 0, sg = 0, sb = 0;
            int n = 0;
            for (int i = 0; i < across; i += step) { int o = Off(m, a, side, 0, i); sb += px[o]; sg += px[o + 1]; sr += px[o + 2]; n++; }
            int rr = (int)(sr / n), gg = (int)(sg / n), bb = (int)(sb / n);
            double best = 0;
            for (int j = k; j < k + 3; j++)
            {
                int diff = 0;
                for (int i = 0; i < across; i += step)
                {
                    int o = Off(m, a, side, j, i);
                    if (Math.Abs(px[o + 2] - rr) > Tol || Math.Abs(px[o + 1] - gg) > Tol || Math.Abs(px[o] - bb) > Tol) diff++;
                }
                best = Math.Max(best, diff / (double)n);
            }
            return best;
        }

        static int Run(Img m, Rectangle a, int side)
        {
            var px = m.px;
            int len = side < 2 ? a.Width : a.Height, across = side < 2 ? a.Height : a.Width;
            int step = Math.Max(1, across / 240);
            long sr = 0, sg = 0, sb = 0;
            int n = 0;
            for (int i = 0; i < across; i += step)
            {
                int o = Off(m, a, side, 0, i);
                sb += px[o]; sg += px[o + 1]; sr += px[o + 2]; n++;
            }
            int rr = (int)(sr / n), gg = (int)(sg / n), bb = (int)(sb / n);
            int k = 0;
            for (; k < len * 0.45; k++)
            {
                int bad = 0;
                for (int i = 0; i < across; i += step)
                {
                    int o = Off(m, a, side, k, i);
                    if (Math.Abs(px[o + 2] - rr) > Tol || Math.Abs(px[o + 1] - gg) > Tol || Math.Abs(px[o] - bb) > Tol) bad++;
                }
                if (bad * 100 > n * 2) break;
            }
            return k;
        }

        static int Lum(byte[] px, int o) { return px[o + 2] * 77 + px[o + 1] * 150 + px[o] * 29; }

        static double[] Steps(Img m, int w, int y0, int h)
        {
            var d = new double[w];
            for (int x = 1; x < w; x++)
            {
                long s = 0;
                for (int y = y0; y < y0 + h; y++)
                {
                    int o = y * m.stride + x * 3;
                    s += Math.Abs(Lum(m.px, o) - Lum(m.px, o - 3));
                }
                d[x] = s / 256.0 / h;
            }
            return d;
        }

        static double Around(double[] d, int p)
        {
            var v = new List<double>();
            for (int x = p - 18; x <= p + 18; x++)
                if (Math.Abs(x - p) >= 4 && x > 0 && x < d.Length) v.Add(d[x]);
            if (v.Count == 0) return 0;
            v.Sort();
            return v[v.Count / 2];
        }

        static double Mean(double[] d, int a, int b)
        {
            a = Math.Max(1, a); b = Math.Min(d.Length - 1, b);
            if (b <= a) return 0;
            double s = 0;
            for (int x = a; x <= b; x++) s += d[x];
            return s / (b - a + 1);
        }

        static double Rows(Img m, int w, int y0, int h, int p)
        {
            int hits = 0;
            for (int y = y0; y < y0 + h; y++)
            {
                int row = y * m.stride;
                double s = Math.Abs(Lum(m.px, row + p * 3) - Lum(m.px, row + (p - 1) * 3)) / 256.0;
                double n = 0;
                int c = 0;
                for (int x = p - 8; x <= p + 8; x++)
                {
                    if (Math.Abs(x - p) < 3 || x < 1 || x >= w) continue;
                    n += Math.Abs(Lum(m.px, row + x * 3) - Lum(m.px, row + (x - 1) * 3)) / 256.0;
                    c++;
                }
                if (s > (c > 0 ? n / c : 0) * 2 + 2) hits++;
            }
            return hits / (double)h;
        }

        static bool Seams(Img m, int w, int y0, int h, out int left, out int right)
        {
            left = right = 0;
            var d = Steps(m, w, y0, h);
            double best = 0;
            foreach (var k in new[] { 1.0, 4 / 3.0, 3 / 4.0, 4 / 5.0, 9 / 16.0 })
            {
                int cw = (int)Math.Round(h * k);
                if (cw > w * 0.9) continue;
                int e = (w - cw) / 2;
                int p0 = Peak(d, e - 6, e + 6), p1 = Peak(d, w - e - 6, w - e + 6);
                if (p0 <= 8 || p1 >= w - 8 || Math.Abs(p0 - (w - p1)) > 3) continue;
                double need0 = Math.Max(1.5, Around(d, p0) * 3), need1 = Math.Max(1.5, Around(d, p1) * 3);
                if (d[p0] < need0 || d[p1] < need1) continue;
                double pic = Mean(d, p0 + 3, p1 - 3);
                if (Mean(d, 2, p0 - 3) > pic * 0.5 || Mean(d, p1 + 3, w - 2) > pic * 0.5) continue;
                if (Rows(m, w, y0, h, p0) < 0.35 || Rows(m, w, y0, h, p1) < 0.35) continue;
                double score = Math.Min(d[p0] / need0, d[p1] / need1);
                if (score > best) { best = score; left = p0; right = p1; }
            }
            return best > 0;
        }

        static int Peak(double[] d, int a, int b)
        {
            a = Math.Max(1, a); b = Math.Min(d.Length - 1, b);
            int p = a;
            for (int x = a; x <= b; x++) if (d[x] > d[p]) p = x;
            return p;
        }
    }
}
