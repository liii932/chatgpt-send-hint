using System;
using System.Globalization;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("发送提示")]
[assembly: AssemblyDescription("鼠标悬停在 ChatGPT 发送箭头上时显示自定义提示语")]
[assembly: AssemblyProduct("发送提示")]
[assembly: AssemblyVersion("1.1.0.0")]

internal static class Native
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct Rect
    {
        public int left, top, right, bottom;
        public Rectangle Bounds { get { return Rectangle.FromLTRB(left,top,right,bottom); } }
    }
    [DllImport("user32.dll")] internal static extern bool GetWindowRect(IntPtr h, out Rect r);
    [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] internal static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32.dll")] internal static extern IntPtr GetAncestor(IntPtr h, uint mode);
    [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
    [DllImport("user32.dll")] internal static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("user32.dll")] internal static extern bool GetCursorPos(out Point pt);
}

internal sealed class Hover
{
    const int Delay = 360;
    public Rectangle Active { get; private set; }
    IntPtr window;
    Point last;
    long due;

    public void Reset()
    {
        window = IntPtr.Zero;
        Active = Rectangle.Empty;
        due = 0;
    }

    public void Tick(long now, IntPtr target, Point p, Func<IntPtr,Point,Rectangle> find)
    {
        if (target == IntPtr.Zero) { Reset(); return; }
        bool newSpot = Active.IsEmpty
            ? Math.Abs(last.X-p.X) > 3 || Math.Abs(last.Y-p.Y) > 3
            : !Arrow.Contains(Active, p);
        if (target != window || newSpot)
        {
            window = target;
            last = p;
            Active = Rectangle.Empty;
            due = now + Delay;
            return;
        }
        if (now < due) return;
        Active = find(target,p);
        last = p;
        // Recheck while visible in case the arrow changes into a stop button.
        due = now + (Active.IsEmpty ? 1150 : 260);
    }
}

internal sealed partial class SendHint : ApplicationContext
{
    readonly Hint hint = new Hint();
    readonly MessageStore message;
    HintEditor editor;
    readonly Hover hover = new Hover();
    readonly NotifyIcon tray;
    readonly Icon icon;
    readonly ContextMenuStrip menu = new ContextMenuStrip();
    readonly System.Windows.Forms.Timer poll = new System.Windows.Forms.Timer { Interval = 65 };
    readonly Stopwatch clock = Stopwatch.StartNew();
    long previewUntil;
    bool paused;
    bool disposed;
    IntPtr recent;
    int recentPid;
    bool isTarget;
    Rectangle lastShown;

    public SendHint(string directory = null)
    {
        message = new MessageStore(directory ?? Application.StartupPath);
        menu.Items.Add("预览提示", null, (s,e) => Preview()).Name = "preview";
        menu.Items.Add("修改提示语", null, (s,e) => Edit()).Name = "edit";
        var pause = new ToolStripMenuItem("暂停提示") { Name="pause", CheckOnClick = true };
        pause.CheckedChanged += (s,e) => {
            paused = pause.Checked;
            pause.Text = paused ? "恢复提示" : "暂停提示";
            Clear();
            tray.Text = Title;
        };
        menu.Items.Add(pause);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("退出", null, (s,e) => {
            editor?.Close();
            if (editor == null) ExitThread();
        }).Name = "exit";
        icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? (Icon)SystemIcons.Information.Clone();
        tray = new NotifyIcon { Text=Title, Icon=icon, ContextMenuStrip=menu, Visible=true };
        message.Changed += () => { Clear(); tray.Text = Title; };
        tray.MouseClick += (s,e) => { if (e.Button == MouseButtons.Left) Preview(); };
        poll.Tick += OnTick;
        poll.Start();
    }

    string Title
    {
        get
        {
            if (paused) return "发送提示（已暂停）";
            string title = "发送提示 · " + message.Text;
            if (title.Length <= 63) return title;
            int length = 0;
            foreach (int pos in StringInfo.ParseCombiningCharacters(title))
            {
                if (pos > 62) break;
                length = pos;
            }
            return title.Substring(0,length) + "…";
        }
    }

    void Edit()
    {
        Clear();
        if (editor != null) { editor.Activate(); return; }
        editor = new HintEditor(message,icon);
        editor.FormClosed += (s,e) => editor = null;
        editor.Show();
        editor.Activate();
    }

