// SPDX-License-Identifier: GPL-2.0-or-later
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

// Cores, fontes e medidas do Windows 11. A cor do LED só aparece na prévia e no seletor.
static class Theme
{
    public static bool Dark = true;
    // Escala do Windows, limitada para a janela inteira caber na tela.
    public static float Ui = Math.Min(Graphics.FromHwnd(IntPtr.Zero).DpiX / 96, Screen.PrimaryScreen.WorkingArea.Height / 728f);
    public static int Px(float n) { return (int)Math.Round(n * Ui); }

    public static Color Back { get { return Gray(0x20, 0xF3); } }
    public static Color Card { get { return Gray(0x2B, 0xFB); } }
    public static Color CardLine { get { return Gray(0x1D, 0xE5); } }
    public static Color Control { get { return Gray(0x37, 0xFE); } }
    public static Color ControlLine { get { return Gray(0x46, 0xD1); } }
    public static Color Subtle { get { return Gray(0x2F, 0xE9); } }
    public static Color Strong { get { return Gray(0x9E, 0x80); } }
    public static Color Text { get { return Gray(0xFF, 0x1B); } }
    public static Color Muted { get { return Gray(0xC8, 0x5D); } }
    public static Color Disabled { get { return Gray(0x7A, 0x9C); } }
    static Color Gray(int dark, int light) { int v = Dark ? dark : light; return Color.FromArgb(v, v, v); }

    public static readonly Font Body = Pick(14, "Segoe UI Variable Text", "Segoe UI"), Strongly = Pick(14, "Segoe UI Variable Text Semibold", "Segoe UI Semibold"),
        Caption = Pick(12, "Segoe UI Variable Small", "Segoe UI"), Title = Pick(26, "Segoe UI Variable Display Semib", "Segoe UI Semibold"),
        Icon = Pick(16, "Segoe Fluent Icons", "Segoe MDL2 Assets"), IconSmall = Pick(10, "Segoe Fluent Icons", "Segoe MDL2 Assets");

    // A primeira fonte instalada: as "Variable" e "Fluent" só existem no Windows 11.
    public static Font Pick(float size, params string[] names)
    {
        Font font = null;
        foreach (string name in names)
        {
            font = new Font(name, size * Ui, FontStyle.Regular, GraphicsUnit.Pixel);
            if (font.Name == name) break;
        }
        return font;
    }

    // Tons da cor de destaque escolhida no Windows: claro para o tema escuro, escuro para o claro.
    public static Color AccentLight = Color.FromArgb(0x4C, 0xC2, 0xFF), AccentDark = Color.FromArgb(0x00, 0x5F, 0xB8);

    public static void ReadAccent()
    {
        var palette = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Accent", "AccentPalette", null) as byte[];
        if (palette == null || palette.Length < 32) return;
        AccentLight = Color.FromArgb(palette[4], palette[5], palette[6]);
        AccentDark = Color.FromArgb(palette[16], palette[17], palette[18]);
    }

    public static Color Accent
    {
        get
        {
            Color wanted = Dark ? AccentLight : AccentDark, c = wanted;
            for (int i = 1; i <= 10 && Contrast(c, Card) < 3; i++) c = Mix(wanted, Text, i / 10f);
            return c;
        }
    }
    public static Color OnAccent { get { return Contrast(Accent, Color.Black) >= Contrast(Accent, Color.White) ? Color.Black : Color.White; } }

    public static GraphicsPath Round(RectangleF r, float radius)
    {
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        var path = new GraphicsPath();
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static Color Hsv(double h, double s, double v)
    {
        h = (h - Math.Floor(h)) * 6;
        Func<double, int> channel = n =>
        {
            double k = (n + h) % 6;
            return (int)Math.Round(255 * (v - v * s * Math.Max(0, Math.Min(Math.Min(k, 4 - k), 1))));
        };
        return Color.FromArgb(channel(5), channel(3), channel(1));
    }

    public static Color Mix(Color a, Color b, float k)
    {
        return Color.FromArgb((int)(a.R + (b.R - a.R) * k), (int)(a.G + (b.G - a.G) * k), (int)(a.B + (b.B - a.B) * k));
    }

    static double Luminance(Color c)
    {
        Func<int, double> f = v => { double s = v / 255.0; return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4); };
        return 0.2126 * f(c.R) + 0.7152 * f(c.G) + 0.0722 * f(c.B);
    }

