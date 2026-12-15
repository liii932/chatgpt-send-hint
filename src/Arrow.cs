using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

// Only the small bitmap supplied to Find is inspected. There is no fixed screen position.
internal static class Arrow
{
    public static bool Contains(Rectangle r, Point p)
    {
        if (r.IsEmpty || !r.Contains(p)) return false;
        int dx = 2 * (p.X - r.X) + 1 - r.Width, dy = 2 * (p.Y - r.Y) + 1 - r.Height;
        int d = (r.Width + r.Height) / 2;
        return dx * dx + dy * dy <= d * d;
    }

    public static Rectangle Find(Bitmap image, Point cursor)
    {
        int w = image.Width, h = image.Height;
        var area = new Rectangle(0, 0, w, h);
        if (!area.Contains(cursor) || w < 15 || h < 15) return Rectangle.Empty;
        var pixels = new int[w*h];
        var data = image.LockBits(area, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            for (int y = 0; y < h; ++y)
                Marshal.Copy(IntPtr.Add(data.Scan0, y*data.Stride), pixels, y*w, w);
        }
        finally { image.UnlockBits(data); }

        for (int i = 0; i < pixels.Length; ++i)
        {
            int c = pixels[i];
            pixels[i] = (54*((c>>16)&255) + 183*((c>>8)&255) + 19*(c&255)) >> 8;
        }
        var seen = new byte[pixels.Length];
        var queue = new int[pixels.Length];
        try
        {
            // Test the two polarities together. Extra cutoffs cover hover and muted themes.
            foreach (int split in new[] { 128, 82, 182 })
            {
                Array.Clear(seen, 0, seen.Length);
                for (int start = 0; start < pixels.Length; ++start)
                {
                    if (seen[start] != 0) continue;
                    bool light = pixels[start] >= split;
                    int l = w, t = h, r = 0, b = 0, end = 1;
                    queue[0] = start;
                    seen[start] = 1;
                    for (int i = 0; i < end; ++i)
                    {
                        int k = queue[i], x = k % w, y = k / w;
                        l = Math.Min(l, x); t = Math.Min(t, y);
                        r = Math.Max(r, x); b = Math.Max(b, y);
                        if (x > 0) Add(k-1);
                        if (x+1 < w) Add(k+1);
                        if (y > 0) Add(k-w);
                        if (y+1 < h) Add(k+w);
                    }
                    void Add(int pos)
                    {
                        if (seen[pos] == 0 && (pixels[pos] >= split) == light)
                        {
                            seen[pos] = 1;
                            queue[end++] = pos;
                        }
                    }

                    int dx = r-l+1, dy = b-t+1;
                    if (dx < 15 || dx > 116 || Math.Abs(dx-dy) > Math.Max(2, dx/12)) continue;
                    if (l < 1 || t < 1 || r >= w-1 || b >= h-1) continue;
                    if (end < dx*dy*.595 || end > dx*dy*.821) continue;
                    var box = new Rectangle(l, t, dx, dy);
                    if (Contains(box, cursor) && Matches(pixels, w, box, light)) return box;
                }
            }
            return Rectangle.Empty;
        }
        finally { Array.Clear(pixels, 0, pixels.Length); }
    }

    // Verify a solid annulus, a contrasting background, and an upward arrow with
    // two diagonals and a narrow stem. A down arrow, mic, plus, or stop square fails.
    static bool Matches(int[] gray, int stride, Rectangle box, bool light)
    {
        double d = (box.Width+box.Height)*.5;
        double cx = box.X + (box.Width-1)*.5, cy = box.Y + (box.Height-1)*.5;
        double fill = 0, outside = 0;
        int nfill = 0, nout = 0;
        for (int y = box.Top-1; y <= box.Bottom; ++y)
        for (int x = box.Left-1; x <= box.Right; ++x)
        {
            double rr = ((x-cx)*(x-cx)+(y-cy)*(y-cy))/(d*d);
            if (rr >= .1225 && rr < .1936) { fill += gray[y*stride+x]; ++nfill; }
            if (rr > .3025 && rr < .37) { outside += gray[y*stride+x]; ++nout; }
        }
        if (nfill == 0 || nout == 0) return false;
        fill /= nfill; outside /= nout;
        int polarity = light ? 1 : -1;
        double contrast = polarity * (fill - outside);
        if (contrast < 39) return false;
        double cutoff = Math.Max(22, contrast*.30);
        bool Ink(int x, int y)
        {
            double rr = (x-cx)*(x-cx) + (y-cy)*(y-cy);
            return rr < d*d*.1156 && polarity*(fill-gray[y*stride+x]) > cutoff;
        }
        int left = box.Right, right = box.Left, top = box.Bottom, bottom = box.Top;
        for (int y = box.Top; y < box.Bottom; ++y)
        for (int x = box.Left; x < box.Right; ++x)
        {
            if (!Ink(x,y)) continue;
            left = Math.Min(left,x); right = Math.Max(right,x);
            top = Math.Min(top,y); bottom = Math.Max(bottom,y);
        }
        int width = right-left+1, height = bottom-top+1;
        if (width < d*.23 || width > d*.60 || height < d*.28 || height > d*.64 ||
            width < .59*height || width > 1.35*height ||
            Math.Abs((left+right)*.5 - cx) > d*.095 ||
            Math.Abs((top+bottom)*.5 - cy) > d*.095) return false;

        int a = 0, b = 0, stem = 0, tip = 0, errors = 0, total = 0;
        double xx = 0, xy = 0, sx = 0, sy = 0, weight = 0;
        for (int y = top; y <= bottom; ++y)
        for (int x = left; x <= right; ++x)
        {
            if (!Ink(x,y)) continue;
            double u = (2*(x-left)+1.0)/width-1, v = (y-top+.5)/height;
            double off = Math.Abs(u);
            bool arm = Math.Abs(v - (.04+.44*off)) < .165;
            if (arm && u < -.43) ++a;
            if (arm && u > .43) ++b;
            if (off < .29 && v > .55) ++stem;
            if (off < .32 && v < .23) ++tip;
            if (!arm && off > .29) ++errors;
            if (off >= .30)
            {
                double ink = polarity*(fill-gray[y*stride+x]);
                weight += ink;
                sx += ink*off;
                sy += ink*v;
                xx += ink*off*off;
                xy += ink*off*v;
            }
            ++total;
        }
        // After folding both halves together, the arms must slope down away
        // from the stem. A horizontal bar (such as in a plus) has slope zero.
        double variance = xx*weight-sx*sx;
        bool slopesDown = variance > 1e-4 && xy*weight-sx*sy > .12*variance;
        return total > 0 && slopesDown && errors <= .12*total && a >= .07*total && b >= .07*total &&
               stem >= .14*total && tip > 0 && total < .54*height*width;
    }
}
