// SPDX-License-Identifier: GPL-2.0-or-later
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

// Janela pequena no visual do app: título, texto e dois botões.
class Dialog : Form
{
    protected const int PageWidth = 520;
    protected readonly FluentButton ok = new FluentButton { Main = true }, cancel = new FluentButton { DialogResult = DialogResult.Cancel };

    protected Dialog(string title, int height)
    {
        AutoScaleMode = AutoScaleMode.None;
        Font = Theme.Body;
        Text = "LED Controller";
        ClientSize = new Size(Theme.Px(PageWidth + 48), Theme.Px(height));
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Theme.Back;
        ForeColor = Theme.Text;
        Icon = MainForm.AppIcon();
        MainForm.Place(this, new Label { Text = title, Font = Theme.Title, UseMnemonic = false }, 20, 16, PageWidth, 38);
        MainForm.Place(this, cancel, PageWidth + 24 - 120, height - 54, 120, 34);
        MainForm.Place(this, ok, PageWidth + 24 - 120 - 8 - 170, height - 54, 170, 34);
        AcceptButton = ok;
        CancelButton = cancel;
    }

    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); MainForm.ThemeTitleBar(this); }
}

// Pergunta com um texto e dois botões.
class Ask : Dialog
{
    public Ask(string title, string message, int height, string yes, string no) : base(title, height)
    {
        MainForm.Place(this, new Muted { Text = message }, 22, 66, PageWidth, height - 132);
        ok.Text = yes;
        ok.DialogResult = DialogResult.OK;
        cancel.Text = no;
        if (MainForm.ActiveForm == null) StartPosition = FormStartPosition.CenterScreen;
    }
}

// Aparece uma vez, antes de instalar, de ler o computador ou de acessar a internet.
static class Consent
{
    const string Message =
        "Para encontrar os LEDs, o LED Controller precisa ver quais peças este computador tem: memórias, placa-mãe, placa de vídeo, discos e aparelhos USB.\n\n"
        + "Ele lê só o nome, o modelo e o código de cada peça. Não abre seus arquivos e não guarda número de série, nome do computador nem nome de usuário.\n\n"
        + "Essas informações ficam no seu computador e não são compartilhadas com terceiros. Se um dia você pedir suporte a um aparelho pelo GitHub, o app mostra o texto antes de abrir a página.\n\n"
        + "O app usa a internet para procurar versões novas no GitHub. Você pode desligar isso em Opções.\n\n"
        + "Ao continuar, ele será instalado na sua pasta de programas, com um atalho no Menu Iniciar. Para remover, use os Aplicativos instalados do Windows.";

    public static Ask Window() { return new Ask("Antes de começar", Message, 372, "Entendi, continuar", "Sair"); }

    public static bool Given()
    {
        if (MainForm.Read("Consent", 0, 1) == 1) return true;
        using (Ask ask = Window()) if (ask.ShowDialog() != DialogResult.OK) return false;
        Registry.SetValue(MainForm.SettingsKey, "Consent", 1);
        return true;
    }
}

// Pedido de suporte: mostra tudo o que vai no texto e abre o formulário do GitHub já preenchido.
class SupportRequest : Dialog
{
    [DllImport("uxtheme", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr window, string app, string ids);

    const int MaxUrl = 8000; // acima disso o GitHub recusa o endereço

    readonly List<Device> choices; // o último item da lista, sem Device, é "outro aparelho"
    readonly string report;
    readonly TextBox text = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BorderStyle = BorderStyle.FixedSingle, AccessibleName = "Texto do pedido" };
    Device chosen;

    public SupportRequest(List<Device> devices, Device selected, bool amd) : base("Pedir suporte a um aparelho", 530)
    {
        choices = devices.FindAll(d => d.Target == null);
        report = Scanner.Report(devices, amd);
        var pick = new DropButton("Aparelho", choices.Select(d => d.Kind + ": " + d.Name).Concat(new[] { "Outro, que não apareceu na busca" }));
        MainForm.Place(this, new Muted { Text = "Qual aparelho?" }, 22, 64, PageWidth, 20);
        MainForm.Place(this, pick, 24, 88, PageWidth, 34);
        MainForm.Place(this, new Muted { Text = "É isto que vai no pedido:" }, 22, 136, PageWidth, 20);
        text.BackColor = Theme.Control;
        text.ForeColor = Theme.Text;
        text.HandleCreated += (s, e) => SetWindowTheme(text.Handle, Theme.Dark ? "DarkMode_Explorer" : "Explorer", null);
        MainForm.Place(this, text, 24, 160, PageWidth, 250);
        MainForm.Place(this, new Muted { Text = "O GitHub recebe este texto assim que a página abre, mas o pedido só fica público depois que você enviar. Você precisa de uma conta lá e completa a marca e o modelo na página." }, 22, 420, PageWidth, 44);
        pick.Picked += i => { pick.Index = i; Choose(i); };
        int index = choices.IndexOf(selected);
        pick.Index = index < 0 ? choices.Count : index;
        Choose(index < 0 ? choices.Count : index);
        ok.Text = "Abrir no GitHub";
        ok.Click += (s, e) => Open();
        cancel.Text = "Cancelar";
        ActiveControl = pick;
    }

    void Choose(int index)
    {
        chosen = index < choices.Count ? choices[index] : null;
        text.Text = Body(chosen, chosen == null || chosen.Id == null ? null : Keyboard.Interfaces(chosen.Id), report);
    }

    public static string Body(Device d, List<string> hid, string report)
    {
        string head = d == null ? "Pedido: aparelho que não apareceu na busca\r\n" : "Pedido: " + d.Kind + ": " + d.Name + (d.Id == null ? "" : " [" + d.Id + "]") + "\r\n";
        if (hid != null && hid.Count > 0) head += "Interfaces HID (página/uso, bytes de entrada/saída/feature):\r\n" + string.Concat(hid.Select(x => "- " + x + "\r\n"));
        return head + "Windows " + Environment.OSVersion.Version.ToString(3) + "\r\n\r\n" + report;
    }

    // Os nomes dos campos são os "id" de .github/ISSUE_TEMPLATE/aparelho.yml.
    public static string Url(Device d, string body)
    {
        string url = "https://github.com/" + Updater.Repo + "/issues/new?template=aparelho.yml&title=" + Uri.EscapeDataString("Suporte: " + (d == null ? "" : d.Name));
        return body == null ? url : url + "&relatorio=" + Uri.EscapeDataString(body);
    }

    void Open()
    {
        string url = Url(chosen, text.Text);
        try
        {
            if (url.Length <= MaxUrl && TryStart(url)) { DialogResult = DialogResult.OK; return; }
            // Muitas peças: o texto vai pela área de transferência.
            Clipboard.SetText(text.Text);
            if (!TryStart(Url(chosen, null))) throw new Win32Exception();
            MessageBox.Show(this, "O relatório ficou grande demais para abrir já preenchido, então o texto foi copiado. Cole no campo Relatório com Ctrl+V.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            DialogResult = DialogResult.OK;
        }
        catch (ExternalException) // Win32Exception também cai aqui
        {
            MessageBox.Show(this, "Não foi possível abrir o navegador. Abra github.com/" + Updater.Repo + "/issues e cole o texto do pedido.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    static bool TryStart(string url)
    {
        try { using (Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })) return true; }
        catch (Win32Exception) { return false; }
    }
}
