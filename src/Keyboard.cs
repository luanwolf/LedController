// SPDX-License-Identifier: GPL-2.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

// Teclado Philco PKB92 (placa BY-K816, USB 258A:0016). Protocolo extraído do OemDrv.exe 1.6.6 do fabricante.
// Dois relatórios HID "feature": o 5 (6 bytes) faz pedidos e o 6 (1032 bytes) leva os dados. Não exige administrador.
//   Relatório 6: [0]=6 [1]=comando [2..7]=endereço [8..]=dados. Comandos: 0x83 lê o perfil, 0x03 grava o perfil, 0x08 grava as cores.
static class Keyboard
{
    public const string UsbId = "258A:0016";
    const int CommandSize = 6, DataSize = 1032, Data = 8, ProfileBytes = 0x88, ProfileSize = 64, ColorsPerEffect = 7;

    // As outras seis cores de cada efeito, escolhidas no próprio teclado com Fn. São as de fábrica.
    static readonly int[] Factory = { 0x0000FF, 0x00FF00, 0x8000FF, 0xFAC603, 0xFA036A, 0xFA00FA };

    // Retorna 1 se o teclado confirmou, 0 se não há teclado compatível, ou PawnIo.BusError.
    public static int Apply(Look look)
    {
        string command, data;
        if (!Find(out command, out data)) return 0;
        using (SafeFileHandle c = Open(command), d = Open(data))
        {
            if (c.IsInvalid || d.IsInvalid) return PawnIo.BusError;
            try { return Apply(b => HidD_SetFeature(b.Length == CommandSize ? c : d, b, b.Length), b => HidD_GetFeature(d, b, b.Length), look) ? 1 : 0; }
            catch (IOException) { return PawnIo.BusError; }
        }
    }

    // false se o teclado respondeu, mas não usa este formato: nesse caso nada é gravado.
    public static bool Apply(Func<byte[], bool> set, Func<byte[], bool> get, Look look)
    {
        int effect = look.Effect.Mode - Effect.KeyboardBase;
        if (Array.IndexOf(Effect.Keyboard, look.Effect) < 0) throw new ArgumentException("look");

        byte[] original = Read(set, get);
        int profile = Data + 8 + original[Data] * ProfileSize;
        if (original[1] != 0x83 || original[Data] > 1 || !Marked(original, Data + 6) || !Marked(original, profile + 62)) return false;

        byte[] wanted = Packet(0x03, 0);
        Array.Copy(original, Data, wanted, Data, ProfileBytes);
        byte[] before = (byte[])wanted.Clone();
        wanted[profile + 4] = 0; // 1 seria o modo de jogo, com cor por tecla
        wanted[profile + 5] = (byte)effect;
        if (effect > 0)
        {
            int options = profile + 16 + effect * 2;
            wanted[options] = (byte)(look.Effect.HasColor ? 0 : 7); // qual das sete cores; 7 = coloridas
            wanted[options + 1] = (byte)(Math.Min(look.Speed, 3) << 4 | 3); // velocidade e brilho, de 0 a 3
        }

        try
        {
            if (look.Effect.HasColor)
            {
                // O programa do fabricante apaga os LEDs enquanto troca a tabela de cores.
                byte[] dark = (byte[])before.Clone();
                dark[profile + 4] = dark[profile + 5] = 0;
                Send(set, dark);
                Thread.Sleep(90);
                Send(set, Colors(look));
                Thread.Sleep(40);
            }
            Send(set, wanted);
        }
        catch (IOException)
        {
            set(before); // melhor esforço: não deixar o teclado apagado
            throw;
        }
        Thread.Sleep(30);

        byte[] now = Read(set, get);
        for (int i = profile; i < profile + ProfileSize; i++) if (now[i] != wanted[i]) throw new IOException("Verificação");
        return true;
    }

    // Não há leitura desta tabela no programa do fabricante; ele também a regrava inteira.
    static byte[] Colors(Look look)
    {
        byte[] packet = Packet(0x08, 0xA8);
        for (int effect = 1; effect < Effect.Keyboard.Length; effect++)
            for (int i = 0; i < ColorsPerEffect; i++)
            {
                int rgb = i == 0 ? look.Color.ToArgb() : Factory[i - 1], at = Data + (effect * ColorsPerEffect + i) * 3;
                packet[at] = (byte)rgb; // a ordem do chip é B, G, R
                packet[at + 1] = (byte)(rgb >> 8);
                packet[at + 2] = (byte)(rgb >> 16);
            }
        return packet;
    }

    static byte[] Packet(byte command, byte address)
    {
        var packet = new byte[DataSize];
        packet[0] = 6; packet[1] = command; packet[2] = address;
        if (command == 0x08) packet[4] = 0x40;
        return packet;
    }

    static bool Marked(byte[] b, int at) { return b[at] == 0x5A && b[at + 1] == 0xA5; }

    static byte[] Read(Func<byte[], bool> set, Func<byte[], bool> get)
    {
        Send(set, new byte[] { 5, 0x83, 0, 0, 0, 0 });
        Thread.Sleep(10);
        var answer = new byte[DataSize];
        answer[0] = 6;
        Send(get, answer);
        return answer;
    }

