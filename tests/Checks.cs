using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

internal sealed partial class SendHint
{
    internal static bool TrayTest(string folder, string samples)
    {
        // Exercise this copy of the tray menu only. Never start screen detection.
        using (var app = new SendHint(folder))
        using (var end = new System.Windows.Forms.Timer { Interval = 680 })
        {
            app.poll.Stop();
            bool created = app.tray.Visible && app.icon.Width > 0;
            app.menu.Items["pause"].PerformClick();
            bool pause = app.paused;
            app.menu.Items["pause"].PerformClick();
            bool resume = !app.paused;
            app.menu.Items["edit"].PerformClick();
            var editor = app.editor;
            app.menu.Items["edit"].PerformClick();
            bool single = editor != null && app.editor == editor;
            var box = (TextBox)editor.Controls[0];
            if (samples != null)
            {
                using (var image = new Bitmap(editor.Width,editor.Height))
                {
                    editor.DrawToBitmap(image, new Rectangle(Point.Empty,editor.Size));
                    image.Save(Path.Combine(samples,"editor.png"),ImageFormat.Png);
                }
            }
            editor.Hide();
            box.Text = "先试试";
            box.Text = "今天也前进一步！";
            bool deferred = app.message.Text == MessageStore.DefaultText;
            bool saved = false, flushed = false, shown = false, reset = false, exited = false;
            end.Tick += (s,e) => {
                end.Stop();
                saved = app.message.Text == box.Text && new MessageStore(folder).Text == box.Text &&
                        app.tray.Text.EndsWith(box.Text);
                box.Text = new string('好',120);
                editor.Close();
                flushed = app.editor == null && new MessageStore(folder).Text == new string('好',120) &&
                          app.tray.Text.Length <= 63 && app.tray.Text.EndsWith("…");
                app.menu.Items["edit"].PerformClick();
                ((Button)app.editor.Controls[1]).PerformClick();
                reset = app.message.Text == MessageStore.DefaultText && new MessageStore(folder).Text == MessageStore.DefaultText;
                ((TextBox)app.editor.Controls[0]).Text = "换一句 & 再试试";
                ((Button)app.editor.Controls[2]).PerformClick();
                app.menu.Items["preview"].PerformClick();
                shown = app.hint.Visible && app.previewUntil > app.clock.ElapsedMilliseconds &&
                        Checks.WindowText(app.hint.Handle) == "换一句 & 再试试";
                app.Clear();
                exited = !app.hint.Visible;
                app.menu.Items["exit"].PerformClick();
            };
            end.Start();
            Application.Run(app);
            app.Dispose();
            Console.WriteLine("Tray: created={0} pause={1} resume={2} preview={3} exit={4} removed={5}", created,pause,resume,shown,exited,!app.tray.Visible);
            Console.WriteLine("Editor: single={0} deferred={1} autosave={2} flush={3} reset={4}",single,deferred,saved,flushed,reset);
            return created && pause && resume && shown && exited && !app.tray.Visible &&
                   single && deferred && saved && flushed && reset;
        }
    }
}

internal static partial class Checks
{
    static int tests, failed;
    static void Check(bool ok, string test)
    {
        tests++;
        if (!ok) { Console.WriteLine("FAIL: " + test); ++failed; }
    }

