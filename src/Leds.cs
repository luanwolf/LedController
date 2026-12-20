// SPDX-License-Identifier: GPL-2.0-or-later
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

// Uma transação SMBus. Retorna o valor lido (0 em escritas) ou negativo se não houve resposta.
delegate int SmbusXfer(int addr, bool read, int cmd, int protocol, int data);

class Effect
{
    public int Mode, Shape; // Shape: qual animação a prévia usa
    public string Name;
    public bool HasColor, HasSpeed, HasDirection;

    Effect(int mode, string name, bool color, bool speed, bool direction, int shape = -1)
    {
        Mode = mode; Shape = shape < 0 ? mode : shape; Name = name; HasColor = color; HasSpeed = speed; HasDirection = direction;
    }

    public static readonly Effect[] All =
    {
        new Effect(1, "Cor fixa", true, false, false),
        new Effect(2, "Respiração", true, true, false),
        new Effect(3, "Piscar", true, true, false),
        new Effect(7, "Cometa", true, true, true),
        new Effect(5, "Arco-íris", false, true, true),
        new Effect(4, "Ciclo de cores", false, true, false),
        new Effect(6, "Respiração RGB", false, true, false),
        new Effect(8, "Cometa RGB", false, true, true),
        new Effect(13, "Cintilar", false, true, false),
        new Effect(0, "Desligado", false, false, false),
    };

    // Efeitos do teclado PKB92: número do chip + KeyboardBase, para não confundir com os das memórias.
    public const int KeyboardBase = 100;
    public static readonly Effect[] Keyboard =
    {
        new Effect(105, "Cor fixa", true, false, false, 1),
        new Effect(106, "Respiração", true, true, false, 2),
        new Effect(107, "Arco-íris", false, true, false, 5),
        new Effect(102, "Neon", false, true, false, 4),
        new Effect(110, "Roda", false, true, false, 5),
        new Effect(104, "Onda", true, true, false, 7),
        new Effect(101, "Cobrinha", true, true, false, 7),
        new Effect(103, "Reação", true, true, false, 14),
        new Effect(111, "Ondulação", true, true, false, 14),
        new Effect(108, "Rastro", true, true, false, 14),
        new Effect(113, "Sombra", true, true, false, 14),
        new Effect(109, "Gotas", true, true, false, 14),
        new Effect(112, "Estrelas", false, true, false, 13),
        new Effect(100, "Desligado", false, false, false, 0),
    };

    // O mouse HyperX só recebe uma cor: "Desligado" manda preto.
    public static readonly Effect[] Mouse = { All[0], All[9] };

    public static Effect ByMode(int mode)
    {
        return Array.Find(All, e => e.Mode == mode) ?? Array.Find(Keyboard, e => e.Mode == mode);
    }
}

// A luz de um aparelho. O mesmo texto serve para as configurações e para o processo elevado: "modo velocidade sentido #RRGGBB".
class Look
{
    public Effect Effect = Effect.ByMode(5);
    public int Speed = 2; // 0 lento, 4 rápido
    public bool Reverse;
    public Color Color = Color.FromArgb(0, 0xD0, 0xFF);

    public static string Hex(Color c) { return "#" + (c.ToArgb() & 0xFFFFFF).ToString("X6"); }

    public static bool TryHex(string text, out Color color)
    {
        int rgb;
        text = text.Trim().TrimStart('#');
        bool ok = int.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out rgb) && text.Length == 6;
        color = Color.FromArgb(255, Color.FromArgb(ok ? rgb : 0));
        return ok;
    }

    static string Join(int mode, int speed, bool reverse, Color color) { return mode + " " + speed + " " + (reverse ? 1 : 0) + " " + Hex(color); }

    public override string ToString() { return Join(Effect.Mode, Speed, Reverse, Color); }

    // Só o que o efeito usa: mudar a velocidade de uma cor fixa não muda a luz.
    public string Visible()
    {
        return Join(Effect.Mode, Effect.HasSpeed ? Speed : 0, Effect.HasDirection && Reverse, Effect.HasColor ? Color : Color.Black);
    }

    // null se o texto não é válido.
    public static Look Parse(string text)
    {
        string[] p = (text ?? "").Split(' ');
        int mode, speed;
        Color color;
        if (p.Length != 4 || !int.TryParse(p[0], out mode) || Effect.ByMode(mode) == null
            || !int.TryParse(p[1], out speed) || speed < 0 || speed > 4
            || (p[2] != "0" && p[2] != "1") || !TryHex(p[3], out color)) return null;
        return new Look { Effect = Effect.ByMode(mode), Speed = speed, Reverse = p[2] == "1", Color = color };
    }
}