    static void Send(Func<byte[], bool> transfer, byte[] packet)
    {
        for (int attempt = 0; attempt < 3; attempt++)
        {
            if (transfer(packet)) return;
            Thread.Sleep(100);
        }
        throw new IOException("HID");
    }

    // ---- HID do Windows ----

    // Só consulta o que o Windows já sabe: nenhum comando é enviado.
    public static bool Present() { string command, data; return Find(out command, out data); }

    // Outros teclados usam o mesmo código USB; estes tamanhos são os que o programa do fabricante exige.
    static bool Find(out string command, out string data)
    {
        command = data = null;
        foreach (string path in Paths())
        {
            if (path.IndexOf("vid_258a&pid_0016", StringComparison.OrdinalIgnoreCase) < 0) continue;
            ushort[] caps = Caps(path);
            if (caps == null || caps[1] != 0xFF00 || caps[0] != 1) continue;
            if (caps[4] == CommandSize) command = command ?? path;
            if (caps[4] == DataSize) data = data ?? path;
        }
        return command != null && data != null;
    }

    // HIDP_CAPS: 0 uso, 1 página, 2 a 4 tamanho dos relatórios de entrada, saída e feature. null se o Windows não deixa consultar.
    internal static ushort[] Caps(string path)
    {
        using (SafeFileHandle h = CreateFileW(path, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
        {
            IntPtr parsed;
            if (h.IsInvalid || !HidD_GetPreparsedData(h, out parsed)) return null;
            var caps = new ushort[32];
            HidP_GetCaps(parsed, caps);
            HidD_FreePreparsedData(parsed);
            return caps;
        }
    }

    // Formato de comunicação de um aparelho USB ("258A:0016"), para o pedido de suporte. Também não envia comando.
    public static List<string> Interfaces(string usbId)
    {
        string code = "vid_" + usbId.Replace(":", "&pid_");
        return Paths().FindAll(p => p.IndexOf(code, StringComparison.OrdinalIgnoreCase) >= 0).ConvertAll(Caps).FindAll(c => c != null)
            .ConvertAll(c => c[1].ToString("X4") + "/" + c[0].ToString("X4") + " " + c[2] + "/" + c[3] + "/" + c[4]);
    }

    internal static List<string> Paths()
    {
        var paths = new List<string>();
        Guid hid;
        HidD_GetHidGuid(out hid);
        IntPtr set = SetupDiGetClassDevsW(ref hid, null, IntPtr.Zero, 2 | 16); // presentes, interfaces
        if (set == (IntPtr)(-1)) return paths;
        try
        {
            var item = new Interface { Size = Marshal.SizeOf(typeof(Interface)) };
            for (int i = 0; SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref hid, i, ref item); i++)
            {
                int size;
                SetupDiGetDeviceInterfaceDetailW(set, ref item, IntPtr.Zero, 0, out size, IntPtr.Zero);
                if (size <= 0) continue;
                IntPtr detail = Marshal.AllocHGlobal(size);
                try
                {
                    Marshal.WriteInt32(detail, 8); // cbSize em 64 bits
                    if (SetupDiGetDeviceInterfaceDetailW(set, ref item, detail, size, out size, IntPtr.Zero)) paths.Add(Marshal.PtrToStringUni(detail + 4));
                }
                finally { Marshal.FreeHGlobal(detail); }
            }
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
        return paths;
    }

    internal static SafeFileHandle Open(string path) { return CreateFileW(path, 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero); }

    [StructLayout(LayoutKind.Sequential)] struct Interface { public int Size; public Guid Class; public int Flags; public IntPtr Reserved; }

    [DllImport("hid")] static extern void HidD_GetHidGuid(out Guid guid);
    [DllImport("hid")] [return: MarshalAs(UnmanagedType.U1)] static extern bool HidD_GetPreparsedData(SafeFileHandle device, out IntPtr parsed);
    [DllImport("hid")] [return: MarshalAs(UnmanagedType.U1)] static extern bool HidD_FreePreparsedData(IntPtr parsed);
    [DllImport("hid")] static extern int HidP_GetCaps(IntPtr parsed, [Out] ushort[] caps);
    [DllImport("hid")] [return: MarshalAs(UnmanagedType.U1)] internal static extern bool HidD_SetFeature(SafeFileHandle device, byte[] report, int size);
    [DllImport("hid")] [return: MarshalAs(UnmanagedType.U1)] static extern bool HidD_GetFeature(SafeFileHandle device, [In, Out] byte[] report, int size);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern SafeFileHandle CreateFileW(string path, uint access, int share, IntPtr security, int creation, int flags, IntPtr template);
    [DllImport("setupapi", CharSet = CharSet.Unicode)] static extern IntPtr SetupDiGetClassDevsW(ref Guid guid, string enumerator, IntPtr window, int flags);
    [DllImport("setupapi")] static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr info, ref Guid guid, int index, ref Interface item);
    [DllImport("setupapi", CharSet = CharSet.Unicode)] static extern bool SetupDiGetDeviceInterfaceDetailW(IntPtr set, ref Interface item, IntPtr detail, int size, out int needed, IntPtr info);
    [DllImport("setupapi")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
}
