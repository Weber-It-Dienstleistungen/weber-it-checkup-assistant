using Microsoft.Win32.SafeHandles;
using System.Text;
using static System.Buffers.Binary.BinaryPrimitives;

internal static class Disk
{
    private const uint StorageQuery = 0x002D1400;
    internal static void Read(SafeFileHandle file)
    {
        if (Native.Query(file, "Gerätenummer", 0x2D1080, [], 12, 12) is { } number)
            Console.WriteLine($"  PhysicalDrive{BitConverter.ToUInt32(number, 4)}");
        if (Native.Query(file, "StorageDeviceProperty", StorageQuery, new byte[12], 65536, 36) is { } descriptor)
        {
            string Field(int index)
            {
                int offset = BitConverter.ToInt32(descriptor, index);
                if (offset < 36 || offset >= descriptor.Length) return "-";
                int end = Array.IndexOf(descriptor, (byte)0, offset);
                return end < 0 ? "-" : Encoding.ASCII.GetString(descriptor, offset, end - offset).Trim();
            }
            int bus = BitConverter.ToInt32(descriptor, 28);
            var label = bus switch
            {
                1 => "SCSI", 3 => "ATA", 7 => "USB", 8 => "RAID", 10 => "SAS", 11 => "SATA",
                14 => "Virtual", 15 => "FileBackedVirtual", 16 => "Spaces", 17 => "NVMe", _ => "sonstige"
            };
            Console.WriteLine($"  {Field(12)} {Field(16)} | Firmware {Field(20)} | Bus {label} ({bus})");
        }
        if (Native.Query(file, "SCSI-Adresse", 0x41018, [], 8, 8) is { } address)
            Console.WriteLine($"  Port {address[4]} | Bus {address[5]} | Target {address[6]} | LUN {address[7]}");

        // Deliberately test both scopes even on RAID/SCSI. Never merge adapter data into disk data.
        foreach (int property in new[] { 50, 49 })
        {
            string scope = property == 50 ? "Gerät" : "Adapter (Zuordnung offen)";
            byte[] request = Request(property);
            var bytes = Native.Query(file, $"NVMe {scope} Property {property}", StorageQuery, request, request.Length, 0);
            if (bytes is null) continue;
            Console.WriteLine($"  Header {Convert.ToHexString(bytes.AsSpan(0, Math.Min(48, bytes.Length)))}");
            if (Decode(bytes, out var log) is string reason)
            {
                Console.WriteLine($"  Nicht verwertbar | {reason}");
                continue;
            }
            Console.WriteLine($"  SMART 02h | {Convert.ToHexString(log)}");
            int kelvin = ReadUInt16LittleEndian(log[1..]);
            Console.WriteLine($"  Warnbits 0x{log[0]:X2} | Temperatur {kelvin} K"
                + (kelvin is > 0 and < 65535 ? $" ({kelvin - 273.15:F1} °C)" : " (unbekannt)"));
            Console.WriteLine($"  Reserve {log[3]} % | Schwelle {log[4]} % | Percentage Used {log[5]} %");
            string[] names = ["Data Units Read", "Data Units Written", "Lesebefehle", "Schreibbefehle",
                "Controller aktiv (min)", "Einschaltungen", "Betriebsstunden", "Unsichere Abschaltungen",
                "Medien-/Integritätsfehler", "Fehlerprotokolleinträge"];
            for (int i = 0; i < names.Length; i++)
            {
                UInt128 value = ReadUInt128LittleEndian(log[(32 + 16 * i)..]);
                Console.WriteLine($"  {names[i]} | {value}" + (i < 2 && value > 0 ? $" (~{(double)value * 0.000512:F2} GB)" : ""));
            }
        }
    }

    internal static byte[] Request(int property)
    {
        byte[] buffer = new byte[560];
        void Put(int index, int value) => WriteInt32LittleEndian(buffer.AsSpan(index), value);
        Put(0, property);
        Put(8, 3); // ProtocolTypeNvme
        Put(12, 2); // NVMeDataTypeLogPage
        Put(16, 2); // SMART / Health Information
        Put(24, 40);
        Put(28, 512);
        return buffer;
    }

    internal static string? Decode(ReadOnlySpan<byte> response, out ReadOnlySpan<byte> log)
    {
        log = default;
        if (response.Length < 48) return "Header verkürzt";
        if (ReadUInt32LittleEndian(response) != 48 || ReadUInt32LittleEndian(response[4..]) != 48)
            return "Version oder Größe des Deskriptors abweichend";
        if (ReadUInt32LittleEndian(response[8..]) != 3 || ReadUInt32LittleEndian(response[12..]) != 2)
            return "Kein NVMe-Log";
        int offset = ReadInt32LittleEndian(response[24..]);
        int length = ReadInt32LittleEndian(response[28..]);
        if (offset < 40 || offset > response.Length - 8 || length < 512 || length > response.Length - 8 - offset)
            return $"Ungültiger Offset {offset} oder Länge {length}";
        var data = response.Slice(8 + offset, 512);
        if (data.IndexOfAnyExcept((byte)0) < 0 || data.IndexOfAnyExcept((byte)255) < 0)
            return $"Nur Füllbytes 0x{data[0]:X2}";
        log = data;
        return null;
    }
}
