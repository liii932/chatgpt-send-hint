using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

class IconMaker
{
    static void Main(string[] args)
    {
        int[] sizes = {16,20,24,32,40,48,64,128,256};
        using (var stream = File.Create(args[0]))
        using (var file = new BinaryWriter(stream))
        {
            file.Write((ushort)0); file.Write((ushort)1); file.Write((ushort)sizes.Length);
            int offset = 6 + 16*sizes.Length;
            foreach (int n in sizes)
            using (var bitmap = new Bitmap(n, n, PixelFormat.Format32bppArgb))
            using (var png = new MemoryStream())
            {
                using (var g = Graphics.FromImage(bitmap))
                using (var body = new SolidBrush(Color.FromArgb(10,128,111)))
                using (var outline = new Pen(Color.FromArgb(135,255,255,255), .8f))
                using (var line = new Pen(Color.White, 2.05f))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.ScaleTransform(n/16f,n/16f);
                    g.FillEllipse(body,.4f,.4f,15.2f,15.2f);
                    g.DrawEllipse(outline,.5f,.5f,15,15);
                    line.StartCap = line.EndCap = LineCap.Round;
                    line.LineJoin = LineJoin.Round;
                    g.DrawLines(line,new[]{new PointF(4.6f,7.6f),new PointF(8f,4.2f),new PointF(11.4f,7.6f)});
                    g.DrawLine(line,8f,4.6f,8f,11.9f);
                }
                bitmap.Save(png,ImageFormat.Png);
                file.Write((byte)n); file.Write((byte)n);
                file.Write((ushort)0); file.Write((ushort)1); file.Write((ushort)32);
                file.Write((int)png.Length); file.Write(offset);
                long entry = stream.Position;
                stream.Position = offset;
                file.Write(png.ToArray());
                offset += (int)png.Length;
                stream.Position = entry;
            }
        }
    }
}