    void Preview()
    {
        Clear();
        var p = Control.MousePosition;
        var area = Screen.FromPoint(p).WorkingArea;
        var anchor = new Rectangle(Math.Min(p.X,area.Right-24),Math.Min(p.Y,area.Bottom-16),1,1);
        hint.Show(anchor,message.Text);
        previewUntil = clock.ElapsedMilliseconds + 2200;
        poll.Interval = 65;
    }

    void Clear()
    {
        hint.Hide();
        lastShown = Rectangle.Empty;
        hover.Reset();
        previewUntil = 0;
    }

    // The foreground window must be ChatGPT, and the pointer must be over that window.
    // No hooks, UI automation, keystrokes, clicks or messages to the target.
    bool Target(IntPtr foreground, Point p)
    {
        if (foreground == IntPtr.Zero) return false;
        int pid;
        Native.GetWindowThreadProcessId(foreground, out pid);
        if (pid <= 0) return false;
        if (foreground != recent || pid != recentPid)
        {
            recent = foreground;
            recentPid = pid;
            isTarget = false;
            using (var process = Process.GetProcessById(pid))
                isTarget = String.Equals(process.ProcessName, "ChatGPT", StringComparison.OrdinalIgnoreCase);
        }
        return isTarget && Native.GetAncestor(Native.WindowFromPoint(p), 2) == foreground;
    }

    static Rectangle Find(IntPtr hwnd, Point p)
    {
        Native.Rect bounds;
        if (!Native.GetWindowRect(hwnd, out bounds)) return Rectangle.Empty;
        int radius = Math.Min(120, Math.Max(54, (int)Native.GetDpiForWindow(hwnd)*44/96));
        Rectangle part = Rectangle.Intersect(bounds.Bounds, new Rectangle(p.X-radius, p.Y-radius, 2*radius+1, 2*radius+1));
        part.Intersect(Screen.FromPoint(p).Bounds);
        if (part.Width < 15 || part.Height < 15 || Native.GetForegroundWindow() != hwnd) return Rectangle.Empty;
        using (var bitmap = new Bitmap(part.Width, part.Height, PixelFormat.Format32bppArgb))
        {
            using (var g = Graphics.FromImage(bitmap))
                g.CopyFromScreen(part.Location, Point.Empty, part.Size, CopyPixelOperation.SourceCopy);
            var found = Arrow.Find(bitmap, new Point(p.X-part.X, p.Y-part.Y));
            if (found.IsEmpty) return Rectangle.Empty;
            found.Offset(part.Location);
            return found;
        }
    }

    void OnTick(object sender, EventArgs e)
    {
        long now = clock.ElapsedMilliseconds;
        if (previewUntil != 0)
        {
            if (now >= previewUntil) Clear();
            return;
        }
        try
        {
            Point p;
            var fg = Native.GetForegroundWindow();
            if (paused || menu.Visible || !Native.GetCursorPos(out p) || !Target(fg,p))
            {
                Clear();
                poll.Interval = 230;
                return;
            }
            poll.Interval = 65;
            if (Control.MouseButtons != MouseButtons.None) { Clear(); return; }
            hover.Tick(now, fg, p, Find);
            if (lastShown == hover.Active) return;
            if (hover.Active.IsEmpty) { hint.Hide(); lastShown = Rectangle.Empty; return; }
            if (Native.GetForegroundWindow() != fg || !Native.GetCursorPos(out p) ||
                !Arrow.Contains(hover.Active, p) || !Target(fg,p)) { Clear(); return; }
            hint.Show(hover.Active,message.Text);
            lastShown = hover.Active;
        }
        catch (Exception err) when (err is ExternalException || err is InvalidOperationException || err is ArgumentException)
        {
            Clear();
            recent = IntPtr.Zero;
            poll.Interval = 400;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !disposed)
        {
            disposed = true;
            poll.Stop();
            poll.Dispose();
            editor?.Dispose();
            tray.Visible = false;
            tray.Dispose();
            menu.Dispose();
            icon.Dispose();
            hint.Dispose();
        }
        base.Dispose(disposing);
    }

    [STAThread]
    static void Main()
    {
        bool first;
        using (var gate = new Mutex(false, @"Local\SendHint.Windows.6A00DA90-9D2F-4FCE-A4A5-2BA3CDF7B11E", out first))
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (!first)
            {
                MessageBox.Show("发送提示已在运行。右键单击任务栏托盘里的上箭头图标，可以预览、暂停或退出。", "发送提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (var app = new SendHint()) Application.Run(app);
        }
    }
}
