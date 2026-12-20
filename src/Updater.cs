// SPDX-License-Identifier: GPL-2.0-or-later
using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;

// Atualiza pelo GitHub Releases: publique com release.ps1, que anexa o LedController.exe e o LedController.exe.sha256.
static class Updater
{
    public const string Repo = "luanwolf/LedController";

    // A página da última release redireciona para ".../releases/tag/v0.3.1". A API daria o mesmo, mas só aceita 60 consultas
    // por hora por IP, e muitas operadoras dividem um IP entre vários clientes.
    static Version Latest()
    {
        var ask = (HttpWebRequest)WebRequest.Create("https://github.com/" + Repo + "/releases/latest");
        ask.AllowAutoRedirect = false;
        ask.UserAgent = "LedController";
        ask.Timeout = 30000;
        using (WebResponse answer = ask.GetResponse()) return FromTag(answer.Headers["Location"]);
    }

    public static Version FromTag(string url) { return new Version(url.Substring(url.LastIndexOf("/tag/v") + 6)); }

    public static bool HashMatches(byte[] data, string sha256)
    {
        using (var sha = SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "")
                .Equals(sha256, StringComparison.OrdinalIgnoreCase);
    }

    // O Windows deixa renomear um exe em uso, mas não sobrescrever.
    public static void Swap(string exe, byte[] data)
    {
        File.WriteAllBytes(exe + ".new", data);
        File.Delete(exe + ".old");
        File.Move(exe, exe + ".old");
        try { File.Move(exe + ".new", exe); }
        catch { File.Move(exe + ".old", exe); throw; }
    }

    // A versão publicada, se for mais nova que current; senão null. Lança exceção se não deu para consultar.
    public static Version Newer(Version current)
    {
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        Version latest = Latest();
        return latest > current ? latest : null;
    }

    // Troca o exe pela versão latest. Retorna null se deu certo, ou a mensagem a exibir.
    public static string Install(string exe, Version latest)
    {
        try
        {
            // A atualização automática pode já ter trocado o exe: aí só falta reabrir.
            if (new Version(FileVersionInfo.GetVersionInfo(exe).FileVersion) >= latest) return null;
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            using (var web = new WebClient())
            {
                string url = "https://github.com/" + Repo + "/releases/download/v" + latest + "/LedController.exe";
                string sha256 = web.DownloadString(url + ".sha256").Trim();
                byte[] data = web.DownloadData(url);
                if (!HashMatches(data, sha256)) return "O arquivo baixado veio com erro e não foi instalado";
                Swap(exe, data);
                return null;
            }
        }
        catch (Exception) { return "Não foi possível baixar a atualização"; }
    }

    // Atualização automática, ao abrir. Retorna a mensagem a exibir.
    public static string Run(string exe, Version current)
    {
        try
        {
            Version latest = Newer(current);
            if (latest == null) return "Você tem a versão mais recente";
            return Install(exe, latest) ?? "Versão " + latest + " baixada. Clique em Procurar para reabrir com ela";
        }
        catch (Exception) { return "Não foi possível buscar atualização"; }
    }
}