// Controlador ENE ("Aura") das memórias.
// Adaptado para C# em dezembro de 2026 a partir do ENESMBusController do OpenRGB, de Adam Honse (CalcProgrammer1), GPL-2.0-or-later.
static class Ene
{
    const int Shared = 0x77;
    // Resultados especiais de Scan
    public const int Unmapped = 100, Strange = -10;
    // Só endereços de controladores ENE. Nunca incluir 0x30-0x37 nem 0x50-0x57: é o SPD, e escrever lá inutiliza o pente.
    // Os do fim são os que o OpenRGB também procura: outro programa (SignalRGB, Aura) pode ter deixado o pente lá.
    static readonly int[] Addresses = { 0x70, 0x71, 0x72, 0x73, 0x74, 0x75, 0x76, 0x66, 0x67, 0x4F, 0x39, 0x3A, 0x3B, 0x3C, 0x3D };

    const int Byte = 1, ByteData = 2, WordData = 3;

    static void Select(SmbusXfer bus, int addr, int reg)
    {
        if (bus(addr, false, 0x00, WordData, (reg << 8 & 0xFF00) | (reg >> 8)) < 0)
            throw new IOException("SMBus");
    }

    static int Read(SmbusXfer bus, int addr, int reg)
    {
        Select(bus, addr, reg);
        int value = bus(addr, true, 0x81, ByteData, 0);
        if (value < 0) throw new IOException("SMBus");
        return value & 0xFF;
    }

    static void Write(SmbusXfer bus, int addr, int reg, int value)
    {
        Select(bus, addr, reg);
        if (bus(addr, false, 0x01, ByteData, value) < 0) throw new IOException("SMBus");
    }

    static bool Present(SmbusXfer bus, int addr)
    {
        // Alguns chips não respondem à leitura simples, só à de registro.
        return bus(addr, true, 0, Byte, 0) >= 0 || bus(addr, true, 0x00, ByteData, 0) >= 0;
    }

    // Só leitura: os registros A0-AF de um ENE devolvem 0 a 15.
    static bool IsEne(SmbusXfer bus, int addr)
    {
        if (!Present(bus, addr)) return false;
        for (int i = 0; i < 16; i++)
            if (bus(addr, true, 0xA0 + i, ByteData, 0) != i) return false;
        return Text(bus, addr, 0x1030, 16) != "Micron"; // pentes Micron respondem igual, mas não são ENE
    }

    static string Text(SmbusXfer bus, int addr, int reg, int length)
    {
        var text = new StringBuilder();
        for (int i = 0; i < length; i++) text.Append((char)Read(bus, addr, reg + i));
        return text.ToString().Split('\0')[0];
    }

    // Ao ligar o PC todos os pentes respondem em 0x77; cada um precisa ganhar um endereço próprio.
    static void Remap(SmbusXfer bus)
    {
        int next = 0;
        for (int slot = 0; slot < 8 && IsEne(bus, Shared); slot++)
        {
            while (next < Addresses.Length && Present(bus, Addresses[next])) next++;
            if (next == Addresses.Length) return;
            Write(bus, Shared, 0x80F8, slot);
            Select(bus, Shared, 0x80F9);
            // O pente muda de endereço aqui, então a falta de resposta é normal.
            bus(Shared, false, 0x01, ByteData, Addresses[next] << 1);
        }
    }

