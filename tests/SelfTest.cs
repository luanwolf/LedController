// SPDX-License-Identifier: GPL-2.0-or-later
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;

// Simula pentes ENE no barramento: nenhum hardware é tocado.
class FakeStick
{
    public int Addr = 0x77, Slot, Reg;
    public Dictionary<int, int> Mem = new Dictionary<int, int>();
    public bool Saved, NoQuickRead; // NoQuickRead: só responde à leitura de registro

    public FakeStick(int slot, string version, int leds)
    {
        Slot = slot;
        for (int i = 0; i < version.Length; i++) Mem[0x1000 + i] = version[i];
        Mem[0x1C02] = leds;
    }
    public int Get(int reg) { int v; return Mem.TryGetValue(reg, out v) ? v : 0; }
}

static class SelfTest
{
    static void Check(bool ok, string what)
    {
        if (!ok) throw new Exception("FALHOU: " + what);
        Console.WriteLine("ok  " + what);
    }

    static SmbusXfer Bus(List<FakeStick> sticks, List<int> written)
    {
        return (addr, read, cmd, protocol, data) =>
        {
            if (!read) written.Add(addr);
            if (read && addr >= 0x50 && addr <= 0x57) return 0x23; // SPD responde a leitura
            int result = -1;
            foreach (FakeStick s in sticks.FindAll(x => x.Addr == addr))
            {
                if (s.NoQuickRead && read && protocol == 1) continue;
                result = 0;
                if (read && protocol == 2 && cmd >= 0xA0 && cmd < 0xB0) result = cmd - 0xA0;
                else if (read && protocol == 2 && cmd == 0x81) result = s.Get(s.Reg);
                else if (!read && cmd == 0x00) s.Reg = (data & 0xFF) << 8 | data >> 8;
                else if (!read && cmd == 0x01)
                {
                    if (s.Reg == 0x80F9) { if (s.Get(0x80F8) == s.Slot) s.Addr = data >> 1; }
                    else s.Mem[s.Reg] = data;
                    if (s.Reg == 0x80A0 && data == 0xAA) s.Saved = true;
                }
            }
            return result;
        };
    }

    // Simula o teclado pelos relatórios HID. O perfil inicial foi lido de um PKB92 real.
    static void KeyboardTests()
    {
        var head = "0000000000005AA50003010000052500000000000001 0000FFFF0723072300230023002300330723002307230723072301230023012207220404040404040404040404040404 5AA5".Replace(" ", "");
        var memory = new byte[0x88];
        for (int i = 0; i < head.Length / 2; i++) memory[i] = Convert.ToByte(head.Substring(i * 2, 2), 16);
        var sent = new List<byte[]>();
        bool failColors = false;
        Func<byte[], bool> set = b =>
        {
            if (b.Length == 1032 && b[1] == 8 && failColors) return false;
            if (b.Length == 1032) sent.Add((byte[])b.Clone());
            if (b.Length == 1032 && b[1] == 3) Array.Copy(b, 8, memory, 0, memory.Length);
            return true;
        };
        Func<byte[], bool> get = b => { b[1] = 0x83; Array.Copy(memory, 0, b, 8, memory.Length); return true; };
        byte[] start = (byte[])memory.Clone();

        Check(memory[70] == 0x5A && Keyboard.Apply(set, get, Look.Parse("106 1 0 #0A141E")), "teclado aceita respiração");
        Check(sent.Count == 3 && sent[0][1] == 3 && sent[0][21] == 0 && sent[1][1] == 8 && sent[2][1] == 3, "teclado: apaga, grava cores, grava perfil");
        Check(sent[1][2] == 0xA8 && sent[1][4] == 0x40 && sent[1][134] == 30 && sent[1][135] == 20 && sent[1][136] == 10, "teclado: cor do efeito 6 em B,G,R");
        var changed = Enumerable.Range(0, memory.Length).Where(i => memory[i] != start[i]).ToArray();
        Check(changed.SequenceEqual(new[] { 13, 37 }) && memory[13] == 6 && memory[36] == 0 && memory[37] == 0x13, "teclado: só o efeito e a velocidade mudam no perfil");

        sent.Clear();
        Check(Keyboard.Apply(set, get, Look.Parse("107 0 0 #000000")) && sent.Count == 1 && memory[38] == 7 && memory[39] == 3, "teclado: arco-íris não mexe nas cores");
        Check(Keyboard.Apply(set, get, Look.Parse("100 2 0 #000000")) && memory[13] == 0, "teclado desligado");

        byte[] saved = (byte[])memory.Clone();
        failColors = true;
        bool threw = false;
        try { Keyboard.Apply(set, get, Look.Parse("105 2 0 #FF0000")); } catch (IOException) { threw = true; }
        Check(threw && memory.SequenceEqual(saved), "teclado: falha no meio restaura o perfil");

        memory[70] = 0; sent.Clear();
        Check(!Keyboard.Apply(set, get, Look.Parse("105 2 0 #FF0000")) && sent.Count == 0, "teclado com outro formato: nada é gravado");
        Check(PawnIo.Apply(Look.Parse("105 2 0 #FF0000")) == PawnIo.BusError, "efeito de teclado recusado nas memórias");
    }

