// SPDX-License-Identifier: GPL-2.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Management;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

enum Support { Controllable, Unverified, Known, Unknown }

class Device
{
    public const string Blocked = "Cada modelo usa comandos próprios, e mandar o comando errado pode desconfigurar ou até estragar o aparelho. Por isso os controles ficam bloqueados enquanto o modelo não tiver suporte.\n\n"
        + "Por enquanto, troque a luz pelo programa do fabricante ou pelos atalhos do aparelho. Se quiser controlar por aqui, clique em Pedir suporte.";

    public Support Support;
    public string Kind, Name, Id, Note, Brand, Advice = Blocked;
    public int Parts = 1;

    // Nome dado pelo usuário, só para a tela: Name identifica as configurações salvas e vai no relatório.
    public string Alias;
    public string Label { get { return string.IsNullOrEmpty(Alias) ? Name : Alias; } }

    // Cada aparelho tem a própria luz: a que está em edição e a última que ele confirmou. Look é null se não há controle.
    public Look Look, Applied;

    // shortcut: só as memórias, o SSD SPECTRIX S40G, o teclado PKB92 e o mouse Pulsefire Core têm protocolo. Para outro tipo, incluir aqui, em Program.ApplyFromArgs e no Scanner.
    public string Target { get { return Support > Support.Unverified ? null : Kind == "Memória" ? "memoria" : Kind == "Teclado" ? "teclado" : Kind == "Disco" ? "ssd" : Kind == "Mouse" ? "mouse" : null; } }
    public Effect[] Effects { get { return Target == "teclado" ? Effect.Keyboard : Target == "mouse" ? Effect.Mouse : Effect.All; } }
    public int MaxSpeed { get { return Target == "teclado" ? 3 : 4; } }

    // Peça sem sinal de LED não entra na lista, só no relatório.
    public bool Listed { get { return Support != Support.Unknown; } }

    public string Key { get { return (Kind + " " + (Id ?? Name)).Replace('\\', '_'); } }
    public bool Pending { get { return Applied == null || Applied.Visible() != Look.Visible(); } }
    public string State { get { return Look.Effect.Name + (Pending ? ", falta aplicar" : ""); } }
}

// Identifica aparelhos lendo só o que o Windows já sabe deles: nenhum comando é enviado.
static class Scanner
{
    public class Usb { public string Id, Name; public bool Lamp, Pkb92, Pulsefire; }

    static readonly Regex UsbId = new Regex(@"VID_([0-9A-F]{4})&PID_([0-9A-F]{4})", RegexOptions.IgnoreCase);
    static readonly Regex PciId = new Regex(@"VEN_([0-9A-F]{4})&DEV_([0-9A-F]{4})&SUBSYS_([0-9A-F]{4})([0-9A-F]{4})", RegexOptions.IgnoreCase);

    // ---- lista de modelos ----

    public static Dictionary<string, string> Load(TextReader reader)
    {
        var models = new Dictionary<string, string>();
        string line;
        while ((line = reader.ReadLine()) != null)
        {
            int space = line.IndexOf(' ');
            if (line.StartsWith("#") || space < 0) continue;
            models[line.Substring(0, space)] = line.Substring(space + 1);
        }
        return models;
    }

