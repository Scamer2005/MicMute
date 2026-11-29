using System.Drawing.Drawing2D;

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
    readonly System.Windows.Forms.Timer _t = new() { Interval = 30 };
    Icon? _icon;
    string _text = "";
    Color _accent = Ui.Green;
    int _hold;

    public OsdForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        BackColor = Ui.Card;
        Size = new Size(260, 64);
        DoubleBuffered = true;
        using var path = Ui.Round(new Rectangle(0, 0, Width, Height), 16);
        Region = new Region(path);
        Opacity = 0;
        _t.Tick += (_, _) =>
        {
            if (_hold > 0) { _hold--; return; }
            Opacity -= 0.1;
            if (Opacity <= 0.05) { _t.Stop(); Hide(); Opacity = 0; }
        };
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x80 | 0x20 | 0x08000000 | 0x80000; // toolwindow, click-through, no-activate, layered
            return cp;
        }
    }

    public void Flash(bool muted, Icon icon)
    {
        _icon = icon;
        _text = muted ? "Microphone muted" : "Microphone live";
        _accent = muted ? Ui.Red : Ui.Green;
        var wa = Screen.PrimaryScreen!.WorkingArea;
        Location = new Point(wa.Left + (wa.Width - Width) / 2, wa.Bottom - Height - 110);
        Opacity = 1;
        _hold = 1100 / 30;
        Invalidate();
        if (!Visible) Show();
        _t.Start();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = Ui.Round(new Rectangle(1, 1, Width - 3, Height - 3), 15);
        using var pen = new Pen(Ui.Border, 1.5f);
        g.DrawPath(pen, path);
        using var bar = new SolidBrush(_accent);
        g.FillEllipse(bar, 22, Height / 2 - 5, 10, 10);
        if (_icon != null) g.DrawIcon(_icon, new Rectangle(44, Height / 2 - 16, 32, 32));
        TextRenderer.DrawText(g, _text, new Font("Segoe UI Semibold", 12.5f), new Rectangle(86, 0, Width - 96, Height),
            Ui.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }
}
