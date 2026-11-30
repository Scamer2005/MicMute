using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace MicMute;

sealed record Item(string? Id, string Name)
{
    public override string ToString() => Name;
}

static class Ui
{
    public static readonly Color Bg = Color.FromArgb(18, 18, 20);
    public static readonly Color Card = Color.FromArgb(28, 28, 33);
    public static readonly Color Border = Color.FromArgb(46, 46, 54);
    public static readonly Color Text = Color.FromArgb(236, 236, 241);
    public static readonly Color Muted = Color.FromArgb(139, 139, 152);
    public static readonly Color Green = Color.FromArgb(46, 184, 114);
    public static readonly Color Red = Color.FromArgb(235, 70, 70);
    public static readonly Color Accent = Color.FromArgb(91, 140, 255);
    public static readonly Color Disabled = Color.FromArgb(44, 44, 52);

    public static GraphicsPath Round(Rectangle r, int rad)
    {
        int d = rad * 2;
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    // mic glyph on a 32x32 design grid, scaled to "size" (used by tray icon and on-screen indicator)
    public static void DrawMic(Graphics g, float size, Color col, bool muted)
    {
        var state = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.ScaleTransform(size / 32f, size / 32f);
        using var br = new SolidBrush(col);
        using var pen = new Pen(col, 3f);
        using (var body = Round(new Rectangle(11, 3, 10, 16), 5)) g.FillPath(br, body);
        g.DrawArc(pen, 6, 8, 20, 17, 0, 180);
        g.DrawLine(pen, 16, 25, 16, 29);
        g.DrawLine(pen, 10, 29, 22, 29);
        if (muted)
        {
            using var white = new Pen(Color.White, 6f);
            using var slash = new Pen(col, 3.5f);
            g.DrawLine(white, 4, 4, 28, 28);
            g.DrawLine(slash, 4, 4, 28, 28);
        }
        g.Restore(state);
    }

    public static Color Lighten(Color c, int a = 20) =>
        Color.FromArgb(Math.Min(255, c.R + a), Math.Min(255, c.G + a), Math.Min(255, c.B + a));
}

sealed class DarkColors : ProfessionalColorTable
{
    static readonly Color Sel = Color.FromArgb(46, 46, 56);
    public override Color ToolStripDropDownBackground => Ui.Card;
    public override Color ImageMarginGradientBegin => Ui.Card;
    public override Color ImageMarginGradientMiddle => Ui.Card;
    public override Color ImageMarginGradientEnd => Ui.Card;
    public override Color MenuBorder => Ui.Border;
    public override Color MenuItemBorder => Sel;
    public override Color MenuItemSelected => Sel;
    public override Color MenuItemSelectedGradientBegin => Sel;
    public override Color MenuItemSelectedGradientEnd => Sel;
    public override Color MenuItemPressedGradientBegin => Sel;
    public override Color MenuItemPressedGradientMiddle => Sel;
    public override Color MenuItemPressedGradientEnd => Sel;
    public override Color SeparatorDark => Ui.Border;
    public override Color SeparatorLight => Ui.Border;
}

sealed class RoundPanel : Panel
{
    bool _h;
    public bool Highlight { get => _h; set { _h = value; Invalidate(); } }

    public RoundPanel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Ui.Card;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? Ui.Bg);
        using var p = Ui.Round(new Rectangle(0, 0, Width - 1, Height - 1), 12);
        using var b = new SolidBrush(Ui.Card);
        g.FillPath(b, p);
        using var pen = new Pen(_h ? Ui.Accent : Ui.Border, 1f);
        g.DrawPath(pen, p);
    }
}

sealed class RoundButton : Button
{
    Color _fill = Ui.Card;
    bool _hot;
    public Color Fill { get => _fill; set { _fill = value; Invalidate(); } }
    public bool Outline { get; set; }
    public Color OutlineColor { get; set; } = Ui.Border;
    public int Radius { get; set; } = 14;

