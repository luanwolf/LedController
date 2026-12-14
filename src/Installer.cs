// SPDX-License-Identifier: GPL-2.0-or-later
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

// Instalação por usuário, sem administrador: o exe vai para %LOCALAPPDATA%\Programs\LedController,
// ganha atalho no Menu Iniciar e aparece em Configurações > Aplicativos instalados.
static class Installer
{
    public const string Publisher = "Heyash Softwares"; // Aplicativos instalados e Gerenciador de Tarefas
    static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\LedController");
    static readonly string Exe = Path.Combine(Dir, "LedController.exe");
    static readonly string Shortcut = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "LED Controller.lnk");
    const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\LedController";

    public static bool IsInstalledCopy { get { return string.Equals(Path.GetFullPath(Application.ExecutablePath), Exe, StringComparison.OrdinalIgnoreCase); } }

    // Um download antigo não pode substituir a cópia que já se atualizou.
    public static bool Keeps(string installed, Version mine)
    {
        Version version;
        return Version.TryParse(installed, out version) && version > mine;
    }

    // Copia este exe para a pasta do app e abre de lá. false se não deu: nesse caso o app roda de onde está.
    public static bool InstallAndOpen(string[] args)
    {
        try
        {
            if (!File.Exists(Exe) || !Keeps(FileVersionInfo.GetVersionInfo(Exe).FileVersion, MainForm.AppVersion))
            {
                Directory.CreateDirectory(Dir);
                File.Copy(Application.ExecutablePath, Exe, true);
            }
            using (Process.Start(new ProcessStartInfo(Exe, string.Join(" ", args)) { UseShellExecute = false, WorkingDirectory = Dir })) return true;
        }
        catch (Exception) { return false; } // pasta bloqueada ou exe instalado em uso
    }

    // Roda a cada abertura da cópia instalada, para a versão mostrada e o início com o Windows ficarem em dia.
    public static void Register()
    {
        try
        {
            if (!File.Exists(Shortcut)) CreateShortcut();
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(UninstallKey))
            {
                k.SetValue("DisplayName", "LED Controller");
                k.SetValue("DisplayVersion", MainForm.AppVersion.ToString(3));
                k.SetValue("Publisher", Publisher);
                k.SetValue("DisplayIcon", Exe);
                k.SetValue("InstallLocation", Dir);
                k.SetValue("UninstallString", "\"" + Exe + "\" --uninstall");
                k.SetValue("EstimatedSize", (int)(new FileInfo(Exe).Length / 1024));
                k.SetValue("NoModify", 1);
                k.SetValue("NoRepair", 1);
            }
            if (MainForm.Startup) MainForm.Startup = true; // pode apontar para a pasta de onde o app foi aberto antes
        }
        catch (Exception) { } // sem atalho ou sem entrada, o app funciona igual
    }

    // Pergunta antes. Chamar Remove só depois de fechar a janela principal, que salva as configurações ao sair.
    public static bool ConfirmRemove(IWin32Window owner)
    {
        using (var ask = new Ask("Remover o LED Controller?", "O app fecha e sai do computador, junto com o atalho e as suas configurações.\n\n"
            + "A luz que já está nos aparelhos não muda. O driver PawnIO, se estiver instalado, continua: remova à parte em Aplicativos instalados.", 226, "Remover", "Cancelar"))
            return ask.ShowDialog(owner) == DialogResult.OK;
    }

    public static void Remove()
    {
        MainForm.Startup = false;
        try { File.Delete(Shortcut); } catch (Exception) { }
        Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false);
        Registry.CurrentUser.DeleteSubKeyTree(MainForm.SettingsKey.Substring(@"HKEY_CURRENT_USER\".Length), false);
        // O exe não apaga a si mesmo enquanto roda: um cmd oculto espera o app fechar.
        Process.Start(new ProcessStartInfo("cmd.exe", "/c ping 127.0.0.1 -n 3 >nul & rmdir /s /q \"" + Dir + "\"")
        {
            CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath(), // dentro da pasta ela não sairia
        }).Dispose();
    }

    // Atalho .lnk pelo WScript.Shell, que vem em todo Windows.
    static void CreateShortcut()
    {
        Type type = Type.GetTypeFromProgID("WScript.Shell");
        object shell = Activator.CreateInstance(type), link = null;
        try
        {
            link = type.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { Shortcut });
            Type t = link.GetType();
            t.InvokeMember("TargetPath", BindingFlags.SetProperty, null, link, new object[] { Exe });
            t.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, link, new object[] { Dir });
            t.InvokeMember("Description", BindingFlags.SetProperty, null, link, new object[] { "Cor e efeito dos LEDs das memórias e do teclado" });
            t.InvokeMember("Save", BindingFlags.InvokeMethod, null, link, null);
        }
        finally
        {
            if (link != null) Marshal.ReleaseComObject(link);
            Marshal.ReleaseComObject(shell);
        }
    }
}