    // Versões conhecidas (tabela do OpenRGB): registro das cores dos efeitos e registro da quantidade de LEDs.
    // V1 usa 0x8010; V2 usa 0x8160. Algumas V2 guardam a quantidade em 0x1C03 em vez de 0x1C02.
    static readonly Dictionary<string, int[]> Versions = new Dictionary<string, int[]>
    {
        { "LED-0116", new[] { 0x8010, 0x1C02 } },
        { "DIMM_LED-0102", new[] { 0x8010, 0x1C02 } },
        { "DIMM_LED-0103", new[] { 0x8010, 0x1C02 } },
        { "AUMA0-E8K4-0101", new[] { 0x8010, 0x1C02 } },
        { "AUDA0-E6K5-0101", new[] { 0x8160, 0x1C02 } },
        { "AUMA0-E6K5-0104", new[] { 0x8160, 0x1C02 } },
        { "AUMA0-E6K5-0105", new[] { 0x8160, 0x1C02 } },
        { "AUMA0-E6K5-0106", new[] { 0x8160, 0x1C02 } },
        { "AUMA0-E6K5-0107", new[] { 0x8160, 0x1C03 } },
        { "AUMA0-E6K5-0008", new[] { 0x8160, 0x1C03 } },
        { "AUMA0-E6K5-1107", new[] { 0x8160, 0x1C03 } },
        { "AUMA0-E6K5-1110", new[] { 0x8160, 0x1C03 } },
        { "AUMA0-E6K5-1111", new[] { 0x8160, 0x1C03 } },
        { "AUMA0-E6K5-1113", new[] { 0x8160, 0x1C03 } },
        { "AUMA0-E6K5-1114", new[] { 0x8160, 0x1C03 } },
    };

    // null se a versão do chip não é suportada.
    static int[] Layout(SmbusXfer bus, int addr)
    {
        int[] layout;
        return Versions.TryGetValue(Text(bus, addr, 0x1000, 15), out layout) ? layout : null;
    }

    // Só identifica: não muda LED nem endereço. Retorna a quantidade de chips, Unmapped se ainda
    // respondem todos juntos (PC recém-ligado), Strange se a versão é desconhecida, ou 0.
    public static int Scan(SmbusXfer bus)
    {
        int count = 0;
        bool strange = false;
        foreach (int addr in Addresses)
            if (IsEne(bus, addr)) { if (Layout(bus, addr) != null) count++; else strange = true; }
        if (count == 0 && IsEne(bus, Shared)) { if (Layout(bus, Shared) != null) return Unmapped; strange = true; }
        return count > 0 ? count : strange ? Strange : 0;
    }

    // Retorna quantos pentes foram atualizados, ou Strange se só achou chips de versão desconhecida.
    public static int Apply(SmbusXfer bus, int mode, int speed, bool reverse, Color color)
    {
        Remap(bus);
        int done = 0;
        bool strange = false;
        foreach (int addr in Addresses)
            if (IsEne(bus, addr)) { if (ApplyAt(bus, addr, mode, speed, reverse, color)) done++; else strange = true; }
        return done > 0 ? done : strange ? Strange : 0;
    }

    // false se a versão do chip não é suportada: aí nada é escrito.
    public static bool ApplyAt(SmbusXfer bus, int addr, int mode, int speed, bool reverse, Color color)
    {
        int[] layout = Layout(bus, addr);
        if (layout == null) return false;
        int colors = layout[0];

        int leds = Math.Min(Read(bus, addr, layout[1]), colors == 0x8160 ? 32 : 5);
        for (int i = 0; i < leds; i++)
        {
            Write(bus, addr, colors + i * 3, color.R);
            Write(bus, addr, colors + i * 3 + 1, color.B); // a ordem do chip é R, B, G
            Write(bus, addr, colors + i * 3 + 2, color.G);
        }
        Write(bus, addr, 0x8020, 0);
        Write(bus, addr, 0x8021, mode);
        Write(bus, addr, 0x8022, speed);
        Write(bus, addr, 0x8023, reverse ? 1 : 0);
        Write(bus, addr, 0x80A0, 0x01);
        if (Read(bus, addr, 0x8021) != mode) throw new IOException("Verificação");
        Write(bus, addr, 0x80A0, 0xAA); // grava no chip: sobrevive a desligar o PC
        return true;
    }
}