    public RoundButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand;
        BackColor = Ui.Bg;
    }

    protected override bool ShowFocusCues => false;
    protected override void OnMouseEnter(EventArgs e) { _hot = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hot = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? Ui.Bg);
        var r = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = Ui.Round(r, Radius);
        Color fore;
        if (Outline)
        {
            if (_hot && Enabled)
            {
                using var hb = new SolidBrush(Color.FromArgb(36, OutlineColor));
                g.FillPath(hb, path);
            }
            using var pen = new Pen(OutlineColor, 1.2f);
            g.DrawPath(pen, path);
            fore = OutlineColor;
        }
        else
        {
            var c = !Enabled ? Ui.Disabled : _hot ? Ui.Lighten(_fill) : _fill;
            using var b = new SolidBrush(c);
            g.FillPath(b, path);
            fore = Enabled ? Color.White : Ui.Muted;
        }
        TextRenderer.DrawText(g, Text, Font, r, fore,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
}

sealed class ToggleSwitch : Control
{
    bool _on;
    public event EventHandler? Toggled;

    public bool On
    {
        get => _on;
        set { if (_on == value) return; _on = value; Invalidate(); Toggled?.Invoke(this, EventArgs.Empty); }
    }

    public ToggleSwitch()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Size = new Size(46, 26);
        Cursor = Cursors.Hand;
        BackColor = Ui.Card;
    }

    protected override void OnClick(EventArgs e) { On = !On; base.OnClick(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? BackColor);
        using var p = Ui.Round(new Rectangle(0, 0, Width - 1, Height - 1), Height / 2 - 1);
        using var tb = new SolidBrush(_on ? Ui.Accent : Color.FromArgb(62, 62, 72));
        g.FillPath(tb, p);
        int d = Height - 8;
        int x = _on ? Width - 4 - d : 4;
        using var kb = new SolidBrush(Color.White);
        g.FillEllipse(kb, x, 4, d, d);
    }
}

sealed class DropButton : Control
{
    bool _hot;
    public List<Item> Items { get; } = new();
    public Item? Selected { get; private set; }
    public event EventHandler? SelectionChanged;
    public event EventHandler? Opening;

    public DropButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand;
        Font = new Font("Segoe UI", 9.5f);
        Height = 40;
    }

    public void SetSelected(Item? it, bool raise)
    {
        Selected = it;
        Invalidate();
        if (raise) SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnMouseEnter(EventArgs e) { _hot = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hot = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        Opening?.Invoke(this, EventArgs.Empty);
        var m = new ContextMenuStrip
        {
            Renderer = new ToolStripProfessionalRenderer(new DarkColors()) { RoundedEdges = false },
            ShowImageMargin = false,
            BackColor = Ui.Card,
            ForeColor = Ui.Text,
            Font = Font,
            MinimumSize = new Size(Width, 0)
        };
        foreach (var it in Items)
        {
            var cap = it;
            var mi = new ToolStripMenuItem(it.Name)
            {
                ForeColor = Ui.Text,
                BackColor = Ui.Card,
                Padding = new Padding(0, 6, 0, 6)
            };
            if (it == Selected) mi.Font = new Font(Font, FontStyle.Bold);
            mi.Click += (_, _) => SetSelected(cap, true);
            m.Items.Add(mi);
        }
        m.Show(this, new Point(0, Height + 4));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? Ui.Bg);
        using var p = Ui.Round(new Rectangle(0, 0, Width - 1, Height - 1), 12);
        using var b = new SolidBrush(Ui.Card);
        g.FillPath(b, p);
        using var pen = new Pen(_hot ? Ui.Accent : Ui.Border, 1f);
        g.DrawPath(pen, p);
        TextRenderer.DrawText(g, Selected?.Name ?? "", Font, new Rectangle(14, 0, Width - 46, Height), Ui.Text,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        using var cp = new Pen(Ui.Muted, 1.8f);
        int x = Width - 28, y = Height / 2 - 2;
        g.DrawLines(cp, new[] { new Point(x, y), new Point(x + 5, y + 5), new Point(x + 10, y) });
    }
}

sealed class OsdForm : Form
{
    const int MinSize = 24, MaxSize = 320;
    static readonly float DpiScale = GetScale();