    static void Provided(string file)
    {
        using (var image = new Bitmap(file))
        {
            var button = new Rectangle(898,142,35,35);
            var watch = Stopwatch.StartNew();
            int matches = 0;
            var positions = new List<Point> {
                new Point(915,159), new Point(899,159), new Point(915,176), new Point(932,159),
                new Point(872,159), new Point(51,159), new Point(915,141),new Point(930,144),
                new Point(915,177), new Point(896,159), new Point(935,159), new Point(793,159)
            };
            for (int x = 0; x < image.Width; x+=31)
                for (int y = 0; y < image.Height; y+=19) positions.Add(new Point(x,y));
            foreach (var p in positions)
            {
                Rectangle part = Rectangle.Intersect(new Rectangle(Point.Empty,image.Size),new Rectangle(p.X-55,p.Y-55,111,111));
                using (var slice = image.Clone(part,PixelFormat.Format32bppArgb))
                {
                    var found = Arrow.Find(slice,new Point(p.X-part.X,p.Y-part.Y));
                    if (!found.IsEmpty) { found.Offset(part.Location); ++matches; }
                    bool expected = Math.Pow(p.X-915,2)+Math.Pow(p.Y-159,2) <= 17.5*17.5;
                    Check(expected ? found == button : found.IsEmpty, "original "+p+" -> "+found);
                }
            }
            Console.WriteLine("Original: {0} pointer positions, hits {1}, {2} ms",positions.Count,matches,watch.ElapsedMilliseconds);
        }
    }

    // Synthetic icons, generated in memory. No real application window is needed.
    static Bitmap Sample(int d, int bg, int fill, int mark, string kind, int shift)
    {
        var image = new Bitmap(2*d+12,2*d+12,PixelFormat.Format32bppArgb);
        using(var g = Graphics.FromImage(image))
        using(var b = new SolidBrush(Color.FromArgb(fill,fill,fill)))
        using(var ink = new SolidBrush(Color.FromArgb(mark,mark,mark)))
        using(var pen = new Pen(ink,1.6f))
        {
            g.Clear(Color.FromArgb(bg,bg,bg));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(d+5+shift*.5f, d+6);
            g.ScaleTransform(d/35f,d/35f);
            if (kind != "bare") g.FillEllipse(b,-17.5f,-17.5f,35f,35f);
            pen.StartCap = pen.EndCap = LineCap.Round;
            pen.LineJoin = LineJoin.Round;
            if (kind == "down") g.RotateTransform(180);
            if (kind == "left") g.RotateTransform(-90);
            if (kind == "blank") return image;
            if (kind == "stop") g.FillRectangle(ink,-6,-6,12,12);
            else if (kind == "plus") { g.DrawLine(pen,-6,0,6,0); g.DrawLine(pen,0,-6,0,6); }
            else if (kind == "cross") { g.DrawLine(pen,-6,-6,6,6); g.DrawLine(pen,-6,6,6,-6); }
            else if (kind == "chevron") { g.DrawLines(pen,new[]{new Point(-6,3),new Point(0,-3),new Point(6,3)}); }
            else if (kind == "mic") { g.DrawEllipse(pen,-4,-8,8,12); g.DrawArc(pen,-7,-7,14,14,0,180); g.DrawLine(pen,0,7,0,10); }
            else
            {
                g.DrawLines(pen,new[]{new Point(-6,0),new Point(0,-6),new Point(6,0)});
                g.DrawLine(pen,0,-6,0,6.8f);
            }
        }
        return image;
    }

    static void Icons()
    {
        int n = tests;
        foreach (int d in new[]{18,21,24,26,27,28,29,30,31,32,34,35,36,38,40,42,44,49,56,64,70,84})
        foreach (int shift in new[]{0,1})
        foreach (int[] colors in new[]{
            new[]{54,255,0}, new[]{54,210,0}, new[]{245,10,255}, new[]{248,59,254}, new[]{54,110,5}})
        foreach (string kind in new[]{"up","down","left","stop","plus","cross","mic","blank","chevron","bare"})
        using (var image = Sample(d, colors[0],colors[1],colors[2],kind,shift))
        {
            var hit = Arrow.Find(image,new Point(d+5,d+6));
            Check((kind=="up") == !hit.IsEmpty, "icon " + kind + " "+d+"px shift="+shift+" fill="+colors[1]+" -> "+hit);
        }
        Console.WriteLine("Synthetic: {0} icon cases",tests-n);
    }

