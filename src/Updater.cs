// SPDX-License-Identifier: GPL-2.0-or-later
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Web.Script.Serialization;

// Atualiza pelo GitHub Releases: publique uma release com tag "v0.2.0" e o LedController.exe anexado.
static class Updater
{
    public const string Repo = "luanwolf/LedController";

    public class Release { public Version Version; public string Url, Sha256; }

    public static Release Parse(string json)
    {
        var root = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(json);
        var release = new Release { Version = new Version(((string)root["tag_name"]).TrimStart('v')) };
        foreach (Dictionary<string, object> asset in (IEnumerable)root["assets"])
            if ((string)asset["name"] == "LedController.exe")
            {
                release.Url = (string)asset["browser_download_url"];
                release.Sha256 = ((string)asset["digest"]).Replace("sha256:", "");
            }
        return release;
    }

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

    // Retorna a mensagem a exibir.
    public static string Run(string exe, Version current)
    {
        try
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            using (var web = new WebClient())
            {
                web.Headers["User-Agent"] = "LedController";
                Release release = Parse(web.DownloadString("https://api.github.com/repos/" + Repo + "/releases/latest"));
                if (release.Version <= current || release.Url == null) return "Você tem a versão mais recente";
                web.Headers["User-Agent"] = "LedController";
                byte[] data = web.DownloadData(release.Url);
                if (!HashMatches(data, release.Sha256)) return "Atualização recusada: arquivo corrompido";
                Swap(exe, data);
                return "Versão " + release.Version + " pronta: reabra o app";
            }
        }
        catch (Exception) { return "Não foi possível buscar atualização"; }
    }
}
