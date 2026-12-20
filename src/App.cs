// SPDX-License-Identifier: GPL-2.0-or-later
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("LED Controller")]
[assembly: AssemblyProduct("LED Controller")]
[assembly: AssemblyCompany(Installer.Publisher)]
[assembly: AssemblyCopyright("© 2026 Heyash Softwares. GPL-2.0-or-later")]
[assembly: AssemblyVersion("0.3.5")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

static class Program
{
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string name);
    [DllImport("user32")] static extern bool PostMessage(IntPtr window, int message, IntPtr w, IntPtr l);

    public static readonly int ShowMessage = RegisterWindowMessage("LedController.Show"), RemoveMessage = RegisterWindowMessage("LedController.Remove");

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "--apply") return ApplyFromArgs(args);
        if (args.Length > 0 && args[0] == "--scan") return PawnIo.Use(Ene.Scan);

        bool first, remove = Array.IndexOf(args, "--uninstall") >= 0;
        using (var mutex = new Mutex(false, "LedController"))
        {
            // --updated: a versão anterior ainda está fechando depois de se atualizar.
            try { first = mutex.WaitOne(Array.IndexOf(args, "--updated") >= 0 ? 10000 : 0); }
            catch (AbandonedMutexException) { first = true; }
            if (!first)
            {
                PostMessage((IntPtr)0xFFFF, remove ? RemoveMessage : ShowMessage, IntPtr.Zero, IntPtr.Zero);
                return 0;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Theme.Dark = MainForm.Read("Dark", 1, 1) == 1;
            Theme.ReadAccent();
            if (remove)
            {
                if (Installer.ConfirmRemove(null)) Installer.Remove();
                return 0;
            }
            if (!Consent.Given()) return 0;
            if (Installer.IsInstalledCopy) Installer.Register();
            else
            {
                mutex.ReleaseMutex(); // a cópia instalada precisa ser a primeira instância
                if (Installer.InstallAndOpen(args)) return 0;
                mutex.WaitOne(0);
            }
            Application.Run(new MainForm(Array.IndexOf(args, "--tray") >= 0));
            return 0;
        }
    }

    // Processo elevado e curto: --apply aparelho modo velocidade sentido #RRGGBB. O resultado volta no código de saída.
    static int ApplyFromArgs(string[] a)
    {
        Look look = a.Length == 6 ? Look.Parse(string.Join(" ", a, 2, 4)) : null;
        if (look == null) return PawnIo.BusError;
        switch (a[1])
        {
            case "memoria": return PawnIo.Apply(look);
            case "ssd": return Spectrix.Apply(look);
            case "teclado": return Array.IndexOf(Effect.Keyboard, look.Effect) < 0 ? PawnIo.BusError : Keyboard.Apply(look);
            case "mouse": return Array.IndexOf(Effect.Mouse, look.Effect) < 0 ? PawnIo.BusError : Mouse.Apply(look);
            default: return PawnIo.BusError;
        }
    }
}

class MainForm : Form
{
    public const string SettingsKey = @"HKEY_CURRENT_USER\Software\LedController";
    const string RunKey = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run";
    const int PageWidth = 704, WindowWidth = 1040, WindowHeight = 692;
    static readonly int[] Swatches = { 0xFF0000, 0xFF6A00, 0xFFD000, 0x00FF40, 0x00D0FF, 0x0040FF, 0xFF00A0, 0xFFFFFF };
    static readonly string[] Paces = { "Muito lenta", "Lenta", "Média", "Rápida", "Muito rápida" };

    // Navegação
    readonly Panel rail = new Panel(), indicator = new Panel();
    readonly DeviceList list = new DeviceList();
    readonly Label railTitle = new Label { Text = "Aparelhos", TextAlign = ContentAlignment.MiddleLeft, AutoSize = false };
    readonly NavButton fold = new NavButton { Glyph = "", AccessibleName = "Recolher ou expandir a navegação" },
        search = new NavButton { Text = "Buscar aparelhos", Glyph = "" }, options = new NavButton { Text = "Opções", Glyph = "" };
    readonly List<NavDevice> rows = new List<NavDevice>();
    readonly ToolTip tips = new ToolTip();
    readonly Tween foldMove, pageMove, indicatorMove;

    // Página do aparelho
    readonly Panel devicePage = new Panel(), optionsPage = new Panel();
    readonly Label title = new Label { UseMnemonic = false, AutoEllipsis = true };
    readonly Muted subtitle = new Muted { AutoEllipsis = true }, status = new Muted();
    readonly TextBox name = new TextBox { MaxLength = 60, AccessibleName = "Nome do aparelho" };
    readonly Field nameField;
    readonly FluentButton rename = new FluentButton { Text = "Renomear" };
    readonly Preview preview = new Preview();
    readonly InfoCard advice = new InfoCard();
    readonly Stack editor = new Stack();
    readonly DropButton effect = new DropButton("Efeito", Effect.All.Select(x => x.Name));
    readonly ColorPicker picker = new ColorPicker();
    readonly TextBox hex = new TextBox();
    readonly Slider speed = new Slider();
    readonly Toggle reverse = new Toggle();
    readonly List<Swatch> swatches = new List<Swatch>();
    readonly SettingCard colorCard, speedCard, reverseCard;
    readonly FluentButton apply = new FluentButton { Main = true }, verify = new FluentButton { Text = "Verificar memórias" }, request = new FluentButton { Text = "Pedir suporte" };