    public static double Contrast(Color a, Color b)
    {
        double x = Luminance(a), y = Luminance(b);
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    public static void Fill(Graphics g, RectangleF r, float radius, Color fill, Color border, float width)
    {
        using (var path = Round(r, radius))
        {
            using (var b = new SolidBrush(fill)) g.FillPath(b, path);
            if (width > 0) using (var pen = new Pen(border, width)) g.DrawPath(pen, path);
        }
    }

    public static void Focus(Graphics g, RectangleF r, float radius)
    {
        using (var path = Round(r, radius)) using (var pen = new Pen(Text, 2)) g.DrawPath(pen, path);
    }

    public static Color Scale(Color c, double k)
    {
        return Color.FromArgb((int)(c.R * k), (int)(c.G * k), (int)(c.B * k));
    }
    public const TextFormatFlags Line = TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter;

    public static void Glyph(Graphics g, string glyph, Font font, Rectangle r, Color color)
    {
        TextRenderer.DrawText(g, glyph, font, r, color, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
    }

    public static string KindGlyph(string kind)
    {
        switch (kind)
        {
            case "Memória": return Icon.Name == "Segoe Fluent Icons" ? "" : "";
            case "Placa-mãe": return "";
            case "Vídeo": return "";
            case "Disco": return "";
            case "Teclado": return "";
            case "Mouse": return "";
            case "Áudio": return "";
            default: return "";
        }
    }

    // Desenho próprio sem piscar. Teclado e leitor de tela continuam os do Windows.
    public const ControlStyles Painted = ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw;
}

// Um valor que desliza até o destino. Mudar o destino no meio do caminho continua de onde está.
class Tween
{
    public static bool Enabled = true;
    public static int Running; // animações em curso agora
    public float Value;
    readonly Timer timer = new Timer { Interval = 10 };
    readonly Stopwatch clock = new Stopwatch();
    readonly Action<float> step;
    readonly int duration;
    float from, to;

    public Tween(Control owner, int duration, Action<float> step)
    {
        this.duration = duration;
        this.step = step;
        timer.Tick += (s, e) => Tick();
        owner.Disposed += (s, e) => { Stop(); timer.Dispose(); };
    }

    void Stop() { if (timer.Enabled) { timer.Stop(); Running--; } }

    public void Jump(float target) { Stop(); Value = to = target; step(Value); }

    public void To(float target)
    {
        if (!Enabled) { Jump(target); return; }
        if (to == target && (timer.Enabled || Value == target)) return;
        from = Value;
        to = target;
        clock.Restart();
        if (!timer.Enabled) { timer.Start(); Running++; }
    }

    void Tick()
    {
        float t = Math.Min(1, clock.ElapsedMilliseconds / (float)duration), rest = 1 - t;
        if (t >= 1) { Stop(); Value = to; }
        else Value = from + (to - from) * (1 - rest * rest * rest); // rápido no começo, suave no fim
        step(Value);
    }
}

// Passagem suave do mouse e estado pressionado.
class Hover
{
    readonly Tween tween;
    public bool Down;
    public float Value { get { return tween.Value; } }

    public Hover(Control c)
    {
        tween = new Tween(c, 120, v => c.Invalidate());
        c.MouseEnter += (s, e) => tween.To(1);
        c.MouseLeave += (s, e) => tween.To(0);
        c.MouseDown += (s, e) => { Down = true; c.Invalidate(); };
        c.MouseUp += (s, e) => { Down = false; c.Invalidate(); };
    }
}

class Muted : Label
{
    public Muted() { UseMnemonic = false; }
    public override Color ForeColor { get { return Theme.Muted; } set { } }
}

// ---- navegação ----

static class Nav
{
    public const int Open = 280, Folded = 48, Item = 36;
    public static float Amount = 1; // 0 recolhida, 1 aberta

    public static void Paint(Graphics g, Control c, string glyph, bool selected, Hover hover, bool dim, bool badge, bool cues)
    {
        g.Clear(Theme.Back);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Color fill = Theme.Mix(Theme.Back, Theme.Subtle, selected ? 1 : hover.Value);
        Theme.Fill(g, new RectangleF(0, 0, c.Width - 1, c.Height - 1), Theme.Px(4), fill, fill, 1);
        Color ink = dim || hover.Down ? Theme.Muted : Theme.Text;
        Theme.Glyph(g, glyph, Theme.Icon, new Rectangle(0, 0, Theme.Px(40), c.Height), ink);
        // Em movimento o texto é só cortado e esmaece; as reticências ficam para a barra parada.
        int room = c.Width - Theme.Px(44 + 24);
        if (room > 0)
            TextRenderer.DrawText(g, c.Text, Theme.Body, new Rectangle(Theme.Px(44), 0, room, c.Height - 1), Theme.Mix(fill, ink, Amount), Amount == 1 ? Theme.Line : Theme.Line & ~TextFormatFlags.EndEllipsis);
        if (badge)
        {
            float d = Theme.Px(6), high = Theme.Px(6);
            using (var b = new SolidBrush(Theme.Accent))
                g.FillEllipse(b, c.Width - Theme.Px(11 + 7 * Amount), high + (c.Height / 2f - d / 2 - high) * Amount, d, d);
        }
        if (c.Focused && cues) Theme.Focus(g, new RectangleF(1, 1, c.Width - 3, c.Height - 3), Theme.Px(4));
    }
}

class NavButton : Button
{
    public string Glyph;
    public bool Selected;
    readonly Hover hover;
    public NavButton() { SetStyle(Theme.Painted, true); hover = new Hover(this); }
    protected override void OnPaint(PaintEventArgs e) { Nav.Paint(e.Graphics, this, Glyph, Selected, hover, !Enabled, false, ShowFocusCues); }
}

class NavDevice : RadioButton
{
    public readonly Device Device;
    readonly Hover hover;

    public NavDevice(Device device)
    {
        Device = device;
        SetStyle(Theme.Painted, true);
        AutoSize = false; UseMnemonic = false; hover = new Hover(this);
        Describe();
    }

    public void Describe()
    {
        Text = Device.Label;
        AccessibleName = Device.Kind + ": " + Device.Label;
        AccessibleDescription = Device.Look == null ? Scanner.Title(Device.Support) : Device.State;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Nav.Paint(e.Graphics, this, Theme.KindGlyph(Device.Kind), Checked, hover, Device.Look == null, Device.Look != null && Device.Pending, ShowFocusCues);
    }
}

class DeviceList : Panel
{
    [DllImport("uxtheme", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr window, string app, string ids);

    public DeviceList() { DoubleBuffered = true; AutoScroll = true; AccessibleName = "Aparelhos encontrados"; }
    public void ApplyTheme() { if (IsHandleCreated) SetWindowTheme(Handle, Theme.Dark ? "DarkMode_Explorer" : "Explorer", null); } // barra de rolagem no tema
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); ApplyTheme(); }
}

// ---- cartões de ajuste ----

// Empilha os cartões. Quando um cresce, os de baixo descem junto.
class Stack : Panel
{
    public Stack() { DoubleBuffered = true; }
    protected override void OnLayout(LayoutEventArgs e)
    {
        int y = 0;
        foreach (Control c in Controls) { c.SetBounds(0, y, Width, c.Height); y += c.Height + Theme.Px(4); }
    }
}

// Linha no estilo do app Configurações: ícone, título, descrição e o controle à direita.
class SettingCard : Panel
{
    public const int Header = 52;
    public readonly string Title;
    readonly string glyph;
    readonly Control action;
    string description, value;
    Color chip;
    Tween grow;
    int body;
    public bool Open;
    public event EventHandler Toggled;

