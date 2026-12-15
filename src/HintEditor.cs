using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal sealed class HintEditor : Form
{
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    readonly MessageStore store;
    readonly TextBox input = new TextBox {
        AccessibleName = "提示语", MaxLength = MessageStore.Limit, TabIndex = 0,
        BorderStyle = BorderStyle.None, BackColor = Color.FromArgb(48,48,48), ForeColor = Color.White
    };
    readonly ActionButton reset = new ActionButton("恢复默认",false) { TabIndex=1 };
    readonly ActionButton done = new ActionButton("完成",true) { TabIndex=2 };
    readonly Timer delay = new Timer { Interval=400 };
    Bitmap preview;
    Rectangle field, sample;
    string status;
    bool dirty, error;
    int dpi = 96;
    int Px(float dip) => (int)Math.Round(dip*dpi/96f);

    internal HintEditor(MessageStore store, Icon icon)
    {
        this.store = store;
        Text = "修改提示语";
        Icon = icon;
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(33,33,33);
        ForeColor = Color.FromArgb(244,244,244);
        Font = new Font("Microsoft YaHei UI",10f,GraphicsUnit.Point);
        DoubleBuffered = true;
        Controls.AddRange(new Control[]{input,reset,done});
        AcceptButton = done;
        input.Text = store.Text;
        input.GotFocus += (s,e) => Invalidate();
        input.LostFocus += (s,e) => Invalidate();
        input.TextChanged += (s,e) => Edited();
        delay.Tick += (s,e) => Commit();
        reset.Click += (s,e) => {
            input.Text = MessageStore.DefaultText;
            Commit();
            input.Focus();
            input.SelectAll();
        };
        done.Click += (s,e) => Close();
        status = store.Warning ?? "修改后自动保存";
        error = store.Warning != null;
        ResizePreview();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int dark=1, caption=0x212121;
        DwmSetWindowAttribute(Handle,20,ref dark,4);
        DwmSetWindowAttribute(Handle,35,ref caption,4);
        dpi = Math.Max(96,(int)Native.GetDpiForWindow(Handle));
        ResizePreview();
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        dpi = e.DeviceDpiNew;
        ResizePreview();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        input.Focus();
        input.SelectAll();
    }

    void ResizePreview()
    {
        string message = MessageStore.Clean(input.Text);
        if (message.Length == 0) message = store.Text;
        const int width = 408;
        int pad = Px(20), row = Px(width)-2*pad;
        field = new Rectangle(pad,Px(43),row,Px(39));
        input.SetBounds(field.Left+Px(12),field.Top+(field.Height-input.PreferredHeight)/2,
                        field.Width-Px(24),input.PreferredHeight);
        preview?.Dispose();
        preview = Bubble.Render(message,dpi,row-Px(16));
        sample = new Rectangle(pad,Px(98),row,preview.Height+Px(58));
        int foot = sample.Bottom + Px(18);
        done.SetBounds(Px(width)-pad-Px(72),foot,Px(72),Px(33));
        reset.SetBounds(done.Left-Px(99),foot,Px(90),Px(33));
        var client = new Size(Px(width),foot+Px(51));
        if (ClientSize != client) ClientSize = client;
        if (Visible)
        {
            Rectangle work = Screen.FromControl(this).WorkingArea;
            if (Bottom > work.Bottom) Top = Math.Max(work.Top,work.Bottom-Height);
        }
        Invalidate();
    }

    void Edited()
    {
        delay.Stop();
        dirty = true;
        error = MessageStore.Clean(input.Text).Length == 0;
        status = error ? "内容为空，保留上次提示语" : "正在保存…";
        if (!error) delay.Start();
        ResizePreview();
    }

    bool Commit()
    {
        delay.Stop();
        if (!dirty) return true;
        string problem;
        if (MessageStore.Clean(input.Text).Length == 0) return true;
        dirty = !store.TrySave(input.Text,out problem);
        error = dirty;
        status = problem ?? "已自动保存";
        Invalidate();
        return !dirty;
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!Commit() && e.CloseReason != CloseReason.WindowsShutDown)
        {
            e.Cancel = MessageBox.Show(this,
                "无法写入程序旁的“提示语.txt”。要放弃尚未保存的修改并关闭吗？",
                "保存失败",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2) != DialogResult.Yes;
        }
        base.OnFormClosing(e);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keys)
    {
        if (keys == Keys.Escape) { Close(); return true; }
        return base.ProcessCmdKey(ref msg,keys);
    }

    void Caption(Graphics g, string text, Rectangle box, Color color, bool right = false)
    {
        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding |
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
        TextRenderer.DrawText(g,text,Font,box,color,right ? flags | TextFormatFlags.Right : flags);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (preview == null) return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var muted = Color.FromArgb(177,177,177);
        var title = new Rectangle(field.Left,Px(12),field.Width,Px(24));
        Caption(g,"提示语",title,ForeColor);
        Caption(g,input.TextLength+" / "+MessageStore.Limit,title,muted,true);

        Bubble.Fill(g,input.Focused ? Color.FromArgb(173,173,173) : Color.FromArgb(83,83,83),field,Px(10));
        int edge = Math.Max(1,Px(.8f));
        Bubble.Fill(g,input.BackColor,Rectangle.Inflate(field,-edge,-edge),Px(10)-edge);
        Bubble.Fill(g,Color.FromArgb(23,23,23),sample,Px(13));
        g.DrawImageUnscaled(preview,sample.Left+(sample.Width-preview.Width)/2,sample.Top+Px(10));
        // A noninteractive sample of the circular send icon under the actual tooltip.
        float x = sample.Left+sample.Width/2f, y = sample.Bottom-Px(29), r = Px(14);
        g.FillEllipse(Brushes.White,x-r,y-r,2*r,2*r);
        using (var pen = new Pen(Color.FromArgb(24,24,24),1.35f*dpi/96f))
        {
            pen.StartCap = pen.EndCap = LineCap.Round;
            pen.LineJoin = LineJoin.Round;
            float a = Px(5);
            g.DrawLine(pen,x,y-a,x,y+a);
            g.DrawLines(pen,new[]{new PointF(x-a,y),new PointF(x,y-a),new PointF(x+a,y)});
        }
        var bottom = new Rectangle(field.Left,done.Top,reset.Left-field.Left-Px(6),done.Height);
        Caption(g,status,bottom,error ? Color.FromArgb(255,180,133) : muted);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { delay.Dispose(); preview?.Dispose(); preview = null; }
        base.Dispose(disposing);
    }

    sealed class ActionButton : Button
    {
        readonly bool primary;
        bool over;
        internal ActionButton(string label, bool primary)
        {
            this.primary = primary;
            Text = label;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Cursor = Cursors.Hand;
            DoubleBuffered = true;
        }
        protected override void OnMouseEnter(EventArgs e) { over = true; base.OnMouseEnter(e); Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { over = false; base.OnMouseLeave(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent.BackColor);
            int grey = primary ? (over ? 224 : 248) : (over ? 75 : 51);
            Bubble.Fill(g,Color.FromArgb(grey,grey,grey),ClientRectangle,Height/2f);
            TextRenderer.DrawText(g,Text,Font,ClientRectangle,primary ? Color.Black : Color.White,
                TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
            if (Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-9,-5));
        }
    }
}