    // Página de opções
    readonly Toggle dark = new Toggle(), motion = new Toggle(), startup = new Toggle(), toTray = new Toggle(), closeToTray = new Toggle(), autoUpdate = new Toggle();
    readonly FluentButton copyAll = new FluentButton { Text = "Copiar", AccessibleName = "Copiar relatório da busca" }, requestAny = new FluentButton { Text = "Pedir" };
    readonly FluentButton removeApp = new FluentButton { Text = "Remover", AccessibleName = "Remover o app" };
    readonly FluentButton checkNow = new FluentButton { Text = "Procurar", AccessibleName = "Procurar atualização" };
    readonly SettingCard reportCard, versionCard;

    readonly NotifyIcon tray = new NotifyIcon();
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 33 };
    List<Device> devices = new List<Device>();
    Device current;
    bool startHidden, loading = true, filling, busy, showOptions, folded, colorOpen, renaming, leaving;
    bool? amd;

    [DllImport("dwmapi")] static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
    [DllImport("psapi")] static extern bool EmptyWorkingSet(IntPtr process);

    public MainForm(bool startHidden)
    {
        this.startHidden = startHidden;
        Theme.ReadAccent();
        SuspendLayout();
        AutoScaleMode = AutoScaleMode.None; // toda medida passa por Theme.Px
        Font = Theme.Body;
        DoubleBuffered = true;
        Text = "LED Controller";
        ClientSize = new Size(Theme.Px(WindowWidth), Theme.Px(WindowHeight));
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;

        Place(this, rail, 0, 0, Nav.Open, WindowHeight);
        Place(rail, indicator, 4, 0, 3, 16);
        Place(rail, fold, 4, 6, 40, Nav.Item);
        Place(rail, railTitle, 45, 6, 200, Nav.Item);
        Place(rail, list, 4, 50, Nav.Open - 4, WindowHeight - 50 - 88);
        Place(rail, search, 4, WindowHeight - 82, Nav.Open - 8, Nav.Item);
        Place(rail, options, 4, WindowHeight - 42, Nav.Open - 8, Nav.Item);
        railTitle.Font = Theme.Strongly;
        foldMove = new Tween(this, 220, LayoutRail);
        indicatorMove = new Tween(this, 200, y => indicator.Top = (int)y);
        pageMove = new Tween(this, 200, y => devicePage.Top = optionsPage.Top = (int)y);
        fold.Click += (s, e) => { folded = !folded; foldMove.To(folded ? 0 : 1); SaveSettings(); };
        search.Click += async (s, e) => await Search(null);
        options.Click += (s, e) => ShowOptions();

        Place(this, devicePage, 0, 0, PageWidth, WindowHeight);
        Place(this, optionsPage, 0, 0, PageWidth, WindowHeight);

        Place(devicePage, title, -4, 12, 596, 36);
        name.Font = Theme.Strongly;
        Place(devicePage, nameField = new Field(name) { Visible = false }, 0, 13, 592, 34);
        Place(devicePage, rename, 604, 13, 101, 34);
        rename.Click += (s, e) => { if (renaming) EndRename(true); else StartRename(); };
        name.KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; EndRename(false); } };
        title.Font = Theme.Title;
        Place(devicePage, subtitle, -1, 50, PageWidth, 22);
        Place(devicePage, preview, 0, 82, PageWidth, 152);
        Place(devicePage, editor, 0, 246, PageWidth, 386);
        Place(devicePage, advice, 0, 246, PageWidth, 300);

        effect.Picked += i => Edit(look => look.Effect = current.Effects[i], null);
        editor.Controls.Add(new SettingCard("", "Efeito", null, effect));
        colorCard = new SettingCard("", "Cor", null, new Chevron());
        colorCard.Expands(162);
        colorCard.Toggled += (s, e) => { colorOpen = colorCard.Open; SaveSettings(); };
        BuildColor();
        editor.Controls.Add(colorCard);
        speed.Maximum = 4;
        speed.Size = new Size(Theme.Px(200), Theme.Px(32));
        speed.ValueChanged += (s, e) => Edit(look => look.Speed = speed.Value, speed);
        editor.Controls.Add(speedCard = new SettingCard("", "Velocidade", null, speed));
        reverse.CheckedChanged += (s, e) => Edit(look => look.Reverse = reverse.Checked, reverse);
        editor.Controls.Add(reverseCard = new SettingCard("", "Inverter direção", null, reverse));

        status.TextAlign = ContentAlignment.MiddleLeft;
        Place(devicePage, status, -1, 644, 360, 38);
        Place(devicePage, verify, 364, 646, 164, 34);
        Place(devicePage, apply, 532, 646, 173, 34);
        Place(devicePage, request, 532, 646, 173, 34);
        apply.Click += ApplyClicked;
        verify.Click += VerifyClicked;
        request.Click += (s, e) => RequestSupport();
        AcceptButton = apply;

        var heading = new Label { Text = "Opções", Font = Theme.Title };
        Place(optionsPage, heading, -4, 12, PageWidth, 36);
        var cards = new Stack();
        Place(optionsPage, cards, 0, 66, PageWidth, 560);
        cards.Controls.Add(Switch("", "Tema escuro", null, dark));
        cards.Controls.Add(Switch("", "Animações", "Transições ao navegar, abrir e recolher", motion));
        cards.Controls.Add(Switch("", "Iniciar com o Windows", null, startup));
        cards.Controls.Add(Switch("", "Minimizar para a bandeja", "O app continua aberto ao lado do relógio", toTray));
        cards.Controls.Add(Switch("", "Fechar para a bandeja", "Para sair, use o ícone ao lado do relógio", closeToTray));
        cards.Controls.Add(Switch("", "Atualizar sozinho", null, autoUpdate));
        requestAny.Size = new Size(Theme.Px(100), Theme.Px(34));
        requestAny.Click += (s, e) => RequestSupport();
        cards.Controls.Add(new SettingCard("", "Pedir suporte a um aparelho", "Abre um pedido no GitHub já preenchido", requestAny));
        copyAll.Size = requestAny.Size;
        copyAll.Click += (s, e) => reportCard.Value = CopyReport();
        cards.Controls.Add(reportCard = new SettingCard("", "Relatório da busca", "Copia tudo o que foi encontrado, até as peças sem LED", copyAll));
        checkNow.Size = requestAny.Size;
        checkNow.Click += (s, e) => CheckNow();
        cards.Controls.Add(versionCard = new SettingCard("", "Versão " + AppVersion.ToString(3), "Software livre (GPL-2.0-or-later), feito com base no OpenRGB", checkNow));
        if (Installer.IsInstalledCopy)
        {
            removeApp.Size = requestAny.Size;
            removeApp.Click += (s, e) => RemoveApp();
            cards.Controls.Add(new SettingCard("\ue74d", "Remover o app", "Apaga o app, o atalho e as configurações", removeApp));
        }
        dark.CheckedChanged += (s, e) => { Theme.Dark = dark.Checked; ApplyTheme(); SaveSettings(); };
        motion.CheckedChanged += (s, e) => { Tween.Enabled = motion.Checked; SaveSettings(); };
        startup.CheckedChanged += StartupChanged;
        toTray.CheckedChanged += (s, e) => SaveSettings();
        closeToTray.CheckedChanged += (s, e) => SaveSettings();
        autoUpdate.CheckedChanged += (s, e) => { SaveSettings(); CheckUpdate(); };

        tray.Text = "LED Controller";
        Icon = AppIcon();
        tray.Icon = new Icon(Icon, SystemInformation.SmallIconSize);
        tray.ContextMenu = new ContextMenu(new[]
        {
            new MenuItem("Abrir", (s, e) => Restore()) { DefaultItem = true },
            new MenuItem("Sair", (s, e) => { leaving = true; Close(); }),
        });
        tray.DoubleClick += (s, e) => Restore();
        timer.Tick += (s, e) =>
        {
            // Durante uma transição a prévia espera: o movimento fica liso.
            if (Tween.Running == 0 && devicePage.Visible && current != null && current.Look != null && current.Look.Effect.Shape > 1) preview.Invalidate();
        };

        LoadSettings();
        ShowDevice(null);
        title.Text = "Buscando aparelhos…";
        advice.Visible = false;
        foldMove.Jump(folded ? 0 : 1);
        colorCard.Expand(colorOpen, false);
        ResumeLayout(true);
    }

    public static Icon AppIcon() { return new Icon(Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico")); }

    public static Version AppVersion { get { return Assembly.GetExecutingAssembly().GetName().Version; } }

    // Medidas em 96 dpi, ajustadas à escala da tela.
    public static void Place(Control parent, Control child, int x, int y, int w, int h)
    {
        child.SetBounds(Theme.Px(x), Theme.Px(y), Theme.Px(w), Theme.Px(h));
        parent.Controls.Add(child);
    }

    static SettingCard Switch(string glyph, string name, string description, Toggle toggle)
    {
        var card = new SettingCard(glyph, name, description, toggle) { Value = "Desativado" };
        toggle.CheckedChanged += (s, e) => card.Value = toggle.Checked ? "Ativado" : "Desativado";
        return card;
    }

    void BuildColor()
    {
        int top = SettingCard.Header;
        Place(colorCard, picker, 8, top + 4, 316, 154);
        picker.Changed += (s, e) => Edit(look => look.Color = picker.Value, picker);
        for (int i = 0; i < Swatches.Length; i++)
        {
            Color c = Color.FromArgb(255, Color.FromArgb(Swatches[i]));
            var b = new Swatch { Color = c, AccessibleName = "Cor " + Look.Hex(c) };
            b.Click += (s, e) => Edit(look => look.Color = c, null);
            swatches.Add(b);
            Place(colorCard, b, 344 + i * 43, top + 14, 38, 38);
        }
        Place(colorCard, new Muted { Text = "Código hexadecimal" }, 342, top + 72, 200, 20);
        hex.MaxLength = 7;
        hex.AccessibleName = "Cor em hexadecimal";
        hex.TextChanged += (s, e) => { Color c; if (Look.TryHex(hex.Text, out c)) Edit(look => look.Color = c, hex); };
        Place(colorCard, new Field(hex), 344, top + 95, 150, 34);
    }

    // t: 0 recolhida, 1 aberta. A página desliza junto e fica sempre centralizada no espaço que sobra.
    void LayoutRail(float t)
    {
        Nav.Amount = t;
        float width = Nav.Folded + (Nav.Open - Nav.Folded) * t;
        devicePage.Left = optionsPage.Left = Theme.Px(width + (WindowWidth - width - PageWidth) / 2);
        rail.Width = Theme.Px(width);
        railTitle.ForeColor = Theme.Mix(Theme.Back, Theme.Text, t);
        search.Width = options.Width = Theme.Px(width - 8);
        LayoutRows();
        if (t == 0 || t == 1) DescribeRows(); // as dicas mudam entre nomes visíveis e escondidos
        Update();
    }

    void LayoutRows()
    {
        list.Width = rail.Width - Theme.Px(4);
        int width = list.Width - Theme.Px(4) - (list.VerticalScroll.Visible ? SystemInformation.VerticalScrollBarWidth : 0);
        foreach (NavDevice row in rows) row.Width = width;
    }

    // O traço de destaque desliza até o item aberto.
    void PlaceIndicator(bool slide)
    {
        NavDevice row = rows.Find(r => r.Device == current);
        Control item = showOptions ? (Control)options : row;
        indicator.Visible = item != null;
        if (item == null) return;
        int y = (item == row ? list.Top : 0) + item.Top + (item.Height - indicator.Height) / 2;
        indicator.BringToFront();
        if (slide) indicatorMove.To(y); else indicatorMove.Jump(y);
    }

    void RequestSupport()
    {
        using (var dialog = new SupportRequest(devices, current, amd == true)) dialog.ShowDialog(this);
    }

    string CopyReport()
    {
        try { Clipboard.SetText(Scanner.Report(devices, amd == true)); return "Relatório copiado"; }
        catch (ExternalException) { return "Área de transferência ocupada. Tente de novo."; }
    }

    // ---- aparelhos ----

    // chips: resultado de uma verificação que acabou de ser feita, ou null para usar o que está salvo.
    async Task Search(int? chips)
    {
        if (busy) return;
        SetBusy(true);
        status.Text = "Buscando…";
        try
        {
            List<Device> found = await Task.Run(() =>
            {
                if (amd == null) amd = Scanner.IsAmd();
                return Scanner.Scan(amd.Value, name => chips ?? SavedChips(name));
            });
            if (IsDisposed) return;
            SaveLooks();
            ShowDevices(found);
            status.Text = DefaultStatus();
        }
        catch (Exception) // WMI desativado ou corrompido: a tela avisa em vez de derrubar o app
        {
            if (IsDisposed) return;
            if (devices.Count == 0) ShowDevices(devices);
            status.Text = "Não foi possível buscar os aparelhos.";
        }
        finally { if (!IsDisposed) SetBusy(false); }
    }

    static string DeviceKey(Device d) { return SettingsKey + @"\Devices\" + d.Key; }

    static int? SavedChips(string memory)
    {
        object value = Registry.GetValue(DeviceKey(new Device { Kind = "Memória", Name = memory }), "Chips", null);
        return value is int && ((int)value > 0 || (int)value == Ene.Strange) ? (int?)value : null;
    }

    // null se não há nada salvo ou se o efeito não existe neste aparelho.
    static Look SavedLook(Device d, string name)
    {
        Look look = Look.Parse(Registry.GetValue(DeviceKey(d), name, null) as string);
        return look != null && look.Speed <= d.MaxSpeed && Array.IndexOf(d.Effects, look.Effect) >= 0 ? look : null;
    }

    void StartRename()
    {
        renaming = true;
        name.Text = current.Label;
        title.Visible = false;
        nameField.Visible = true;
        rename.Text = "Salvar";
        AcceptButton = rename; // Enter salva o nome em vez de aplicar a luz
        name.Focus();
        name.SelectAll();
    }

    // Nome vazio volta ao original.
    void EndRename(bool save)
    {
        if (!renaming) return;
        renaming = false;
        if (name.Focused) rename.Focus();
        nameField.Visible = false;
        title.Visible = true;
        rename.Text = "Renomear";
        AcceptButton = apply;
        if (!save) return;
        string typed = name.Text.Trim();
        current.Alias = typed == current.Name ? "" : typed;
        Registry.SetValue(DeviceKey(current), "Alias", current.Alias);
        title.Text = current.Label;
        DescribeRows();
    }

    public void ShowDevices(List<Device> found)
    {
        EndRename(true); // antes de reler os nomes salvos
        string selected = current != null ? current.Key : Registry.GetValue(SettingsKey, "Selected", null) as string;
        devices = found;
        foreach (Device d in devices)
        {
            d.Alias = Registry.GetValue(DeviceKey(d), "Alias", null) as string;
            if (d.Target == null || d.Look != null) continue;
            d.Look = SavedLook(d, "Look") ?? (d.Target == "teclado" ? new Look { Effect = Effect.Keyboard[0] } : d.Target == "mouse" ? new Look { Effect = Effect.Mouse[0] } : OldLook());
            d.Applied = SavedLook(d, "Applied");
            if (d.Target == "mouse" && d.Applied != null) Mouse.Hold(d.Applied);
        }

        list.SuspendLayout();
        while (list.Controls.Count > 0) { tips.SetToolTip(list.Controls[0], null); list.Controls[0].Dispose(); }
        list.AutoScrollPosition = Point.Empty;
        rows.Clear();
        int y = 0;
        foreach (Device d in devices.FindAll(d => d.Listed))
        {
            var row = new NavDevice(d);
            row.CheckedChanged += (s, e) => { if (row.Checked) OpenDevice(row.Device); };
            row.LocationChanged += (s, e) => { if (row.Checked) PlaceIndicator(false); }; // rolagem da lista
            rows.Add(row);
            Place(list, row, 0, y, 40, Nav.Item);
            y += Nav.Item + 4;
        }
        list.ResumeLayout();
        LayoutRows();
        DescribeRows();

        NavDevice pick = rows.Find(r => r.Device.Key == selected) ?? rows.FirstOrDefault();
        if (showOptions) { current = pick == null ? null : pick.Device; return; }
        if (pick == null) ShowDevice(null);
        else
        {
            current = pick.Device; // a mesma página refeita não conta como navegação
            pick.Checked = true;
        }
    }

    void OpenDevice(Device device)
    {
        bool moved = device != current || showOptions;
        ShowDevice(device);
        status.Text = busy ? status.Text : DefaultStatus();
        PlaceIndicator(moved);
        if (moved) EnterPage();
    }

    void ShowDevice(Device device)
    {
        EndRename(true); // trocar de aparelho no meio da edição não perde o nome
        current = device;
        showOptions = false;
        preview.Device = device;
        title.Text = device == null ? "Nenhum aparelho com LED" : device.Label;
        subtitle.Text = device == null ? "" : device.Note + (device.Id == null ? "" : "  |  " + device.Id);
        advice.Title = device == null ? "Não há nada para ajustar" : "O app ainda não controla este aparelho";
        advice.Text = device != null ? device.Advice
            : devices.Count > 0 ? "A busca encontrou " + devices.Count + (devices.Count == 1 ? " peça" : " peças") + ", mas nenhuma com LED que o app conheça.\n\nSe alguma delas acende, clique em Pedir suporte."
            : "Clique em Buscar aparelhos. Se a lista continuar vazia, o serviço Instrumentação de Gerenciamento do Windows pode estar desativado.";
        if (device != null && device.Look != null)
        {
            apply.Text = device.Kind == "Memória" ? "Aplicar nas memórias" : "Aplicar";
            effect.SetItems(device.Effects.Select(x => x.Name));
            Fill(null);
        }
        ShowPage();
    }

    void ShowOptions()
    {
        if (showOptions) return;
        showOptions = true;
        NavDevice row = rows.Find(r => r.Device == current);
        if (row != null) row.Checked = false;
        reportCard.Value = null;
        ShowPage();
        PlaceIndicator(true);
        EnterPage();
    }

    // A página nova sobe alguns pixels ao entrar, como no app Configurações.
    void EnterPage()
    {
        if (!Visible) return;
        pageMove.Jump(Tween.Enabled ? Theme.Px(24) : 0);
        pageMove.To(0);
    }

    void ShowPage()
    {
        bool live = current != null && current.Look != null;
        rename.Visible = current != null;
        options.Selected = showOptions;
        options.Invalidate();
        editor.Visible = apply.Visible = live;
        advice.Visible = !live;
        request.Visible = !live && devices.Count > 0;
        verify.Visible = current != null && current.Kind == "Memória" && current.Support != Support.Controllable && amd == true && PawnIo.Installed;
        optionsPage.Visible = showOptions;
        devicePage.Visible = !showOptions;
        if (current == null && !showOptions) indicator.Visible = false;
        preview.Invalidate();
        UpdateTimer();
    }

    string DefaultStatus()
    {
        if (current == null || current.Look == null) return "";
        if (current.Target == "memoria" && !PawnIo.Installed) return "Falta o driver PawnIO. Sem ele, as mudanças só aparecem na prévia.";
        return current.Pending ? "Alterações ainda não aplicadas" : "";
    }

    void SetBusy(bool on)
    {
        busy = on;
        search.Enabled = apply.Enabled = verify.Enabled = !on;
    }

    // ---- edição da luz ----

    // Toda mudança passa por aqui e vale só para o aparelho selecionado.
    void Edit(Action<Look> change, object source)
    {
        if (filling || current == null || current.Look == null) return;
        change(current.Look);
        Fill(source);
        if (!busy) status.Text = DefaultStatus();
    }

    // Leva a luz do aparelho selecionado para os controles. source já mostra o valor novo.
    void Fill(object source)
    {
        Look look = current.Look;
        filling = true;
        effect.Index = Array.IndexOf(current.Effects, look.Effect);
        if (source != picker) picker.Value = look.Color;
        if (source != hex) hex.Text = Look.Hex(look.Color);
        speed.Value = Math.Min(look.Speed, speed.Maximum); // antes do limite: baixar o limite muda o valor sem avisar o desenho
        speed.Maximum = current.MaxSpeed;
        speed.Value = look.Speed;
        reverse.Checked = look.Reverse;
        foreach (Swatch s in swatches)
        {
            bool on = s.Color.ToArgb() == look.Color.ToArgb();
            if (on != s.Selected) { s.Selected = on; s.Invalidate(); }
        }
        filling = false;

        // O que o efeito não usa fica apagado, com o motivo quando ele não é óbvio.
        colorCard.Enabled = look.Effect.HasColor;
        colorCard.Description = look.Effect.HasColor || look.Effect.Shape == 0 ? null : "Este efeito usa as próprias cores";
        colorCard.Value = look.Effect.HasColor ? Look.Hex(look.Color) : null;
        colorCard.Chip = look.Color;
        bool open = colorOpen && look.Effect.HasColor;
        if (colorCard.Open != open) colorCard.Expand(open, false);
        speedCard.Enabled = look.Effect.HasSpeed;
        speedCard.Value = look.Effect.HasSpeed ? Paces[look.Speed] : null;
        reverseCard.Enabled = look.Effect.HasDirection;
        reverseCard.Value = look.Effect.HasDirection ? look.Reverse ? "Ativado" : "Desativado" : null;
        DescribeRows();
        preview.Invalidate();
    }

    void DescribeRows()
    {
        foreach (NavDevice row in rows)
        {
            row.Describe();
            tips.SetToolTip(row, row.Text + "\n" + row.AccessibleDescription);
        }
        tips.SetToolTip(search, folded ? search.Text : null);
        tips.SetToolTip(options, folded ? options.Text : null);
        tips.SetToolTip(fold, folded ? "Expandir navegação" : "Recolher navegação");
    }

    // ---- configurações ----

    public static int Read(string name, int fallback, int max)
    {
        object value = Registry.GetValue(SettingsKey, name, null);
        return value is int && (int)value >= 0 && (int)value <= max ? (int)value : fallback;
    }

    // Versões até 0.1.0 guardavam uma luz só, para o app inteiro.
    static Look OldLook()
    {
        return new Look
        {
            Effect = Effect.ByMode(Read("Mode", 5, 255)) ?? Effect.ByMode(5), Speed = Read("Speed", 2, 4), Reverse = Read("Reverse", 0, 1) == 1,
            Color = Color.FromArgb(255, Color.FromArgb(Read("Color", 0x00D0FF, 0xFFFFFF))),
        };
    }

    void LoadSettings()
    {
        dark.Checked = Read("Dark", 1, 1) == 1;
        motion.Checked = Read("Motion", 1, 1) == 1;
        toTray.Checked = Read("ToTray", 1, 1) == 1;
        closeToTray.Checked = Read("CloseToTray", 0, 1) == 1;
        autoUpdate.Checked = Read("AutoUpdate", 1, 1) == 1;
        startup.Checked = Startup;
        folded = Read("Folded", 0, 1) == 1;
        colorOpen = Read("ColorOpen", 1, 1) == 1;
        Tween.Enabled = motion.Checked;
        Theme.Dark = dark.Checked;
        loading = false;
        ApplyTheme();
        CheckUpdate();
    }

    void SaveSettings()
    {
        if (loading) return;
        Registry.SetValue(SettingsKey, "Dark", dark.Checked ? 1 : 0);
        Registry.SetValue(SettingsKey, "Motion", motion.Checked ? 1 : 0);
        Registry.SetValue(SettingsKey, "ToTray", toTray.Checked ? 1 : 0);
        Registry.SetValue(SettingsKey, "CloseToTray", closeToTray.Checked ? 1 : 0);
        Registry.SetValue(SettingsKey, "AutoUpdate", autoUpdate.Checked ? 1 : 0);
        Registry.SetValue(SettingsKey, "Folded", folded ? 1 : 0);
        Registry.SetValue(SettingsKey, "ColorOpen", colorOpen ? 1 : 0);
        if (current != null) Registry.SetValue(SettingsKey, "Selected", current.Key);
        SaveLooks();
    }

    void SaveLooks()
    {
        foreach (Device d in devices)
        {
            if (d.Look == null) continue;
            Registry.SetValue(DeviceKey(d), "Look", d.Look.ToString());
            if (d.Applied != null) Registry.SetValue(DeviceKey(d), "Applied", d.Applied.ToString());
        }
    }

    void StartupChanged(object sender, EventArgs e)
    {
        if (!loading) Startup = startup.Checked;
    }

    public static bool Startup
    {
        get { return Registry.GetValue(RunKey, "LedController", null) != null; }
        set
        {
            if (value) Registry.SetValue(RunKey, "LedController", "\"" + Application.ExecutablePath + "\" --tray");
            else using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
                if (key != null) key.DeleteValue("LedController", false);
        }
    }

    void RemoveApp()
    {
        if (!Installer.ConfirmRemove(this)) return;
        leaving = loading = true; // loading: fechar não pode gravar as configurações de novo
        Close();
        Installer.Remove();
    }

    async void CheckUpdate()
    {
        if (loading) return;
        if (!autoUpdate.Checked) { versionCard.Value = "Atualização desativada"; return; }
        versionCard.Value = "Buscando atualização…";
        string exe = Application.ExecutablePath;
        // AssemblyVersion 0.1.0 vira 0.1.0.0, que o Version considera maior que 0.1.0.
        versionCard.Value = await Task.Run(() => Updater.Run(exe, new Version(AppVersion.ToString(3))));
    }

    // Pelo botão: pergunta antes e reabre o app já atualizado.
    async void CheckNow()
    {
        checkNow.Enabled = false;
        versionCard.Value = "Buscando atualização…";
        Version current = new Version(AppVersion.ToString(3)), latest;
        try { latest = await Task.Run(() => Updater.Newer(current)); }
        catch (Exception) { latest = current; }
        if (latest == null || latest == current)
        {
            versionCard.Value = latest == null ? "Você tem a versão mais recente" : "Não foi possível buscar atualização";
            checkNow.Enabled = true;
            return;
        }
        using (var ask = new Ask("Atualizar o LED Controller?", "A versão " + latest + " está disponível. Você está usando a " + current + ".\n\n"
            + "O app baixa a versão nova, fecha e abre de novo sozinho. As suas configurações e as cores aplicadas continuam.", 210, "Atualizar", "Agora não"))
            if (ask.ShowDialog(this) != DialogResult.OK)
            {
                versionCard.Value = "Versão " + latest + " disponível";
                checkNow.Enabled = true;
                return;
            }
        versionCard.Value = "Baixando a versão " + latest + "…";
        string exe = Application.ExecutablePath, error = await Task.Run(() => Updater.Install(exe, latest));
        if (error != null)
        {
            versionCard.Value = error;
            checkNow.Enabled = true;
            return;
        }
        using (Process.Start(new ProcessStartInfo(exe, "--updated") { UseShellExecute = false })) { }
        leaving = true;
        Close();
    }

    // ---- hardware ----

    async void ApplyClicked(object sender, EventArgs e)
    {
        SaveSettings();
        Device device = current; // a seleção pode mudar enquanto o Windows pede permissão
        if (device.Target == "teclado" || device.Target == "mouse") { await ApplyKeyboard(device); return; }
        if (device.Target == "memoria" && !PawnIo.Installed)
        {
            status.Text = "Sua escolha foi salva, mas falta instalar o driver PawnIO para mudar as memórias.";
            return;
        }
        SetBusy(true);
        status.Text = "Aplicando…";
        Look sent = Look.Parse(device.Look.ToString());
        int result;
        try { result = await Elevated("--apply " + device.Target + " " + sent); }
        catch (Win32Exception)
        {
            status.Text = "Cancelado. Para mexer nas memórias, é preciso aceitar a permissão de administrador.";
            return;
        }
        finally { SetBusy(false); }

        if (result > 0)
        {
            device.Applied = sent;
            SaveLooks();
            DescribeRows();
        }
        // O resultado também diz se o chip é compatível; a lista precisa refletir isso.
        if (device.Target == "memoria" && (result == 0 || result == Ene.Strange || result > 0 && device.Support != Support.Controllable)) await Verified(device, result);
        status.Text = device.Target == "ssd" ? (result > 0 ? "Aplicado no SSD." : result == 0 ? "O SSD XPG SPECTRIX S40G não foi encontrado." : Describe(result)) : Describe(result);
    }

    // O teclado e o mouse falam por HID comum: sem driver e sem permissão de administrador.
    async Task ApplyKeyboard(Device device)
    {
        SetBusy(true);
        status.Text = "Aplicando…";
        Look sent = Look.Parse(device.Look.ToString());
        int result;
        bool mouse = device.Target == "mouse";
        try { result = await Task.Run(() => mouse ? Mouse.Apply(sent) : Keyboard.Apply(sent)); }
        finally { if (!IsDisposed) SetBusy(false); }
        if (result > 0)
        {
            device.Applied = sent;
            SaveLooks();
            if (mouse) Mouse.Hold(sent);
        }
        if (IsDisposed) return;
        DescribeRows();
        if (mouse) status.Text = result > 0 ? "Aplicado no mouse." : result == 0 ? "O mouse foi desconectado. Nada foi alterado." : "O mouse não respondeu. Feche o NGENUITY e tente de novo.";
        else status.Text = result > 0 ? "Aplicado no teclado." : result == 0 ? "O teclado foi desconectado ou não é compatível. Nada foi alterado."
            : "O teclado não respondeu. Feche o programa da Philco e tente de novo.";
    }

    async void VerifyClicked(object sender, EventArgs e)
    {
        Device device = current;
        SetBusy(true);
        status.Text = "Verificando memórias…";
        int result;
        try { result = await Elevated("--scan"); }
        catch (Win32Exception)
        {
            status.Text = "Cancelado. Para verificar, é preciso aceitar a permissão de administrador.";
            return;
        }
        finally { SetBusy(false); }
        await Verified(device, result);
        status.Text = result > 0 ? "Memórias compatíveis. Nenhum LED foi alterado." : result == Ene.Strange ? "O chip respondeu, mas a versão ainda não tem suporte." : Describe(result);
    }

    Task Verified(Device device, int result)
    {
        // Erro de acesso não diz nada sobre o chip: guardar 0 tiraria a memória da lista.
        if (result >= 0 || result == Ene.Strange) Registry.SetValue(DeviceKey(device), "Chips", result);
        return Search(result);
    }

    // Roda este mesmo exe como administrador e devolve o código de saída.
    static Task<int> Elevated(string args)
    {
        return Task.Run(() =>
        {
            using (Process p = Process.Start(new ProcessStartInfo(Application.ExecutablePath, args) { Verb = "runas", UseShellExecute = true }))
            {
                p.WaitForExit();
                return p.ExitCode;
            }
        });
    }

    static string Describe(int result)
    {
        if (result > 0) return "Aplicado em " + result + (result == 1 ? " memória." : " memórias.");
        switch (result)
        {
            case 0: return "Nenhuma memória com LED compatível foi encontrada.";
            case Ene.Strange: return "O chip de LED respondeu, mas esta versão ainda não tem suporte. Nada foi alterado.";
            case PawnIo.NoDriver: return "Falta o driver PawnIO.";
            case PawnIo.NoModule: return "Esta cópia do app foi compilada sem o módulo SmbusPIIX4.bin.";
            case PawnIo.NoAccess: return "O driver PawnIO recusou o acesso.";
            default: return "As memórias não responderam. Feche outros programas de RGB ou de monitoramento e tente de novo.";
        }
    }

    // ---- aparência ----

    void ApplyTheme()
    {
        if (loading) return;
        BackColor = Theme.Back;
        ForeColor = Theme.Text;
        railTitle.ForeColor = Theme.Mix(Theme.Back, Theme.Text, Nav.Amount);
        indicator.BackColor = Theme.Accent;
        hex.BackColor = name.BackColor = Theme.Control;
        hex.ForeColor = name.ForeColor = Theme.Text;
        list.ApplyTheme();
        if (IsHandleCreated) ThemeTitleBar(this);
        Invalidate(true);
    }

    public static void ThemeTitleBar(Form form)
    {
        int on = Theme.Dark ? 1 : 0;
        int caption = ColorTranslator.ToWin32(Theme.Back);
        DwmSetWindowAttribute(form.Handle, 20, ref on, 4);
        DwmSetWindowAttribute(form.Handle, 35, ref caption, 4); // barra de título na cor da janela
    }

    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); ThemeTitleBar(this); }

    // ---- bandeja ----

    void UpdateTimer()
    {
        timer.Enabled = Visible && WindowState != FormWindowState.Minimized;
    }

    void Sleep()
    {
        UpdateTimer();
        GC.Collect();
        EmptyWorkingSet(Process.GetCurrentProcess().Handle);
    }

    void Restore()
    {
        startHidden = false;
        Show();
        WindowState = FormWindowState.Normal;
        tray.Visible = false;
        Activate();
        UpdateTimer();
    }

    protected override void SetVisibleCore(bool value)
    {
        if (startHidden && value)
        {
            startHidden = false;
            CreateHandle(); // precisa existir para receber ShowMessage
            if (toTray.Checked) { tray.Visible = true; value = false; Sleep(); }
            else WindowState = FormWindowState.Minimized;
        }
        base.SetVisibleCore(value);
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        UpdateTimer();
        if (devices.Count == 0) await Search(null); // só na primeira vez que a janela aparece
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (loading) return;
        if (WindowState != FormWindowState.Minimized) { UpdateTimer(); return; }
        if (toTray.Checked) { tray.Visible = true; Hide(); }
        Sleep();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        SaveSettings();
        if (closeToTray.Checked && !leaving && e.CloseReason == CloseReason.UserClosing) // desligar o Windows fecha de verdade
        {
            e.Cancel = true;
            tray.Visible = true;
            Hide();
            Sleep();
            return;
        }
        tray.Visible = false;
        base.OnFormClosing(e);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == Program.ShowMessage) Restore();
        if (m.Msg == Program.RemoveMessage) { Restore(); BeginInvoke((Action)RemoveApp); }
        base.WndProc(ref m);
    }
}