// Acesso ao SMBus pelo driver assinado PawnIO. Exige administrador.
static class PawnIo
{
    public const int NoDriver = -1, NoModule = -2, NoAccess = -3, BusError = -4;

    static readonly string Dll = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"PawnIO\PawnIOLib.dll");

    public static bool Installed { get { return File.Exists(Dll); } }

    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern IntPtr LoadLibrary(string path);
    [DllImport("PawnIOLib")] static extern int pawnio_open(out IntPtr handle);
    [DllImport("PawnIOLib")] static extern int pawnio_load(IntPtr handle, byte[] blob, UIntPtr size);
    [DllImport("PawnIOLib")] static extern int pawnio_close(IntPtr handle);
    [DllImport("PawnIOLib", CharSet = CharSet.Ansi)]
    static extern int pawnio_execute(IntPtr handle, string name, ulong[] input, UIntPtr inSize,
        ulong[] output, UIntPtr outSize, out UIntPtr returned);

    static int Execute(IntPtr handle, string name, ulong[] input, ulong[] output)
    {
        UIntPtr returned;
        return pawnio_execute(handle, name, input, (UIntPtr)input.Length, output, (UIntPtr)output.Length, out returned);
    }

    static byte[] Module()
    {
        using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("SmbusPIIX4.bin"))
        {
            if (s == null) return null;
            var blob = new byte[s.Length];
            s.Read(blob, 0, blob.Length);
            return blob;
        }
    }

    // Retorna o número de pentes atualizados (0 = nenhum compatível) ou um dos códigos negativos acima.
    public static int Apply(Look look)
    {
        if (Array.IndexOf(Effect.All, look.Effect) < 0) return BusError; // efeito de outro aparelho
        // No chip, 0 é o mais rápido.
        return Use(bus => Ene.Apply(bus, look.Effect.Mode, 4 - look.Speed, look.Reverse && look.Effect.HasDirection, look.Color));
    }

    // Abre o barramento, executa e devolve tudo como estava.
    public static int Use(Func<SmbusXfer, int> work)
    {
        if (!Installed || LoadLibrary(Dll) == IntPtr.Zero) return NoDriver;
        byte[] module = Module();
        if (module == null) return NoModule;

        IntPtr handle;
        if (pawnio_open(out handle) != 0) return NoAccess;
        try
        {
            if (pawnio_load(handle, module, (UIntPtr)module.Length) != 0) return NoAccess;

            // Mutex combinado entre HWiNFO, AIDA64, OpenRGB etc. para ninguém atropelar o barramento.
            using (var mutex = new Mutex(false, @"Global\Access_SMBUS.HTP.Method"))
            {
                try { if (!mutex.WaitOne(5000)) return BusError; }
                catch (AbandonedMutexException) { }
                try
                {
                    var oldPort = new ulong[1];
                    if (Execute(handle, "ioctl_piix4_port_sel", new ulong[] { 0 }, oldPort) != 0) return BusError;
                    try
                    {
                        return work((addr, read, cmd, protocol, data) =>
                        {
                            var output = new ulong[5];
                            var input = new ulong[] { (ulong)addr, read ? 1UL : 0UL, (ulong)cmd, (ulong)protocol, (ulong)data, 0, 0, 0, 0 };
                            return Execute(handle, "ioctl_smbus_xfer", input, output) != 0 ? -1 : (int)(output[0] & 0xFFFF);
                        });
                    }
                    finally { Execute(handle, "ioctl_piix4_port_sel", oldPort, new ulong[1]); }
                }
                catch (IOException) { return BusError; }
                finally { mutex.ReleaseMutex(); }
            }
        }
        finally { pawnio_close(handle); }
    }
}