    [StructLayout(LayoutKind.Sequential)] struct POINT { public int x, y; }
    [StructLayout(LayoutKind.Sequential)] struct SIZE { public int cx, cy; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }
    [DllImport("user32.dll", SetLastError = true)]
    static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc,
        ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hwnd, int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr hwnd, int index, int value);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr hdc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr hdc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);

    readonly System.Windows.Forms.Timer _t = new() { Interval = 30 };
    bool _muted;
    int _hold, _alpha;
    bool _fadeIn;
    int _mode;                       // 0 none, 1 move, 2 TL, 3 TR, 4 BL, 5 BR
    Point _startCursor;
    Rectangle _startBounds;

    public int PosX = -1, PosY = -1;  // -1/-1 = default (bottom center)
    public int IconSize;              // 0 = default size
    public bool Editing { get; private set; }
    public event Action<Point, int>? Changed;

    static float GetScale()
    {
        using var g = Graphics.FromHwnd(IntPtr.Zero);
        return g.DpiX / 96f;
    }

    public OsdForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        Size = new Size(44, 44);
        _t.Tick += (_, _) =>
        {
            if (_fadeIn)
            {
                _alpha = Math.Min(255, _alpha + 64);   // quick fade-in
                if (_alpha >= 255) _fadeIn = false;
            }
            else if (_hold > 0) _hold--;               // hold
            else
            {
                _alpha -= 28;                          // fade-out
                if (_alpha <= 0) { _t.Stop(); _alpha = 0; Hide(); return; }
            }
            Render();                                  // redraw on EVERY tick, not only while fading
        };
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x80000 | 0x80 | 0x08000000 | 0x20; // layered, toolwindow, no-activate, click-through
            return cp;
        }
    }

    protected override void OnPaintBackground(PaintEventArgs e) { }
    protected override void OnPaint(PaintEventArgs e) { }

    int PixelSize => Math.Clamp(IconSize > 0 ? IconSize : (int)Math.Round(44 * DpiScale), MinSize, MaxSize);

    Rectangle Target()
    {
        int s = PixelSize;
        var wa = Screen.PrimaryScreen!.WorkingArea;
        var p = new Point(wa.Left + (wa.Width - s) / 2, wa.Bottom - s - 110);
        if (!(PosX == -1 && PosY == -1))
        {
            var r = new Rectangle(PosX, PosY, s, s);
            if (Screen.AllScreens.Any(sc => sc.WorkingArea.IntersectsWith(r))) p = new Point(PosX, PosY);
        }
        return new Rectangle(p, new Size(s, s));
    }

    void SetClickThrough(bool on)
    {
        if (!IsHandleCreated) return;
        int ex = GetWindowLong(Handle, -20);
        ex = on ? ex | 0x20 : ex & ~0x20;
        SetWindowLong(Handle, -20, ex);
    }

    // show the window and draw it right away (plus once more after the show has settled)
    void ShowAndRender()
    {
        if (!Visible) Show();
        Render();
        if (IsHandleCreated) BeginInvoke(new Action(Render));
    }

    // short flash after a mute change: fade in, hold, fade out
    public void Flash(bool muted)
    {
        if (Editing) return;
        _muted = muted;
        Bounds = Target();
        _alpha = 80;
        _fadeIn = true;
        _hold = 1000 / 30;
        ShowAndRender();
        _t.Stop();
        _t.Start();
    }

    // like the Discord overlay: drag to move, drag a corner (or use the mouse wheel) to resize
    public void BeginEdit(bool muted)
    {
        Editing = true;
        _t.Stop();
        _muted = muted;
        Bounds = Target();
        _alpha = 255;
        _fadeIn = false;
        ShowAndRender();
        SetClickThrough(false);
        Render();
    }

    public void EndEdit()
    {
        Editing = false;
        _mode = 0;
        _t.Stop();
        _alpha = 0;
        SetClickThrough(true);
        Hide();
    }

    public void ResetPlacement()
    {
        PosX = -1; PosY = -1; IconSize = 0;
        if (Visible) { Bounds = Target(); Render(); }
    }

    void Render()
    {
        if (!IsHandleCreated || Width <= 0 || Height <= 0) return;
        using var bmp = new Bitmap(Width, Height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            if (Editing)
            {
                using var fill = new SolidBrush(Color.FromArgb(70, 20, 20, 26));
                g.FillRectangle(fill, 0, 0, Width, Height);
                using var pen = new Pen(Color.FromArgb(230, 255, 255, 255), 1.5f) { DashStyle = DashStyle.Dash };
                g.DrawRectangle(pen, 1, 1, Width - 3, Height - 3);
            }
            Ui.DrawMic(g, Math.Min(Width, Height), _muted ? Ui.Red : Ui.Green, _muted);
            if (Editing)
            {
                using var hb = new SolidBrush(Ui.Accent);
                const int hs = 8;
                g.FillRectangle(hb, 0, 0, hs, hs);
                g.FillRectangle(hb, Width - hs, 0, hs, hs);
                g.FillRectangle(hb, 0, Height - hs, hs, hs);
                g.FillRectangle(hb, Width - hs, Height - hs, hs, hs);
            }
        }

        IntPtr screen = GetDC(IntPtr.Zero);
        IntPtr mem = CreateCompatibleDC(screen);
        IntPtr hbmp = bmp.GetHbitmap(Color.FromArgb(0));
        IntPtr old = SelectObject(mem, hbmp);
        try
        {
            var size = new SIZE { cx = Width, cy = Height };
            var src = new POINT();
            var dst = new POINT { x = Left, y = Top };
            var bf = new BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = (byte)Math.Clamp(_alpha, 0, 255), AlphaFormat = 1 };
            UpdateLayeredWindow(Handle, screen, ref dst, ref size, mem, ref src, 0, ref bf, 2);
        }
        finally
        {
            SelectObject(mem, old);
            DeleteObject(hbmp);
            DeleteDC(mem);
            ReleaseDC(IntPtr.Zero, screen);
        }
    }

    int Hit(Point p)
    {
        int h = Math.Min(12, Width / 3);
        bool l = p.X < h, r = p.X >= Width - h, t = p.Y < h, b = p.Y >= Height - h;
        if (t && l) return 2;
        if (t && r) return 3;
        if (b && l) return 4;
        if (b && r) return 5;
        return 1;
    }

    void Commit()
    {
        PosX = Left; PosY = Top; IconSize = Width;
        Changed?.Invoke(Location, Width);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (!Editing || e.Button != MouseButtons.Left) return;
        _mode = Hit(e.Location);
        _startCursor = Cursor.Position;
        _startBounds = Bounds;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!Editing) return;
        if (_mode == 0)
        {
            int h = Hit(e.Location);
            Cursor = h == 1 ? Cursors.SizeAll : (h == 2 || h == 5) ? Cursors.SizeNWSE : Cursors.SizeNESW;
            return;
        }
        var c = Cursor.Position;
        int dx = c.X - _startCursor.X, dy = c.Y - _startCursor.Y;
        if (_mode == 1)
        {
            Location = new Point(_startBounds.X + dx, _startBounds.Y + dy);
        }
        else
        {
            int sx = (_mode == 3 || _mode == 5) ? 1 : -1;
            int sy = (_mode == 4 || _mode == 5) ? 1 : -1;
            int s = Math.Clamp(_startBounds.Width + (sx * dx + sy * dy) / 2, MinSize, MaxSize);
            int x = sx < 0 ? _startBounds.Right - s : _startBounds.X;
            int y = sy < 0 ? _startBounds.Bottom - s : _startBounds.Y;
            Bounds = new Rectangle(x, y, s, s);
            Render();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (_mode == 0) return;
        _mode = 0;
        Commit(); // auto-save on release
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (!Editing) return;
        int s = Math.Clamp(Width + (e.Delta > 0 ? 4 : -4), MinSize, MaxSize);
        Bounds = new Rectangle(Left + (Width - s) / 2, Top + (Height - s) / 2, s, s);
        Render();
        Commit();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _t.Dispose();
        base.Dispose(disposing);
    }
}