    static void Main()
    {
        foreach (string version in new[] { "AUDA0-E6K5-0101", "DIMM_LED-0103", "AUMA0-E6K5-0106", "AUMA0-E6K5-0107" })
        {
            bool v2 = version[0] == 'A';
            int leds = v2 ? 8 : 5, colors = v2 ? 0x8160 : 0x8010;
            var sticks = new List<FakeStick>();
            for (int i = 0; i < 4; i++) sticks.Add(new FakeStick(i, version, leds));
            // A 0107 guarda a quantidade em 0x1C03; 0x1C02 tem outro valor, que não pode ser usado.
            if (version.EndsWith("0107")) sticks.ForEach(s => { s.Mem[0x1C03] = leds; s.Mem[0x1C02] = 20; });
            var written = new List<int>();
            var bus = Bus(sticks, written);

            Check(Ene.Apply(bus, 7, 1, true, Color.FromArgb(10, 20, 30)) == 4, version + ": 4 pentes atualizados");
            Check(Ene.Apply(bus, 7, 1, true, Color.FromArgb(10, 20, 30)) == 4, version + ": segunda aplicação, já remapeados");
            for (int i = 0; i < 4; i++)
            {
                FakeStick s = sticks[i];
                Check(s.Addr == 0x70 + i && s.Saved, "pente " + i + " em endereço próprio e gravado");
                Check(s.Get(0x8021) == 7 && s.Get(0x8022) == 1 && s.Get(0x8023) == 1 && s.Get(0x8020) == 0, "modo, velocidade e direção");
                int last = colors + (leds - 1) * 3;
                Check(s.Get(last) == 10 && s.Get(last + 1) == 30 && s.Get(last + 2) == 20, "cor na ordem R,B,G até o último LED");
                Check(!s.Mem.ContainsKey(last + 3), "nada escrito além do último LED");
            }
            Check(written.TrueForAll(a => a >= 0x70 && a <= 0x77), "nenhuma escrita fora dos controladores (SPD intacto)");
        }

        var strange = new List<FakeStick> { new FakeStick(0, "OUTRO-CHIP-0001", 5) };
        Check(Ene.Apply(Bus(strange, new List<int>()), 1, 2, false, Color.Red) == Ene.Strange && !strange[0].Mem.ContainsKey(0x8021), "chip desconhecido é ignorado e avisado");
        // Pentes que outro programa (SignalRGB) já tirou de 0x77 para um endereço do fim da lista.
        var moved = new List<FakeStick> { new FakeStick(0, "AUMA0-E6K5-0107", 0) { Addr = 0x39 }, new FakeStick(1, "AUMA0-E6K5-0107", 0) { Addr = 0x3A, NoQuickRead = true } };
        moved.ForEach(s => s.Mem[0x1C03] = 8);
        var movedWrites = new List<int>();
        Check(Ene.Apply(Bus(moved, movedWrites), 1, 2, false, Color.Red) == 2 && moved.TrueForAll(s => s.Saved && s.Addr < 0x3E), "pentes em 0x39/0x3A, inclusive sem leitura simples");
        Check(movedWrites.TrueForAll(a => a == 0x39 || a == 0x3A), "só escreve nos pentes achados");
        // SSD: o mesmo chip, um registro por comando NVMe.
        byte[] cmd = Spectrix.Build(false, 0x8021, 7);
        Check(cmd[80] == 0xFB && BitConverter.ToUInt32(cmd, 128) == (0x2180u << 16 | 0x67 << 1) && BitConverter.ToUInt32(cmd, 132) == 0x01100001 && cmd[0xD0] == 7
            && BitConverter.ToUInt32(cmd, 32) == 1 && BitConverter.ToUInt32(cmd, 48) == 0xD0, "comando NVMe de escrita do S40G");
        cmd = Spectrix.Build(true, 0x1000, 0);
        Check(cmd[80] == 0xFA && BitConverter.ToUInt32(cmd, 132) == 0x81100001 && BitConverter.ToUInt32(cmd, 36) == 1 && BitConverter.ToUInt32(cmd, 52) == 0xD0, "comando NVMe de leitura do S40G");
        Check(Ene.Apply((a, r, c, p, d) => -1, 1, 2, false, Color.Red) == 0, "barramento vazio");
        var micron = new FakeStick(0, "AUDA0-E6K5-0101", 5) { Addr = 0x70 };
        foreach (char ch in "Micron") micron.Mem[0x1030 + "Micron".IndexOf(ch)] = ch;
        Check(Ene.Apply(Bus(new List<FakeStick> { micron }, new List<int>()), 1, 2, false, Color.Red) == 0 && !micron.Mem.ContainsKey(0x8021), "pente Micron é ignorado");

        // A busca só identifica: sem endereço novo e sem tocar em registro de LED.
        var cold = new List<FakeStick> { new FakeStick(0, "AUDA0-E6K5-0101", 5), new FakeStick(1, "AUDA0-E6K5-0101", 5) };
        int before = cold[0].Mem.Count;
        Check(Ene.Scan(Bus(cold, new List<int>())) == Ene.Unmapped && cold.TrueForAll(s => s.Addr == 0x77 && s.Mem.Count == before), "busca com PC recém-ligado não altera nada");
        Ene.Apply(Bus(cold, new List<int>()), 1, 2, false, Color.Red);
        Check(Ene.Scan(Bus(cold, new List<int>())) == 2, "busca conta os pentes já endereçados");
        Check(Ene.Scan(Bus(strange, new List<int>())) == Ene.Strange && Ene.Scan((a, r, c, p, d) => -1) == 0, "busca com chip estranho e sem chip");

        KeyboardTests();

        var models = Scanner.Load(new StreamReader("devices.txt"));
        Check(models.Count > 2000, "lista com " + models.Count + " modelos");
        Func<string, bool, Device> usb = (id, lamp) => Scanner.ClassifyUsb(new Scanner.Usb { Id = id, Name = "x", Lamp = lamp }, models);
        Check(usb(@"USB\VID_125F&PID_9418\1", false).Note.Contains("XPG Summoner"), "teclado XPG Summoner reconhecido");
        Check(usb(@"USB\vid_125f&pid_9418\1", false).Support == Support.Known, "código em minúsculas");
        Check(usb(@"USB\VID_258A&PID_0016\1", false).Support == Support.Unknown, "código ambíguo não é dado como reconhecido");
        Device pkb92 = Scanner.ClassifyUsb(new Scanner.Usb { Id = @"USB\VID_258A&PID_0016\1", Name = "Usb Gaming Keyboard", Pkb92 = true }, models);
        Check(pkb92.Target == "teclado" && pkb92.Effects == Effect.Keyboard && pkb92.Support == Support.Controllable, "teclado PKB92 controlável");
        Device pulsefire = Scanner.ClassifyUsb(new Scanner.Usb { Id = @"USB\VID_03F0&PID_0D8F\1", Name = "HyperX Pulsefire Core", Pulsefire = true }, models);
        Check(pulsefire.Target == "mouse" && pulsefire.Effects == Effect.Mouse && usb(@"USB\VID_03F0&PID_0D8F\1", false).Target == null, "mouse Pulsefire Core controlável só com a interface certa");
        byte[] red = Mouse.Packet(Look.Parse("1 0 0 #FF8000")), off = Mouse.Packet(Look.Parse("0 0 0 #FF8000"));
        Check(red.Length == 264 && red[0] == 7 && red[1] == 0x0A && red[2] == 0xFF && red[3] == 0x80 && red[4] == 0 && red[8] == 0xA0 && off[2] == 0 && off[3] == 0, "pacote do mouse");
        Check(usb(@"USB\VID_FFFF&PID_FFFF\1", false).Support == Support.Unknown && usb(@"USB\VID_FFFF&PID_FFFF\1", true).Support == Support.Known, "desconhecido e Iluminação Dinâmica");
        Check(Scanner.ClassifyGpu("x", @"PCI\VEN_10DE&DEV_1B82&SUBSYS_243519DA&REV_A1\4", models).Id == "10DE:1B82 19DA:2435" && Scanner.ClassifyGpu("x", @"ROOT\DISPLAY\0", models) == null, "placa de vídeo real e virtual");
        Check(Scanner.ClassifyDisk("XPG SPECTRIX S40G").Target == "ssd" && Scanner.ClassifyDisk("XPG SPECTRIX S20G").Support == Support.Known
            && Scanner.ClassifyDisk("ST2000DM005").Support == Support.Unknown, "discos com e sem LED");
        Check(Scanner.ClassifyMemory("m", true, true, 4).Support == Support.Controllable && Scanner.ClassifyMemory("m", true, true, Ene.Strange).Support == Support.Known
            && Scanner.ClassifyMemory("m", false, true, null).Support == Support.Unknown && Scanner.ClassifyMemory("m", true, true, PawnIo.BusError).Support == Support.Unverified, "memórias em cada situação");

        Device fresh = Scanner.ClassifyMemory("m", true, true, null);
        Check(fresh.Support == Support.Unverified && fresh.Target == "memoria", "memória AMD ainda não verificada já pode ser ajustada");
        Check(Scanner.ClassifyMemory("m", true, true, 0).Target == null && Scanner.ClassifyMemory("m", false, true, null).Target == null
            && usb(@"USB\VID_125F&PID_9418\1", false).Target == null, "sem protocolo, sem controles");
        Check(usb(@"USB\VID_125F&PID_9418\1", false).Kind == "Teclado" || models["125F9418"].IndexOf("keyboard", StringComparison.OrdinalIgnoreCase) < 0, "tipo do aparelho USB");
        Check(Scanner.Brand("Golden Empire") == "GeIL" && Scanner.Brand("A-DATA Technology") == "ADATA" && Scanner.Brand("04CD") == "" && Scanner.Brand("Unknown") == "" && Scanner.Brand("") == "" && Scanner.Brand("Corsair") == "Corsair", "marca da memória");

        var named = new Device { Kind = "Teclado", Name = "Usb Gaming Keyboard", Alias = "Meu teclado" };
        string key = named.Key;
        Check(named.Label == "Meu teclado" && Scanner.Report(new List<Device> { named }, true).Contains("Usb Gaming Keyboard"), "apelido na tela, nome original no relatório");
        named.Alias = "";
        Check(named.Label == "Usb Gaming Keyboard" && named.Key == key, "apelido vazio volta ao original e não muda a chave salva");
        Check(fresh.Listed && usb(@"USB\VID_125F&PID_9418\1", false).Listed && !usb(@"USB\VID_FFFF&PID_FFFF\1", false).Listed && !Scanner.ClassifyDisk("ST2000DM005").Listed, "lista só com aparelhos que têm LED");

        Look look = Look.Parse("7 3 1 #0A141E");
        Check(look.ToString() == "7 3 1 #0A141E" && look.Color == Color.FromArgb(255, 10, 20, 30), "luz salva e lida de volta");
        foreach (string bad in new[] { null, "", "9 3 1 #0A141E", "7 5 1 #0A141E", "7 -1 1 #0A141E", "7 3 2 #0A141E", "7 3 1 #0A14", "7 3 1 0A141E 1" })
            Check(Look.Parse(bad) == null, "luz inválida recusada: " + bad);
        var device = new Device { Look = Look.Parse("1 3 0 #FF0000"), Applied = Look.Parse("1 0 1 #FF0000") };
        Check(!device.Pending, "cor fixa: velocidade e direção não contam como mudança");
        device.Look.Color = Color.Blue;
        Check(device.Pending && device.Applied.Color.R == 255, "mudança fica pendente até aplicar");

        foreach (int argb in new[] { 0xFF0000, 0x00FF40, 0x0040FF, 0xFFFFFF, 0, 0x123456, 0xFF00A0 })
        {
            var picker = new ColorPicker { Value = Color.FromArgb(255, Color.FromArgb(argb)) };
            Color back = picker.Value;
            Check(Math.Abs(back.R - (argb >> 16)) <= 1 && Math.Abs(back.G - (argb >> 8 & 255)) <= 1 && Math.Abs(back.B - (argb & 255)) <= 1, "cor #" + argb.ToString("X6") + " ida e volta");
        }
        foreach (bool dark in new[] { true, false })
            for (int rgb = 0; rgb <= 0xFFFFFF; rgb += 0x010F3B)
            {
                Theme.Dark = dark; Theme.AccentLight = Theme.AccentDark = Color.FromArgb(255, Color.FromArgb(rgb));
                if (Theme.Contrast(Theme.Accent, Theme.Card) < 3 || Theme.Contrast(Theme.Accent, Theme.OnAccent) < 4.5) Check(false, "contraste do destaque #" + rgb.ToString("X6"));
            }
        Check(true, "destaque legivel nos dois temas com qualquer cor");
        foreach (Effect effect in new List<Effect>(Effect.All).Concat(Effect.Keyboard))
            for (int led = 0; led < 8; led++)
                for (double t = 0; t < 3000000; t += 7777.7)
                    Preview.LedColor(effect.Mode, Color.White, 4, true, led, 8, t);
        Check(true, "prévia de todos os efeitos, sem estouro após um mês ligado");

        Check(Installer.Keeps("0.4.0.0", new Version("0.3.0.0")) && !Installer.Keeps("0.3.0.0", new Version("0.3.0.0")) && !Installer.Keeps("0.2.0.0", new Version("0.3.0.0")) && !Installer.Keeps(null, new Version("0.3.0.0")), "download antigo não substitui a versão instalada mais nova");
        var mouse = new Device { Kind = "Mouse", Name = "Mouse & cia", Id = "1D57:FA60", Alias = "apelido particular", Note = "Modelo fora da lista" };
        string body = SupportRequest.Body(mouse, new List<string> { "FF00/0001 0/0/64" }, Scanner.Report(new List<Device> { mouse }, true));
        Check(body.Contains("1D57:FA60") && body.Contains("FF00/0001 0/0/64") && !body.Contains("particular") && !body.Contains(Environment.UserName) && !body.Contains(Environment.MachineName), "pedido leva os códigos, sem apelido, usuário ou nome do PC");
        string url = SupportRequest.Url(mouse, body);
        Check(url.Contains("title=Suporte%3A%20Mouse%20%26%20cia&relatorio=") && Uri.UnescapeDataString(url.Substring(url.IndexOf("&relatorio=") + 11)) == body, "endereço do pedido volta ao mesmo texto");
        string form = File.ReadAllText(Path.Combine(".github", "ISSUE_TEMPLATE", "aparelho.yml"));
        Check(form.Contains("id: relatorio"), "formulário do GitHub tem o campo que o app preenche");

        byte[] data = Encoding.ASCII.GetBytes("novo");
        string sha = BitConverter.ToString(System.Security.Cryptography.SHA256.Create().ComputeHash(data)).Replace("-", "").ToLower();
        Check(Updater.FromTag("https://github.com/luanwolf/LedController/releases/tag/v0.10.2") == new Version("0.10.2"), "leitura da versão publicada");
        Check(Updater.HashMatches(data, sha) && !Updater.HashMatches(new byte[1], sha) && !Updater.HashMatches(data, ""), "hash confere só com o arquivo certo");
        string exe = Path.Combine(Path.GetTempPath(), "ledcontroller-" + Guid.NewGuid() + ".exe");
        File.WriteAllText(exe, "antigo");
        Updater.Swap(exe, data);
        Check(File.ReadAllText(exe) == "novo" && File.ReadAllText(exe + ".old") == "antigo", "troca do exe guarda o anterior");
        File.Delete(exe); File.Delete(exe + ".old");
        Console.WriteLine("TUDO CERTO");
    }
}