    public SettingCard(string glyph, string title, string description, Control action)
    {
        this.glyph = glyph; Title = title; this.description = description; this.action = action;
        SetStyle(Theme.Painted, true);
        Height = Theme.Px(Header);
        if (action == null) return;
        if (string.IsNullOrEmpty(action.AccessibleName)) action.AccessibleName = title;
        Controls.Add(action);
    }

    public override Color BackColor { get { return Theme.Card; } set { } }
    public string Description { set { if (description != value) { description = value; Invalidate(); } } }
    public string Value { set { if (this.value != value) { this.value = value; Invalidate(); } } }
    public Color Chip { set { if (chip != value) { chip = value; Invalidate(); } } }

    // O controle à direita vira a seta que abre a área de baixo.
    public void Expands(int height)
    {
        body = Theme.Px(height);
        var arrow = (Chevron)action;
        grow = new Tween(this, 220, v => { arrow.Turn = v; arrow.Invalidate(); Height = Theme.Px(Header) + (int)(body * v); });
        arrow.Click += (s, e) => Expand(!Open, true);
        MouseUp += (s, e) => { if (e.Y < Theme.Px(Header) && ClientRectangle.Contains(e.Location)) Expand(!Open, true); };
    }

    public void Expand(bool open, bool byUser)
    {
        Open = open;
        action.AccessibleDescription = open ? "Aberto" : "Fechado";
        if (Visible) grow.To(open ? 1 : 0); else grow.Jump(open ? 1 : 0);
        if (byUser && Toggled != null) Toggled(this, EventArgs.Empty);
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        if (action != null) action.Location = new Point(Width - Theme.Px(action is Chevron ? 10 : 14) - action.Width, (Theme.Px(Header) - action.Height) / 2);
    }

    protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(true); }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(Parent.BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Theme.Fill(g, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Theme.Px(4), Theme.Card, Theme.CardLine, 1);
        int h = Theme.Px(Header), x = Theme.Px(50), right = action == null ? Width - Theme.Px(16) : action.Left - Theme.Px(12);
        if (Height > h) using (var pen = new Pen(Theme.CardLine)) g.DrawLine(pen, 1, h, Width - 2, h);
        Color ink = Enabled ? Theme.Text : Theme.Disabled, soft = Enabled ? Theme.Muted : Theme.Disabled;
        Theme.Glyph(g, glyph, Theme.Icon, new Rectangle(Theme.Px(4), 0, Theme.Px(44), h), ink);

        int shown = string.IsNullOrEmpty(value) ? 0 : TextRenderer.MeasureText(g, value, Theme.Body, Size.Empty, TextFormatFlags.NoPadding).Width;
        if (shown > 0) TextRenderer.DrawText(g, value, Theme.Body, new Rectangle(right - shown, 0, shown + 2, h), soft, Theme.Line);
        if (chip != Color.Empty && Enabled)
        {
            int side = Theme.Px(20);
            shown += side + Theme.Px(10);
            Theme.Fill(g, new RectangleF(right - shown, (h - side) / 2f, side, side), Theme.Px(4), chip, Theme.ControlLine, 1);
        }
        int width = right - shown - x - Theme.Px(12);
        bool two = !string.IsNullOrEmpty(description);
        TextRenderer.DrawText(g, Title, Theme.Body, new Rectangle(x, two ? Theme.Px(7) : 0, width, two ? Theme.Px(20) : h), ink, Theme.Line);
        if (two) TextRenderer.DrawText(g, description, Theme.Caption, new Rectangle(x, Theme.Px(27), width, Theme.Px(17)), soft, Theme.Line);
    }
}

