using Microsoft.Win32.SafeHandles;
using System.Text;
using static System.BitConverter;

internal static class Battery
{
    internal static void Read(SafeFileHandle file)
    {
        var tag = Native.Query(file, "BatteryTag", 0x294040, new byte[4], 4, 4);
        if (tag is null) return;
        uint id = ToUInt32(tag);
        Console.WriteLine($"  Tag {id}");
        if (id == 0) { Console.WriteLine("  Kein aktiver Akku"); return; }

        byte[]? Info(string label, uint level, int size, int minimum)
        {
            byte[] query = new byte[12];
            TryWriteBytes(query, id);
            TryWriteBytes(query.AsSpan(4), level);
            return Native.Query(file, label, 0x294044, query, size, minimum);
        }

        string energy = "Einheit ungeklärt", rate = "Einheit ungeklärt";
        if (Info("BatteryInformation", 0, 36, 36) is { } info)
        {
            Console.WriteLine($"  Rohdaten {Convert.ToHexString(info)}");
            uint flags = ToUInt32(info);
            (energy, rate) = Units(flags);
            Console.WriteLine($"  Flags 0x{flags:X8} | Systemakku {(flags & 0x80000000) != 0} | Kurzzeit/USV {(flags & 0x20000000) != 0}");
            Console.WriteLine($"  Technologie {info[4]} | Chemie {Encoding.ASCII.GetString(info, 8, 4).TrimEnd('\0')}");
            uint design = ToUInt32(info, 12), full = ToUInt32(info, 16);
            Console.WriteLine($"  Auslegung {Value(design, energy)} | Vollladung {Value(full, energy)}");
            if (design == full && design is > 0 and < uint.MaxValue)
                Console.WriteLine("  Identische Angaben belegen keine ursprüngliche Nennkapazität.");
            Console.WriteLine($"  Warnstufen {ToUInt32(info, 20)} / {ToUInt32(info, 24)} | CriticalBias {ToUInt32(info, 28)}");
            Console.WriteLine($"  Ladezyklen {Cycles(ToUInt32(info, 32))}");
        }
        foreach (var (level, name) in new[] { (4u, "Modell"), (6u, "Hersteller") })
        {
            if (Info(name, level, 512, 2) is { } bytes)
                Console.WriteLine($"  {name} {Encoding.Unicode.GetString(bytes).TrimEnd('\0')}");
        }
        if (Info("Herstellungsdatum", 5, 4, 4) is { } date)
            Console.WriteLine($"  Datum (Rohwert) {date[0]:D2}.{date[1]:D2}.{ToUInt16(date, 2):D4}");
        if (Info("Temperatur", 2, 4, 4) is { } t)
        {
            uint raw = ToUInt32(t);
            Console.WriteLine($"  Temperatur {raw} Zehntelkelvin" +
                (raw is > 0 and < uint.MaxValue ? $" ({raw / 10d - 273.15:F1} °C)" : " (unbekannt)"));
        }

        byte[] wait = new byte[20]; // BATTERY_WAIT_STATUS, timeout 0
        TryWriteBytes(wait, id);
        if (Native.Query(file, "BatteryStatus", 0x29404C, wait, 16, 16) is { } status)
        {
            uint state = ToUInt32(status);
            int power = ToInt32(status, 12);
            Console.WriteLine($"  Rohdaten {Convert.ToHexString(status)}");
            Console.WriteLine($"  Status 0x{state:X} | Netz {(state & 1) != 0} | Entladen {(state & 2) != 0} | Laden {(state & 4) != 0}");
            Console.WriteLine($"  Aktuelle Ladung {Value(ToUInt32(status, 4), energy)} | Spannung {Value(ToUInt32(status, 8), "mV")}");
            Console.WriteLine("  Rate " + (power == int.MinValue ? "unbekannt" : $"{power} {rate}"));
        }
    }

    internal static string Value(uint raw, string unit) => raw == uint.MaxValue ? "unbekannt" : $"{raw} {unit}";
    internal static string Cycles(uint n) => n == 0 ? "0 (Zähler eventuell nicht unterstützt)" : Value(n, "").TrimEnd();
    internal static (string, string) Units(uint flags) => (flags & 0x40000000) == 0
        ? ("mWh", "mW") : ("relativ", "relativ/h");
}
