using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;

// Shared renderer for the actual tooltip and the editor preview. Sizes are DIPs.
internal static class Bubble
{
    internal static readonly Color Surface = Color.FromArgb(45,45,45);
    internal static readonly Color Border = Color.FromArgb(56,56,56);
    internal static readonly Color Foreground = Color.FromArgb(244,244,244);
    internal static readonly string Typeface = ChooseTypeface("Noto Sans SC", "Microsoft YaHei UI");

    // Font(string, ...) silently substitutes the default font for a missing family.
    // Resolve once so measurement and painting keep the same Chinese fallback.
    internal static string ChooseTypeface(params string[] names)
    {
        foreach (var name in names)
        {
            try
            {
                using (var family = new FontFamily(name))
                    if (family.IsStyleAvailable(FontStyle.Regular)) return name;
            }
            catch (ArgumentException) { /* This family is not installed. */ }
        }
        return SystemFonts.MessageBoxFont.Name;
    }

    internal static GraphicsPath Rounded(RectangleF box, float radius)
    {
        var path = new GraphicsPath();
        float d = Math.Min(2*radius, Math.Min(box.Width,box.Height));
        path.AddArc(box.Left,box.Top,d,d,180,90);
        path.AddArc(box.Right-d,box.Top,d,d,270,90);
        path.AddArc(box.Right-d,box.Bottom-d,d,d,0,90);
        path.AddArc(box.Left,box.Bottom-d,d,d,90,90);
        path.CloseFigure();
        return path;
    }

    internal static void Fill(Graphics g, Color color, RectangleF rect, float radius)
    {
        using (var path = Rounded(rect,radius))
        using (var brush = new SolidBrush(color)) g.FillPath(brush,path);
    }

    static List<string> Wrap(Graphics g, Font font, StringFormat format, string text, int width)
    {
        var lines = new List<string>();
        string line = "";
        var elements = StringInfo.GetTextElementEnumerator(text);
        while (elements.MoveNext())
        {
            string letter = elements.GetTextElement();
            string next = line + letter;
            if (line.Length > 0 && g.MeasureString(next,font,PointF.Empty,format).Width > width)
            {
                int space = line.LastIndexOf(' ');
                if (space > line.Length/2 && letter != " ")
                {
                    lines.Add(line.Substring(0,space).TrimEnd());
                    line = line.Substring(space+1) + letter;
                }
                else
                {
                    lines.Add(line.TrimEnd());
                    line = letter.TrimStart();
                }
            }
            else line = next;
        }
        if (line.Length > 0) lines.Add(line);
        if (lines.Count == 0) lines.Add(MessageStore.DefaultText);
        return lines;
    }

    internal static int Padding(int dpi) { return (int)Math.Round(6*dpi/96f); }

    internal static Bitmap Render(string text, int dpi, int availableWidth)
    {
        float scale = dpi/96f;
        int px(float dips) => Math.Max(1, (int)Math.Round(dips*scale));
        int margin = Padding(dpi), inner = px(13), step = px(18);
        int usable = Math.Max(px(25), Math.Min(px(300),availableWidth-2*(inner+margin)));
        using (var font = new Font(Typeface,13*scale,FontStyle.Regular,GraphicsUnit.Pixel))
        using (var measure = new Bitmap(1,1))
        using (var metrics = Graphics.FromImage(measure))
        using (var format = (StringFormat)StringFormat.GenericTypographic.Clone())
        {
            metrics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            format.FormatFlags |= StringFormatFlags.NoWrap;
            var lines = Wrap(metrics,font,format,MessageStore.Clean(text),usable);
            float longest = 0;
            foreach (string line in lines)
                longest = Math.Max(longest, metrics.MeasureString(line,font,PointF.Empty,format).Width);
            int w = (int)Math.Ceiling(longest) + 2*inner;
            int h = px(29.6f) + step*(lines.Count-1);
            var image = new Bitmap(w+2*margin,h+2*margin,PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(image))
            using (var ink = new SolidBrush(Foreground))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                float radius = Math.Min(h/2f,15*scale);
                var body = new RectangleF(margin,margin,w,h);
                // Faint bottom shadow outside the continuous one-pixel outline.
                for (int i=5; i>=1; i--)
                {
                    float spread = (i-.5f)*scale;
                    var shade = RectangleF.Inflate(body,spread,spread);
                    shade.Offset(0,1.5f*scale);
                    Fill(g, Color.FromArgb(9-i,0,0,0),shade,radius+spread);
                }
                Fill(g,Border,body,radius);
                int stroke = px(.8f);
                Fill(g,Surface,RectangleF.Inflate(body,-stroke,-stroke),radius-stroke);
                format.Alignment = StringAlignment.Center;
                format.LineAlignment = StringAlignment.Center;
                float middle = image.Height/2f - (lines.Count-1)*step/2f;
                for (int i=0; i<lines.Count; i++)
                    g.DrawString(lines[i],font,ink,new PointF(image.Width/2f,middle+i*step),format);
            }
            return image;
        }
    }
}