// Aviso no lugar dos controles quando o aparelho não pode ser ajustado.
class InfoCard : Panel
{
    public string Title = "";
    public InfoCard() { SetStyle(Theme.Painted, true); }
    public override string Text { get { return base.Text; } set { base.Text = value; AccessibleName = value; Invalidate(); } }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(Parent.BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int x = Theme.Px(50), w = Math.Min(Width - x - Theme.Px(20), Theme.Px(560));
        const TextFormatFlags Wrap = TextFormatFlags.NoPadding | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix;
        int h = TextRenderer.MeasureText(g, Text, Theme.Body, new Size(w, 0), Wrap).Height;
        Theme.Fill(g, new RectangleF(0.5f, 0.5f, Width - 1.5f, Theme.Px(58) + h), Theme.Px(4), Theme.Card, Theme.CardLine, 1);
        Theme.Glyph(g, "", Theme.Icon, new Rectangle(Theme.Px(4), Theme.Px(14), Theme.Px(44), Theme.Px(22)), Theme.Accent);
        TextRenderer.DrawText(g, Title, Theme.Strongly, new Rectangle(x, Theme.Px(14), w, Theme.Px(22)), Theme.Text, Theme.Card, Theme.Line);
        TextRenderer.DrawText(g, Text, Theme.Body, new Rectangle(x, Theme.Px(42), w, h), Theme.Muted, Wrap);
    }
}

// ---- controles ----

class Chevron : Button
{
    public float Turn; // 0 fechado, 1 aberto
    readonly Hover hover;
    public Chevron() { SetStyle(Theme.Painted, true); Size = new Size(Theme.Px(32), Theme.Px(32)); hover = new Hover(this); }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(Parent.BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Color fill = Theme.Mix(Theme.Card, Theme.Control, hover.Value);
        Theme.Fill(g, new RectangleF(1, 1, Width - 3, Height - 3), Theme.Px(4), fill, fill, 1);
        float a = Width * 0.14f;
        g.TranslateTransform(Width / 2f - 0.5f, Height / 2f - 0.5f);
        g.RotateTransform(180 * Turn);
        using (var pen = new Pen(Enabled ? Theme.Muted : Theme.Disabled, 1.3f * Theme.Ui) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            g.DrawLines(pen, new[] { new PointF(-a, -a / 2), new PointF(0, a / 2), new PointF(a, -a / 2) });
        g.ResetTransform();
        if (Focused && ShowFocusCues) Theme.Focus(g, new RectangleF(1, 1, Width - 3, Height - 3), Theme.Px(4));
    }
}

class FluentButton : Button
{
    public bool Main;
    readonly Hover hover;
    public FluentButton() { SetStyle(Theme.Painted, true); hover = new Hover(this); }

    // Desenha o corpo do botão e devolve a cor do texto.
    protected Color Surface(Graphics g)
    {
        g.Clear(Parent.BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Color fill = !Enabled ? Theme.Mix(Parent.BackColor, Theme.Control, 0.6f)
            : Theme.Mix(Main ? Theme.Accent : Theme.Control, Parent.BackColor, hover.Down ? 0.3f : 0.14f * hover.Value);
        Theme.Fill(g, new RectangleF(1.5f, 1.5f, Width - 4, Height - 4), Theme.Px(4), fill, Main && Enabled ? fill : Theme.ControlLine, 1);
        if (Focused && ShowFocusCues) Theme.Focus(g, new RectangleF(1, 1, Width - 3, Height - 3), Theme.Px(5));
        return !Enabled ? Theme.Disabled : Main ? Theme.OnAccent : Theme.Text;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Color ink = Surface(e.Graphics);
        TextRenderer.DrawText(e.Graphics, Text, Theme.Body, new Rectangle(0, 0, Width - 1, Height - 2), ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }
}

// Lista suspensa com o menu arredondado do Windows 11.
class DropButton : FluentButton
{
    [DllImport("dwmapi")] static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

    readonly ContextMenuStrip menu = new ContextMenuStrip { ShowImageMargin = false, Padding = new Padding(Theme.Px(2)), Renderer = new MenuPainter() };
    public event Action<int> Picked;

    public DropButton(string name, IEnumerable<string> items)
    {
        AccessibleName = name;
        AccessibleRole = AccessibleRole.ComboBox;
        Size = new Size(Theme.Px(190), Theme.Px(34));
        SetItems(items);
        menu.HandleCreated += (s, e) => { int round = 2; DwmSetWindowAttribute(menu.Handle, 33, ref round, 4); };
        Click += (s, e) => Drop();
        Disposed += (s, e) => menu.Dispose();
    }

    public void SetItems(IEnumerable<string> items)
    {
        menu.Items.Clear();
        foreach (string text in items)
        {
            int index = menu.Items.Count;
            var item = new ToolStripMenuItem(text) { AutoSize = false, Size = new Size(Theme.Px(186), Theme.Px(34)) };
            item.Click += (s, e) => { if (Picked != null) Picked(index); };
            menu.Items.Add(item);
        }
    }

    public ContextMenuStrip Drop()
    {
        menu.MinimumSize = new Size(Width, 0);
        foreach (ToolStripItem item in menu.Items) item.Width = Width - 1;
        menu.Show(this, new Point(0, Height + Theme.Px(2)));
        menu.Items.Cast<ToolStripMenuItem>().First(i => i.Checked).Select();
        return menu;
    }

    public int Index
    {
        set
        {
            for (int i = 0; i < menu.Items.Count; i++) ((ToolStripMenuItem)menu.Items[i]).Checked = i == value;
            Text = AccessibleDescription = menu.Items[value].Text;
            Invalidate();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Color ink = Surface(e.Graphics);
        TextRenderer.DrawText(e.Graphics, Text, Theme.Body, new Rectangle(Theme.Px(12), 0, Width - Theme.Px(44), Height - 2), ink, Theme.Line);
        Theme.Glyph(e.Graphics, "", Theme.IconSmall, new Rectangle(Width - Theme.Px(34), 0, Theme.Px(26), Height), Enabled ? Theme.Muted : Theme.Disabled);
    }

    class MenuPainter : ToolStripRenderer
    {
        static Color Sheet { get { return Theme.Dark ? Color.FromArgb(44, 44, 44) : Color.FromArgb(249, 249, 249); } }
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { e.Graphics.Clear(Sheet); }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            bool on = ((ToolStripMenuItem)e.Item).Checked;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color fill = Theme.Mix(Sheet, Theme.Text, on || e.Item.Selected ? 0.07f : 0);
            Theme.Fill(g, new RectangleF(Theme.Px(3), 1, e.Item.Width - Theme.Px(7), e.Item.Height - 3), Theme.Px(4), fill, fill, 1);
            if (on) Theme.Fill(g, new RectangleF(Theme.Px(3), (e.Item.Height - Theme.Px(16)) / 2f, Theme.Px(3), Theme.Px(16)), 1.5f * Theme.Ui, Theme.Accent, Theme.Accent, 0);
        }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using (var pen = new Pen(Theme.ControlLine)) e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e) { }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            TextRenderer.DrawText(e.Graphics, e.Text, Theme.Body, new Rectangle(Theme.Px(12), 0, e.Item.Width - Theme.Px(16), e.Item.Height - 1), Theme.Text, Theme.Line);
        }
    }
}

class Toggle : CheckBox
{
    readonly Hover hover;
    readonly Tween slide;
    public Toggle()
    {
        SetStyle(Theme.Painted, true);
        AutoSize = false; Size = new Size(Theme.Px(46), Theme.Px(26)); hover = new Hover(this);
        slide = new Tween(this, 160, v => Invalidate());
    }

