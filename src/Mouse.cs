// SPDX-License-Identifier: GPL-2.0-or-later
using System;
using System.Drawing;
using System.IO;
using System.Threading;
using Microsoft.Win32.SafeHandles;

// Mouse HyperX Pulsefire Core (e o FPS Pro, que usa o mesmo comando). Um só LED, cor direta.
// Adaptado para C# em dezembro de 2026 a partir do HyperXPulsefireFPSProController do OpenRGB, de Adam Honse (CalcProgrammer1), GPL-2.0-or-later.
//   Relatório HID "feature" 7 (264 bytes) na interface 1, página 0xFF01: [1]=0x0A [2..4]=R,G,B [8]=0xA0. Não exige administrador.
static class Mouse
{
    // Kingston (0951) e HP (03F0), que comprou a HyperX.
    public static readonly string[] UsbIds = { "03F0:0D8F", "0951:16DE", "0951:16D7" };
    const int Size = 264;

    // Retorna 1 se o mouse aceitou, 0 se não há mouse compatível, ou PawnIo.BusError. Use Hold para a cor ficar.
    public static int Apply(Look look)
    {
        string path = Find();
        if (path == null) return 0;
        byte[] packet = Packet(look);
        using (SafeFileHandle h = Keyboard.Open(path))
            return !h.IsInvalid && Keyboard.HidD_SetFeature(h, packet, packet.Length) ? 1 : PawnIo.BusError;
    }

    // A cor direta dura um instante: o mouse volta ao efeito salvo nele. Como o OpenRGB, o app a reenvia enquanto estiver aberto.
    // shortcut: com o app fechado o mouse volta à luz salva nele; gravar na memória do mouse exige o protocolo do NGENUITY.
    static Timer timer;
    static readonly object sending = new object();
    static byte[] held;
    static SafeFileHandle handle;
    static int retryAt;

    public static void Hold(Look look)
    {
        held = Packet(look);
        if (timer == null) timer = new Timer(Resend, null, 0, 40);
    }

    static void Resend(object state)
    {
        if (!Monitor.TryEnter(sending)) return; // o envio anterior ainda não terminou
        try
        {
            if (handle == null)
            {
                if (Environment.TickCount - retryAt < 0) return;
                retryAt = Environment.TickCount + 2000; // mouse desconectado: procura de novo a cada 2 s
                string path = Find();
                if (path == null) return;
                handle = Keyboard.Open(path);
            }
            byte[] packet = held;
            if (handle.IsInvalid || !Keyboard.HidD_SetFeature(handle, packet, packet.Length)) { handle.Dispose(); handle = null; }
        }
        finally { Monitor.Exit(sending); }
    }

    public static byte[] Packet(Look look)
    {
        if (Array.IndexOf(Effect.Mouse, look.Effect) < 0) throw new ArgumentException("look");
        Color c = look.Effect.HasColor ? look.Color : Color.Black;
        var packet = new byte[Size];
        packet[0] = 7; packet[1] = 0x0A;
        packet[2] = c.R; packet[3] = c.G; packet[4] = c.B;
        packet[8] = 0xA0;
        return packet;
    }

    // Só consulta o que o Windows já sabe: nenhum comando é enviado.
    public static bool Present() { return Find() != null; }

    static string Find()
    {
        foreach (string path in Keyboard.Paths())
        {
            if (Array.FindIndex(UsbIds, id => path.IndexOf("vid_" + id.Replace(":", "&pid_"), StringComparison.OrdinalIgnoreCase) >= 0) < 0
                || path.IndexOf("&mi_01", StringComparison.OrdinalIgnoreCase) < 0) continue;
            ushort[] caps = Keyboard.Caps(path);
            if (caps != null && caps[1] == 0xFF01 && caps[4] == Size) return path;
        }
        return null;
    }
}
