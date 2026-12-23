using static System.Buffers.Binary.BinaryPrimitives;

internal static class SelfTest
{
    internal static int Run()
    {
        int count = 0;
        void Check(string name, bool ok)
        {
            if (!ok) throw new InvalidOperationException(name);
            Console.WriteLine($"OK {name}");
            count++;
        }
        foreach (int property in new[] { 49, 50 })
        {
            byte[] data = Disk.Request(property);
            Check($"Abfrage {property}", data.Length == 560 && data[0] == property && data[8] == 3
                && data[12] == 2 && data[16] == 2 && data[24] == 40 && data[29] == 2);
            Check("Keine Antwort", Disk.Decode(data, out _) != null);
            data[0] = data[4] = 48;
            Check("Leeres Log", Disk.Decode(data, out _) != null);
            data[49] = 77;
            data[50] = 1;
            WriteUInt128LittleEndian(data.AsSpan(48 + 128), (UInt128)1 << 70);
            Check("Temperatur, Nullwert und 128-Bit-Zähler", Disk.Decode(data, out var log) == null
                && ReadUInt16LittleEndian(log[1..]) == 333 && ReadUInt128LittleEndian(log[48..]) == 0
                && ReadUInt128LittleEndian(log[128..]) == (UInt128)1 << 70);
            Check("Alle verkürzten Antworten", Enumerable.Range(0, 560).All(i => Disk.Decode(data.AsSpan(0, i), out _) != null));
            data.AsSpan(48).Fill(255);
            Check("FF-Füllbytes", Disk.Decode(data, out _) != null);
            data[48] = 0;
            WriteInt32LittleEndian(data.AsSpan(24), int.MaxValue);
            Check("Ungültiger Offset", Disk.Decode(data, out _) != null);
            WriteInt32LittleEndian(data.AsSpan(24), 40);
            WriteInt32LittleEndian(data.AsSpan(28), -1);
            Check("Negative Länge", Disk.Decode(data, out _) != null);
        }
        Check("Akkueinheiten", Battery.Units(0x80000000) == ("mWh", "mW"));
        Check("Relative Kapazität", Battery.Units(0xC0000000) == ("relativ", "relativ/h"));
        Check("Unbekannte Spannung", Battery.Value(uint.MaxValue, "mV") == "unbekannt");
        Check("Zähler nicht sicher verfügbar", Battery.Cycles(0).Contains("eventuell"));
        Check("Gemeldete Zyklen", Battery.Cycles(106) == "106");
        Console.WriteLine($"{count} Tests bestanden");
        return 0;
    }
}