    protected override void OnCheckedChanged(EventArgs e)
    {
        if (Visible && IsHandleCreated) slide.To(Checked ? 1 : 0); else slide.Jump(Checked ? 1 : 0);
        base.OnCheckedChanged(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(Parent.BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float w = Theme.Px(40), h = Theme.Px(20), k = slide.Value, knob = Theme.Px(12) + Theme.Px(2) * hover.Value;
        var track = new RectangleF((Width - w) / 2, (Height - h) / 2, w - 1, h - 1);
        Color off = Enabled ? Theme.Strong : Theme.Disabled, on = Enabled ? Theme.Accent : Theme.Disabled;
        Theme.Fill(g, track, h / 2, Theme.Mix(Theme.Card, on, k), Theme.Mix(off, on, k), 1);
        float x = track.X + h / 2 + (track.Width - h) * k, y = track.Y + track.Height / 2;
        using (var b = new SolidBrush(Theme.Mix(off, Enabled ? Theme.OnAccent : Theme.Card, k))) g.FillEllipse(b, x - knob / 2, y - knob / 2, knob, knob);
        if (Focused && ShowFocusCues) Theme.Focus(g, new RectangleF(1, 1, Width - 3, Height - 3), Height / 2f);
    }
}

class Swatch : Button
{
    public Color Color { get; set; }
    public bool Selected;
    readonly Hover hover;
    public Swatch() { SetStyle(Theme.Painted, true); hover = new Hover(this); }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(Parent.BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(1.5f, 1.5f, Width - 4, Height - 4);
        float inset = Selected ? Theme.Px(4) : 0;
        Theme.Fill(g, RectangleF.Inflate(r, -inset, -inset), Theme.Px(Selected ? 2 : 4), Color, Theme.Mix(Theme.ControlLine, Theme.Text, 0.6f * hover.Value), 1);
        if (Selected) using (var path = Theme.Round(r, Theme.Px(4))) using (var pen = new Pen(Theme.Accent, 2 * Theme.Ui)) g.DrawPath(pen, path);
        if (Focused && ShowFocusCues) Theme.Focus(g, new RectangleF(1, 1, Width - 3, Height - 3), Theme.Px(4));
    }
}

// Caixa de texto com a linha de destaque embaixo quando em foco.
class Field : Panel
{
    public Field(TextBox box)
    {
        SetStyle(Theme.Painted, true);
        box.BorderStyle = BorderStyle.None;
        Controls.Add(box);
        Cursor = Cursors.IBeam;
        Click += (s, e) => box.Focus();
        box.Enter += (s, e) => Invalidate();
        box.Leave += (s, e) => Invalidate();
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        Control box = Controls[0];
        box.SetBounds(Theme.Px(11), (Height - box.Height) / 2, Width - Theme.Px(22), box.Height);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(Parent.BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        Theme.Fill(g, r, Theme.Px(4), Theme.Control, Theme.ControlLine, 1);
        bool focus = Controls[0].Focused;
        using (var path = Theme.Round(r, Theme.Px(4)))
        using (var line = new SolidBrush(focus ? Theme.Accent : Theme.Strong))
        {
            g.SetClip(path);
            float h = focus ? 2 * Theme.Ui : 1;
            g.FillRectangle(line, 0, Height - 1 - h, Width, h);
            g.ResetClip();
        }
    }
}

class Slider : TrackBar
{
    readonly Hover hover;
    readonly Tween slide;
    public Slider()
    {
        SetStyle(Theme.Painted, true);
        AutoSize = false; LargeChange = 1; TickStyle = TickStyle.None; hover = new Hover(this);
        slide = new Tween(this, 100, v => Invalidate());
    }

    float Pad { get { return Theme.Px(12); } }

    protected override void OnValueChanged(EventArgs e)
    {
        base.OnValueChanged(e);
        if (Visible && IsHandleCreated) slide.To(Value); else slide.Jump(Value);
    }

    // O mouse segue a bolinha desenhada aqui, não a do controle original.
    protected override void WndProc(ref Message m)
    {
        const int Move = 0x200, Down = 0x201, Up = 0x202, Double = 0x203;
        if (m.Msg == Down || m.Msg == Double) { Focus(); Capture = true; }
        else if (m.Msg == Up) { Capture = false; return; }
        else if (m.Msg != Move || !Capture) { base.WndProc(ref m); return; }
        int x = (short)(m.LParam.ToInt64() & 0xFFFF);
        Value = Math.Max(Minimum, Math.Min(Maximum, (int)Math.Round((x - Pad) / (Width - 2 * Pad) * Maximum)));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(Parent.BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float mid = Height / 2f, span = Width - 2 * Pad, x = Pad + span * slide.Value / Maximum, r = Theme.Px(10), bar = Theme.Px(4);
        Color on = Enabled ? Theme.Accent : Theme.Disabled, rest = Enabled ? Theme.Strong : Theme.ControlLine;
        Theme.Fill(g, new RectangleF(Pad, mid - bar / 2, span, bar), bar / 2, rest, rest, 0);
        if (x > Pad + bar) Theme.Fill(g, new RectangleF(Pad, mid - bar / 2, x - Pad, bar), bar / 2, on, on, 0);
        using (var ring = new SolidBrush(Theme.Dark ? Color.FromArgb(69, 69, 69) : Color.White)) g.FillEllipse(ring, x - r, mid - r, 2 * r, 2 * r);
        using (var edge = new Pen(Theme.ControlLine)) g.DrawEllipse(edge, x - r, mid - r, 2 * r, 2 * r);
        float dot = Theme.Px(5) + Theme.Px(2) * hover.Value;
        using (var b = new SolidBrush(on)) g.FillEllipse(b, x - dot, mid - dot, 2 * dot, 2 * dot);
        if (Focused && ShowFocusCues) Theme.Focus(g, new RectangleF(1, 1, Width - 3, Height - 3), Theme.Px(4));
    }
}

// Área de saturação/brilho em cima, faixa de matiz embaixo.
class ColorPicker : Control
{
    double hue, sat = 1, val = 1;
    bool onHue;
    public event EventHandler Changed;

    public ColorPicker() { DoubleBuffered = true; TabStop = false; AccessibleName = "Seletor de cor"; Cursor = Cursors.Cross; }

    public Color Value
    {
        get { return Theme.Hsv(hue, sat, val); }
        set
        {
            if (value.ToArgb() == Value.ToArgb()) return;
            double max = Math.Max(value.R, Math.Max(value.G, value.B)), min = Math.Min(value.R, Math.Min(value.G, value.B));
            if (max > min) hue = value.GetHue() / 360; // cinza não tem matiz: mantém a atual
            sat = max == 0 ? 0 : (max - min) / max;
            val = max / 255;
            Invalidate();
        }
    }

    float Ring { get { return Font.Height * 0.45f; } }
    // Recuo para o anel caber inteiro nos cantos.
    RectangleF Area { get { float m = Ring + 2; return new RectangleF(m, m, Width - 2 * m, Height - Font.Height * 1.2f - 2.6f * m); } }
    RectangleF Strip { get { float m = Ring + 2, h = Font.Height * 0.7f; return new RectangleF(m, Height - m - h / 2, Width - 2 * m, h); } }

    protected override void OnMouseDown(MouseEventArgs e) { onHue = e.Y > (Area.Bottom + Strip.Y) / 2; OnMouseMove(e); }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        double x = Math.Max(0, Math.Min(1, (e.X - Area.X) / Area.Width));
        if (onHue) hue = Math.Min(x, 0.9999);
        else { sat = x; val = 1 - Math.Max(0, Math.Min(1, (e.Y - Area.Y) / Area.Height)); }
        Invalidate();
        if (Changed != null) Changed(this, EventArgs.Empty);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(Parent.BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        RectangleF area = Area, strip = Strip, bleed = RectangleF.Inflate(area, 1, 1); // evita a repetição do gradiente na borda
        using (var path = Theme.Round(area, Theme.Px(4)))
        {
            using (var b = new LinearGradientBrush(bleed, Color.White, Theme.Hsv(hue, 1, 1), 0f)) g.FillPath(b, path);
            using (var b = new LinearGradientBrush(bleed, Color.FromArgb(0, 0, 0, 0), Color.Black, 90f)) g.FillPath(b, path);
            using (var pen = new Pen(Theme.ControlLine)) g.DrawPath(pen, path);
        }
        using (var path = Theme.Round(strip, strip.Height / 2))
        using (var b = new LinearGradientBrush(RectangleF.Inflate(strip, 1, 1), Color.Red, Color.Red, 0f))
        {
            var blend = new ColorBlend(7);
            for (int i = 0; i < 7; i++) { blend.Colors[i] = Theme.Hsv(i / 6.0, 1, 1); blend.Positions[i] = i / 6f; }
            b.InterpolationColors = blend;
            g.FillPath(b, path);
        }
        Knob(g, area.X + (float)sat * area.Width, area.Y + (float)(1 - val) * area.Height, Value);
        Knob(g, strip.X + (float)hue * strip.Width, strip.Y + strip.Height / 2, Theme.Hsv(hue, 1, 1));
    }

    void Knob(Graphics g, float x, float y, Color color)
    {
        var r = new RectangleF(x - Ring, y - Ring, 2 * Ring, 2 * Ring);
        using (var fill = new SolidBrush(color)) g.FillEllipse(fill, r);
        using (var dark = new Pen(Color.FromArgb(90, 0, 0, 0), 3.4f)) g.DrawEllipse(dark, r);
        using (var light = new Pen(Color.White, 2)) g.DrawEllipse(light, r);
    }
}

// A cena: o aparelho selecionado, aceso com a luz escolhida.
class Preview : Control
{
    public const int Leds = 5;
    static readonly double[] Period = { 6, 4.5, 3, 2, 1.2 }; // segundos por ciclo, do lento ao rápido
    static readonly Font Large = Theme.Pick(56, "Segoe Fluent Icons", "Segoe MDL2 Assets");

    public Device Device;

    public Preview() { SetStyle(Theme.Painted, true); AccessibleName = "Prévia do aparelho"; }

    public static Color LedColor(Look look, int led)
    {
        return LedColor(look.Effect.Mode, look.Color, look.Speed, look.Reverse && look.Effect.HasDirection, led, Leds, Environment.TickCount / 1000.0);
    }

    // shortcut: a forma segue os efeitos do chip, mas o ritmo é estimado; calibrar vendo as memórias reais.
    public static Color LedColor(int mode, Color color, int speed, bool reverse, int led, int leds, double seconds)
    {
        Effect effect = Effect.ByMode(mode);
        if (effect != null) mode = effect.Shape;
        double phase = seconds / Period[speed];
        double breath = 0.5 - 0.5 * Math.Cos(phase * 2 * Math.PI);
        int pos = reverse ? leds - 1 - led : led;
        double behind = ((phase * leds - pos) % leds + leds) % leds;
        double tail = Math.Max(0, 1 - behind / 4);
        switch (mode)
        {
            case 0: return Color.Black;
            case 2: return Theme.Scale(color, breath);
            case 3: return phase % 1 < 0.5 ? color : Color.Black;
            case 4: return Theme.Hsv(phase, 1, 1);
            case 5: return Theme.Hsv(phase - (double)pos / leds, 1, 1);
            case 6: return Theme.Hsv(Math.Floor(phase) / 6, 1, breath);
            case 7: return Theme.Scale(color, tail);
            case 8: return Theme.Hsv(phase / 6, 1, tail);
            case 13:
            case 14: // pontos soltos: coloridos ou na cor escolhida
                uint noise = (uint)((int)(phase * 8) * 7919 + led * 104729) * 2654435761u;
                return (noise >> 28) >= 6 ? Color.Black : mode == 14 ? color : Theme.Hsv((noise >> 8 & 0xFF) / 255.0, 1, 1);
            default: return color;
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(Parent.BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        // Fundo sempre escuro, como o interior do gabinete: luz não se lê sobre branco.
        var card = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        Theme.Fill(g, card, Theme.Px(8), Color.FromArgb(15, 15, 15), Theme.CardLine, 1);
        if (Device == null) return;
        using (var path = Theme.Round(card, Theme.Px(8)))
        {
            g.SetClip(path);
            if (Device.Look == null) Theme.Glyph(g, Theme.KindGlyph(Device.Kind), Large, ClientRectangle, Color.FromArgb(120, 120, 120));
            else DrawLit(g);
            g.ResetClip();
        }
    }

    void DrawLit(Graphics g)
    {
        var blend = new ColorBlend(Leds);
        for (int i = 0; i < Leds; i++)
        {
            blend.Colors[i] = LedColor(Device.Look, i);
            blend.Positions[i] = i / (Leds - 1f);
        }
        if (Device.Kind != "Memória")
        {
            var strip = new RectangleF(Width / 2f - Theme.Px(60), Height * 0.76f, Theme.Px(120), Theme.Px(5));
            for (int i = 16; i > 0; i--) FillBlend(g, blend, 7, RectangleF.Inflate(strip, i * Theme.Px(2), i * 1.4f * Theme.Ui), Theme.Px(30));
            FillBlend(g, blend, 255, strip, strip.Height / 2);
            Theme.Glyph(g, Theme.KindGlyph(Device.Kind), Large, new Rectangle(0, 0, Width, (int)(Height * 0.8f)), Color.FromArgb(210, 210, 210));
            return;
        }
        int sticks = Math.Max(1, Math.Min(8, Device.Parts)), slots = Math.Max(4, sticks); // poucos pentes ficam do mesmo tamanho, no centro
        float gap = Width * 0.03f, w = (Width - gap * (slots + 1)) / slots, left = (Width - sticks * (w + gap) + gap) / 2;
        float top = Height * 0.21f, bar = Height * 0.12f, body = Height * 0.48f;
        for (int s = 0; s < sticks; s++) DrawStick(g, blend, left + s * (w + gap), top, w, bar, body);
    }

    void DrawStick(Graphics g, ColorBlend blend, float x, float y, float w, float bar, float body)
    {
        var light = new RectangleF(x + w * 0.05f, y, w * 0.9f, bar);
        float top = y + bar * 0.55f, bottom = top + body, cut = body * 0.2f;

        for (int i = 16; i > 0; i--) FillBlend(g, blend, 6, RectangleF.Inflate(light, i * bar * 0.07f, i * bar * 0.085f), bar * 2); // muitas camadas fracas: brilho sem anéis

        Theme.Fill(g, new RectangleF(x + w * 0.02f, bottom - 6, w * 0.96f, bar * 0.8f + 4), 3, Color.FromArgb(22, 25, 28), Color.Black, 0);
        using (var gold = new SolidBrush(Color.FromArgb(158, 130, 70)))
            for (int i = 0; i < 30; i++)
                if (i != 16) g.FillRectangle(gold, x + w * (0.04f + i * 0.031f), bottom + bar * 0.2f, w * 0.018f, bar * 0.5f);

        using (var metal = new GraphicsPath())
        {
            metal.AddLines(new[]
            {
                new PointF(x + cut, top), new PointF(x + w - cut, top), new PointF(x + w, top + cut), new PointF(x + w, bottom - 4),
                new PointF(x + w - 4, bottom), new PointF(x + 4, bottom), new PointF(x, bottom - 4), new PointF(x, top + cut),
            });
            metal.CloseFigure();
            using (var b = new LinearGradientBrush(new RectangleF(x, top - 1, w, body + 2), Color.FromArgb(62, 65, 72), Color.FromArgb(27, 29, 33), 90f)) g.FillPath(b, metal);

            GraphicsState state = g.Save();
            g.SetClip(metal, CombineMode.Intersect);
            var glow = new RectangleF(x - 4, top, w + 8, body * 0.8f);
            FillBlend(g, blend, 120, glow, 1);
            Color dark = Color.FromArgb(34, 36, 41);
            using (var fade = new LinearGradientBrush(RectangleF.Inflate(glow, 0, 1), Color.FromArgb(0, dark), dark, 90f)) g.FillRectangle(fade, glow);
            using (var rest = new SolidBrush(dark)) g.FillRectangle(rest, x - 4, glow.Bottom - 1, w + 8, body);
            using (var facet = new SolidBrush(Color.FromArgb(34, 0, 0, 0)))
                g.FillPolygon(facet, new[]
                {
                    new PointF(x, bottom), new PointF(x, top + body * 0.74f), new PointF(x + w * 0.52f, top + body * 0.74f),
                    new PointF(x + w * 0.66f, top + body * 0.42f), new PointF(x + w, top + body * 0.42f), new PointF(x + w, bottom),
                });
            g.Restore(state);
            using (var edge = new Pen(Color.FromArgb(40, 255, 255, 255))) g.DrawPath(edge, metal);
        }
        using (var font = new Font("Segoe UI", bar * 0.72f, FontStyle.Bold | FontStyle.Italic, GraphicsUnit.Pixel))
        using (var ink = new SolidBrush(Color.FromArgb(222, 225, 230)))
            g.DrawString(Device.Brand ?? "", font, ink, x + w * 0.06f, top + body * 0.36f);

        Theme.Fill(g, light, bar / 2, Color.FromArgb(46, 49, 54), Color.Black, 0);
        FillBlend(g, blend, 255, light, bar / 2);
        // Brilho do difusor
        Theme.Fill(g, new RectangleF(light.X + bar * 0.4f, light.Y + bar * 0.16f, light.Width - bar * 0.8f, bar * 0.2f), bar * 0.1f, Color.FromArgb(48, 255, 255, 255), Color.Black, 0);
    }

    // Preto vira transparente, para o LED apagado mostrar o difusor e não uma mancha.
    static void FillBlend(Graphics g, ColorBlend blend, int alpha, RectangleF r, float radius)
    {
        var tinted = new ColorBlend(blend.Colors.Length) { Positions = blend.Positions };
        for (int i = 0; i < blend.Colors.Length; i++)
        {
            Color c = blend.Colors[i];
            int max = Math.Max(c.R, Math.Max(c.G, c.B));
            if (max > 0) tinted.Colors[i] = Color.FromArgb(alpha * max / 255, c.R * 255 / max, c.G * 255 / max, c.B * 255 / max);
            else tinted.Colors[i] = Color.Transparent;
        }
        using (var path = Theme.Round(r, radius))
        using (var b = new LinearGradientBrush(RectangleF.Inflate(r, 1, 1), Color.Black, Color.Black, 0f))
        {
            b.InterpolationColors = tinted;
            g.FillPath(b, path);
        }
    }
}