// SSD XPG SPECTRIX S40G: o mesmo chip ENE, em 0x67, acessado por comandos NVMe do fabricante. Exige administrador.
// Adaptado do ENESMBusInterface_SpectrixS40G_Windows do OpenRGB, de Adam Honse (CalcProgrammer1), GPL-2.0-or-later.
static class Spectrix
{
    const int Chip = 0x67, Data = 0xD0; // Data: onde o dado vai e volta dentro do STORAGE_PROTOCOL_COMMAND
    const uint ProtocolCommand = 0x2DD3C0; // IOCTL_STORAGE_PROTOCOL_COMMAND

    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern int QueryDosDevice(string name, char[] buffer, int size);
    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFile(string path, uint access, uint share, IntPtr security, uint mode, uint flags, IntPtr template);
    [DllImport("kernel32", SetLastError = true)]
    static extern bool DeviceIoControl(Microsoft.Win32.SafeHandles.SafeFileHandle device, uint code, byte[] input, int inSize, byte[] output, int outSize, out int returned, IntPtr overlapped);

    static string Find()
    {
        var names = new char[1 << 20];
        int length = QueryDosDevice(null, names, names.Length);
        foreach (string name in new string(names, 0, Math.Max(length, 0)).Split('\0'))
            if (name.IndexOf("SCSI#Disk&Ven_NVMe&Prod_XPG_SPECTRIX_S40#", StringComparison.OrdinalIgnoreCase) >= 0) return name;
        return null;
    }

    // Comando NVMe de administração com um byte de dado.
    public static byte[] Build(bool read, int reg, int value)
    {
        var b = new byte[512];
        Action<int, uint> put = (at, v) => BitConverter.GetBytes(v).CopyTo(b, at);
        put(0, 1);                          // Version
        put(4, 84);                         // Length = sizeof(STORAGE_PROTOCOL_COMMAND)
        put(8, 3);                          // ProtocolTypeNvme
        put(12, 0x80000000);                // STORAGE_PROTOCOL_COMMAND_FLAG_ADAPTER_REQUEST
        put(24, 64);                        // CommandLength: comando NVMe
        put(28, 0x40);                      // ErrorInfoLength
        put(read ? 36 : 32, 1);             // um byte para ler ou escrever
        put(40, 1);                         // TimeOutValue
        put(44, 0x90);                      // ErrorInfoOffset
        put(read ? 52 : 48, Data);          // onde fica o byte
        put(56, 1);                         // STORAGE_PROTOCOL_SPECIFIC_NVME_ADMIN_COMMAND
        b[80] = (byte)(read ? 0xFA : 0xFB); // CDW0: código do fabricante
        put(80 + 48, (uint)(((reg << 8 & 0xFF00) | (reg >> 8 & 0xFF)) << 16 | Chip << 1)); // CDW12
        put(80 + 52, read ? 0x81100001u : 0x01100001u); // CDW13
        if (!read) b[Data] = (byte)value;
        return b;
    }

    // Retorna 1 se aplicou, 0 se o SSD não está no PC, Ene.Strange se o chip tem versão desconhecida, ou um código de PawnIo.
    public static int Apply(Look look)
    {
        if (Array.IndexOf(Effect.All, look.Effect) < 0) return PawnIo.BusError;
        string name = Find();
        if (name == null) return 0;
        using (var drive = CreateFile(@"\\?\" + name.ToLowerInvariant(), 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
        {
            if (drive.IsInvalid) return PawnIo.NoAccess;
            // Ene fala SMBus: a escrita em 0x00 escolhe o registro, 0x81 lê e 0x01 escreve.
            int reg = 0;
            SmbusXfer bus = (addr, read, cmd, protocol, data) =>
            {
                if (cmd == 0x00 && !read) { reg = (data & 0xFF) << 8 | data >> 8; return 0; }
                byte[] b = Build(read, reg, data);
                int returned;
                if (!DeviceIoControl(drive, ProtocolCommand, b, b.Length, b, b.Length, out returned, IntPtr.Zero)) return -1;
                return read ? b[Data] : 0;
            };
            try { return Ene.ApplyAt(bus, Chip, look.Effect.Mode, 4 - look.Speed, look.Reverse && look.Effect.HasDirection, look.Color) ? 1 : Ene.Strange; }
            catch (IOException) { return PawnIo.BusError; }
        }
    }
}