    static void Timing()
    {
        int n = tests;
        var h = new Hover();
        IntPtr wnd = new IntPtr(123);
        var c = new Point(80,80);
        var box = new Rectangle(63,63,35,35);
        int calls=0;
        Func<IntPtr,Point,Rectangle> ok = (w,p) => { calls++; return box; };
        h.Tick(1,wnd,c,ok);
        h.Tick(335,wnd,c,ok);
        Check(h.Active.IsEmpty && calls==0, "wait before detection");
        h.Tick(369,wnd,c,ok);
        Check(h.Active == box && calls==1,"hover");
        h.Tick(414,wnd,new Point(92,81),ok);
        Check(h.Active == box && calls==1,"stay");
        h.Tick(480,wnd,new Point(98,81),ok);
        Check(h.Active.IsEmpty,"leave");
        h.Tick(512,wnd,c,ok);
        h.Tick(905,wnd,c,ok);
        h.Tick(927,IntPtr.Zero,c,ok);
        Check(h.Active.IsEmpty,"switch away");
        h.Tick(955,wnd,c,ok);
        h.Tick(1400,wnd,c,ok);
        h.Tick(1700,wnd,c,(w,p)=>Rectangle.Empty);
        Check(h.Active.IsEmpty,"change to stop");
        foreach (int x in new[]{-1920,0,1920})
        {
            var work = new Rectangle(x,0,1920,1040);
            var size = new Size(116,32);
            foreach (int dx in new[]{0,1230,1885})
            foreach (int y in new[]{0,650,1005})
            {
                var anchor = new Rectangle(x+dx,y,35,35);
                var tip = new Rectangle(Hint.Place(anchor,work,size,7),size);
                Check(work.Contains(tip) && !tip.IntersectsWith(anchor),"screen boundary "+anchor);
            }
        }
        Console.WriteLine("Hover and placement: {0} cases",tests-n);
    }
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr handle);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr hwnd, StringBuilder s, int length);

    internal static string WindowText(IntPtr hwnd)
    {
        var buf = new StringBuilder(256);
        GetWindowText(hwnd,buf,buf.Capacity);
        return buf.ToString();
    }

    static void Popup()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Rectangle work = Screen.PrimaryScreen.WorkingArea;
        using (var tip = new Hint())
        {
            var focus = Native.GetForegroundWindow();
            foreach (int y in new[]{work.Bottom-58,work.Top+2})
            {
                var anchor = new Rectangle(work.Right-106,y,35,35);
                string custom = y == work.Top+2 ? "这次就试试 & 新提示！" : MessageStore.DefaultText;
                tip.Show(anchor,custom);
                Application.DoEvents();
                string buf = WindowText(tip.Handle);
                Native.Rect r;
                Native.GetWindowRect(tip.Handle,out r);
                Console.WriteLine("Layered hint: visible={0} rect={1} text={2}",IsWindowVisible(tip.Handle),r.Bounds,buf);
                Check(tip.Visible && IsWindowVisible(tip.Handle),"popup visibility");
                Check(buf==custom,"actual text");
                Check(focus==Native.GetForegroundWindow(),"focus unchanged");
                Check(work.Contains(r.Bounds) && !r.Bounds.IntersectsWith(anchor) && r.Bounds.Width>50,"position");
                tip.Hide();
                Application.DoEvents();
                Check(!IsWindowVisible(tip.Handle),"hide");
            }
        }
    }

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "--popup")
        {
            Popup();
            InSandbox(folder => Check(SendHint.TrayTest(folder,args.Length>1 ? args[1] : null), "tray cycle"));
        }
        else if (args.Length == 2 && args[0] == "--samples")
        {
            Rendering(args[1]);
        }
        else
        {
            if (args.Length > 0) Provided(args[0]);
            Timing();
            InSandbox(Storage);
            Rendering(null);
            Icons();
        }
        Console.WriteLine("Checks: {0}. Failed: {1}.",tests,failed);
        return failed==0 ? 0 : 1;
    }
}