    static Dictionary<string, string> Models()
    {
        using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("devices.txt"))
        using (var reader = new StreamReader(s)) return Load(reader);
    }

    // ---- classificação ----

    public static Device ClassifyUsb(Usb usb, Dictionary<string, string> models)
    {
        Match m = UsbId.Match(usb.Id);
        string id = (m.Groups[1].Value + ":" + m.Groups[2].Value).ToUpperInvariant(), model;
        var device = new Device { Kind = "USB", Name = usb.Name, Id = id, Support = Support.Unknown, Note = "Modelo fora da lista" };
        if (id == Keyboard.UsbId && usb.Pkb92)
        {
            device.Support = Support.Controllable;
            device.Note = "Teclado compatível com o Philco PKB92";
        }
        else if (id == Keyboard.UsbId)
            device.Note = "Vários teclados usam este mesmo código, e este não parece ser o PKB92";
        else if (Array.IndexOf(Mouse.UsbIds, id) >= 0 && usb.Pulsefire)
        {
            device.Support = Support.Controllable;
            device.Note = "Mouse HyperX Pulsefire Core: só cor fixa";
            device.Kind = "Mouse";
            return device;
        }
        else if (models.TryGetValue(id.Replace(":", ""), out model))
        {
            device.Support = Support.Known;
            device.Note = "Mesmo código de: " + model;
        }
        else if (usb.Lamp)
        {
            device.Advice = "O próprio Windows controla a luz deste aparelho. Vá em Configurações > Personalização > Iluminação Dinâmica.\n\nSe preferir controlar por aqui, clique em Pedir suporte.";
            device.Support = Support.Known;
            device.Note = "Usa a Iluminação Dinâmica do Windows 11";
        }
        device.Kind = UsbKind(usb.Name + " " + device.Note);
        return device;
    }

    static string UsbKind(string text)
    {
        Func<string, bool> has = words => Regex.IsMatch(text, words, RegexOptions.IgnoreCase);
        return has(@"keyboard|teclado\b") ? "Teclado" : has("mouse") ? "Mouse" : has("headset|headphone|audio|áudio") ? "Áudio" : "USB";
    }

    public static Device ClassifyGpu(string name, string pnpId, Dictionary<string, string> models)
    {
        Match m = PciId.Match(pnpId);
        if (!m.Success) return null; // placa virtual
        // O Windows informa SUBSYS como modelo+fabricante; a lista usa fabricante+modelo.
        string key = (m.Groups[1].Value + m.Groups[2].Value + m.Groups[4].Value + m.Groups[3].Value).ToUpperInvariant(), model;
        bool known = models.TryGetValue(key, out model);
        return new Device
        {
            Kind = "Vídeo", Name = name, Id = key.Substring(0, 4) + ":" + key.Substring(4, 4) + " " + key.Substring(8, 4) + ":" + key.Substring(12),
            Support = known ? Support.Known : Support.Unknown, Note = known ? "Mesmo código de: " + model : "Modelo fora da lista",
        };
    }

    public static Device ClassifyDisk(string model)
    {
        if (Regex.IsMatch(model, @"SPECTRIX S40G", RegexOptions.IgnoreCase))
            return new Device { Kind = "Disco", Name = model, Support = Support.Unverified, Note = "O app confere o chip de LED quando você aplica" };
        bool led = Regex.IsMatch(model, @"SPECTRIX|RGB", RegexOptions.IgnoreCase);
        return new Device { Kind = "Disco", Name = model, Support = led ? Support.Known : Support.Unknown, Note = led ? "Modelo com LED" : "Sem indicação de LED no nome",
            Advice = led ? Device.Blocked : "Pelo nome, este disco não tem LED." };
    }

    // chips: resultado de Ene.Scan, ou null se ainda não foi verificado.
    public static Device ClassifyMemory(string name, bool amd, bool driver, int? chips)
    {
        var d = new Device { Kind = "Memória", Name = name, Support = Support.Unknown };
        if (!amd)
        {
            d.Note = "Placas Intel ainda não têm suporte";
            d.Advice = "O app só consegue acessar as memórias em placas AMD.\n\nPor enquanto, use o programa do fabricante da memória ou da placa-mãe.";
        }
        else if (chips > 0)
        {
            d.Support = Support.Controllable;
            d.Note = chips == Ene.Unmapped ? "Chip de LED compatível encontrado" : chips + " com chip de LED compatível";
        }
        else if (chips == Ene.Strange) { d.Support = Support.Known; d.Note = "O chip de LED é da família certa, mas esta versão ainda não tem suporte"; }
        else if (chips == 0)
        {
            d.Support = Support.Known; // continua na lista, para dar para verificar de novo
            d.Note = "Nenhum chip de LED compatível foi encontrado";
            d.Advice = "Estas memórias podem não ter LED ou usar um chip que o app não conhece.\n\nSe elas acendem, feche os outros programas de RGB e clique em Verificar memórias.";
        }
        else
        {
            // Aplicar também é seguro aqui: ele confere o chip antes de escrever.
            d.Support = Support.Unverified;
            d.Note = !driver ? "Instale o driver PawnIO para controlar" : chips == null ? "O app confere o chip de LED quando você aplica" : "Não foi possível verificar o chip de LED";
        }
        return d;
    }

    // Marca para a prévia. O fabricante vem do próprio pente, às vezes com o nome da empresa ou só um código.
    public static string Brand(string maker)
    {
        if (Regex.IsMatch(maker, "Golden Empire|GEIL", RegexOptions.IgnoreCase)) return "GeIL";
        if (Regex.IsMatch(maker, "A-?DATA", RegexOptions.IgnoreCase)) return "ADATA";
        string word = maker.Split(' ')[0];
        return Regex.IsMatch(word, @"^[A-Za-z][A-Za-z.\-]{2,9}$") && !Regex.IsMatch(word, "unknown|undefined", RegexOptions.IgnoreCase) ? word : "";
    }

    static string Maker(string maker) { string brand = Brand(maker); return brand == "" ? maker : brand; }

    // ---- coleta ----

    static List<ManagementBaseObject> Query(string wql)
    {
        try
        {
            using (var search = new ManagementObjectSearcher(wql)) return search.Get().Cast<ManagementBaseObject>().ToList();
        }
        catch (ManagementException) { return new List<ManagementBaseObject>(); }
    }

    static string Text(ManagementBaseObject o, string name)
    {
        return Regex.Replace(Convert.ToString(o[name]), @"\s+", " ").Trim();
    }

    static string Counted(IGrouping<string, string> g) { return g.Count() > 1 ? g.Count() + "× " + g.Key : g.Key; }

    public static bool IsAmd()
    {
        return Query("SELECT Manufacturer FROM Win32_Processor").Any(p => Text(p, "Manufacturer") == "AuthenticAMD");
    }

    // chipsOf: o que já se sabe sobre o chip das memórias com esse nome.
    public static List<Device> Scan(bool amd, Func<string, int?> chipsOf)
    {
        var found = new List<Device>();
        Dictionary<string, string> models = Models();

        var installed = Query("SELECT Manufacturer, PartNumber FROM Win32_PhysicalMemory");
        var sticks = installed.Select(m => (Maker(Text(m, "Manufacturer")) + " " + Text(m, "PartNumber")).Trim());
        string memory = string.Join(" + ", sticks.GroupBy(n => n).Select(Counted));
        if (memory != "")
        {
            Device device = ClassifyMemory(memory, amd, PawnIo.Installed, chipsOf(memory));
            device.Parts = installed.Count;
            device.Brand = Brand(Text(installed[0], "Manufacturer"));
            found.Add(device);
        }

        foreach (var board in Query("SELECT Manufacturer, Product FROM Win32_BaseBoard"))
            found.Add(new Device { Kind = "Placa-mãe", Name = Text(board, "Manufacturer") + " " + Text(board, "Product"), Support = Support.Unknown, Note = "Se ela tiver um controlador de LED por USB, ele aparece separado na lista",
                Advice = "O app ainda não controla os LEDs da placa-mãe nem as fitas e fans ligados nela.\n\nFans com controle remoto próprio não aparecem na lista, porque o PC só manda energia para eles." });
        foreach (var gpu in Query("SELECT Name, PNPDeviceID FROM Win32_VideoController"))
            found.Add(ClassifyGpu(Text(gpu, "Name"), Text(gpu, "PNPDeviceID"), models));
        foreach (var same in UsbDevices().GroupBy(u => UsbId.Match(u.Id).Value.ToUpperInvariant()))
        {
            Usb first = same.First();
            if (same.Count() > 1) first.Name = same.Count() + "× " + first.Name;
            found.Add(ClassifyUsb(first, models));
        }
        foreach (var disk in Query("SELECT Model FROM Win32_DiskDrive"))
            found.Add(ClassifyDisk(Text(disk, "Model")));
        return found.Where(d => d != null).OrderBy(d => d.Support).ToList(); // OrderBy é estável: mantém a ordem dentro do grupo
    }

    public static string Title(Support s)
    {
        return s == Support.Controllable ? "Controlável pelo app" : s == Support.Unverified ? "Falta verificar" : s == Support.Known ? "Reconhecido, ainda sem suporte" : "Sem suporte conhecido";
    }

    // Só modelos e códigos: sem número de série, nome do PC ou do usuário.
    public static string Report(List<Device> devices, bool amd)
    {
        var text = new StringBuilder("LED Controller " + Assembly.GetExecutingAssembly().GetName().Version.ToString(3) + " - busca de aparelhos\r\n");
        text.Append("Plataforma: " + (amd ? "AMD" : "Intel ou outra") + " | Driver PawnIO: " + (PawnIo.Installed ? "instalado" : "não instalado") + "\r\n");
        foreach (var group in devices.GroupBy(d => d.Support))
        {
            text.Append("\r\n" + Title(group.Key) + "\r\n");
            foreach (Device d in group) text.Append("- " + d.Kind + ": " + d.Name + (d.Id == null ? "" : " [" + d.Id + "]") + " - " + d.Note + "\r\n");
        }
        return text.ToString();
    }

    // ---- SetupAPI: dá o nome que o próprio aparelho USB informa, que o WMI não mostra ----

    [StructLayout(LayoutKind.Sequential)] struct DevInfo { public int Size; public Guid Class; public int Instance; public IntPtr Reserved; }
    [StructLayout(LayoutKind.Sequential)] struct PropKey { public Guid Group; public int Id; }

    [DllImport("setupapi", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr SetupDiGetClassDevsW(IntPtr guid, string enumerator, IntPtr window, int flags);
    [DllImport("setupapi", SetLastError = true)] static extern bool SetupDiEnumDeviceInfo(IntPtr set, int index, ref DevInfo info);
    [DllImport("setupapi", SetLastError = true)] static extern bool SetupDiGetDevicePropertyW(IntPtr set, ref DevInfo info, ref PropKey key, out int type, byte[] buffer, int size, out int needed, int flags);
    [DllImport("setupapi")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);

    static PropKey Key(string group, int id) { return new PropKey { Group = new Guid(group), Id = id }; }
    const string Basic = "a45c254e-df1c-4efd-8020-67d146a850e0";
    static PropKey InstanceId = Key("78c34fc8-104a-4aca-9ea4-524d52996e57", 256), ReportedName = Key("540b947e-8b40-45bc-a8a2-6a0b894cbda2", 4),
        FriendlyName = Key(Basic, 14), Description = Key(Basic, 2), HardwareIds = Key(Basic, 3), Service = Key(Basic, 6);

    static string Property(IntPtr set, DevInfo info, PropKey key)
    {
        var buffer = new byte[4096];
        int type, needed;
        return SetupDiGetDevicePropertyW(set, ref info, ref key, out type, buffer, buffer.Length, out needed, 0)
            ? Encoding.Unicode.GetString(buffer, 0, needed).Trim('\0', ' ') : "";
    }

    static IEnumerable<Func<PropKey, string>> Present(string enumerator)
    {
        IntPtr set = SetupDiGetClassDevsW(IntPtr.Zero, enumerator, IntPtr.Zero, 2 | 4); // presentes, todas as classes
        if (set == (IntPtr)(-1)) yield break;
        try
        {
            var info = new DevInfo { Size = Marshal.SizeOf(typeof(DevInfo)) };
            for (int i = 0; SetupDiEnumDeviceInfo(set, i, ref info); i++)
            {
                DevInfo current = info;
                yield return key => Property(set, current, key);
            }
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
    }

    static List<Usb> UsbDevices()
    {
        var lamps = new HashSet<string>();
        foreach (var get in Present("HID"))
            if (get(HardwareIds).Contains("HID_DEVICE_UP:0059")) lamps.Add(UsbId.Match(get(InstanceId)).Value.ToUpperInvariant());

        var found = new List<Usb>();
        foreach (var get in Present("USB"))
        {
            string id = get(InstanceId);
            // &MI_ são partes de um aparelho já listado; hubs não têm LED.
            if (!UsbId.IsMatch(id) || id.Contains("&MI_") || get(Service).IndexOf("hub", StringComparison.OrdinalIgnoreCase) >= 0) continue;
            string name = new[] { get(ReportedName), get(FriendlyName), get(Description) }.FirstOrDefault(n => n != "");
            found.Add(new Usb { Id = id, Name = name ?? "Aparelho USB", Lamp = lamps.Contains(UsbId.Match(id).Value.ToUpperInvariant()),
                Pkb92 = id.IndexOf("VID_258A&PID_0016", StringComparison.OrdinalIgnoreCase) >= 0 && Keyboard.Present(),
                Pulsefire = Array.Exists(Mouse.UsbIds, m => UsbId.Match(id).Value.ToUpperInvariant() == "VID_" + m.Replace(":", "&PID_")) && Mouse.Present() });
        }
        return found;
    }
}
