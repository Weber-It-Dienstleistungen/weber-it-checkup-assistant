using System.IO;
using System.Security.Cryptography;
using System.Text;
using WeberIT.Checkup.App.Models;
using static System.BitConverter;

namespace WeberIT.Checkup.App.Services.Hardware;

internal static class NativeBattery
{
    internal static void Enrich(HardwareHealth hardware)
    {
        var devices = new NativeDevices(TextWriter.Null);
        var readings = new List<BatteryHealth>();
        bool complete = true;
        bool enumerated = devices.Scan("Battery", new Guid("72631E54-78A4-11D0-BCF7-00AA00B7B32A"),
            0x80000000, (file, _) =>
        {
            var tag = devices.Query(file, "Tag", 0x294040, new byte[4], 4, 4);
            if (tag is null) { complete = false; return; }
            uint id = ToUInt32(tag);
            if (id == 0) return;
            byte[]? Info(uint level, int size, int minimum)
            {
                var query = new byte[12];
                TryWriteBytes(query, id);
                TryWriteBytes(query.AsSpan(4), level);
                return devices.Query(file, "Info", 0x294044, query, size, minimum);
            }
            string? Text(uint level) => Info(level, 512, 2) is { } data
                ? Encoding.Unicode.GetString(data).TrimEnd('\0').Trim() : null;
            if (Info(0, 36, 36) is not { } info) { complete = false; return; }
            var b = Parse(info);
            if (b is null) return;
            b.Model = Text(4);
            b.Manufacturer = Text(6);
            var serial = Text(8);
            if (ReliableId(serial))
                b.Identity = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{b.Manufacturer}|{b.Model}|{serial}")));
            if (Info(2, 4, 4) is { } t && ToUInt32(t) is > 2000 and < 4000 and uint raw)
                b.TemperatureC = Math.Round(raw / 10d - 273.15, 1);
            if (Info(5, 4, 4) is { } date && ToUInt16(date, 2) is >= 1980 and <= 2200 and ushort year
                && date[1] is >= 1 and <= 12 && date[0] >= 1 && date[0] <= DateTime.DaysInMonth(year, date[1]))
                b.Manufactured = new DateTime(year, date[1], date[0]);
            var wait = new byte[20];
            TryWriteBytes(wait, id);
            if (devices.Query(file, "Status", 0x29404C, wait, 16, 16) is { } status)
            {
                b.PowerState = ToUInt32(status);
                b.Current = ToUInt32(status, 4) is uint.MaxValue ? null : ToUInt32(status, 4);
                b.Voltage = ToUInt32(status, 8) is uint.MaxValue ? null : ToUInt32(status, 8);
                b.Rate = ToInt32(status, 12) is int.MinValue ? null : ToInt32(status, 12);
            }
            readings.Add(b);
        });
        // Never join different batteries by enumeration order.
        if (readings.Count == 0 || readings.Count < hardware.Batteries.Count) return;
        if (readings.Count == 1 && hardware.Batteries.Count == 1 && !readings[0].Relative)
        {
            var old = hardware.Batteries[0];
            var b = readings[0];
            b.Cycles ??= old.Cycles;
            if (b.Full is null || b.Design is null)
                (b.Design, b.Full) = (old.Design, old.Full);
        }
        hardware.Batteries = readings;
        hardware.BatteryQueryComplete = enumerated && complete;
    }

    internal static bool ReliableId(string? value) => value?.Trim().ToUpperInvariant() is
        { Length: >= 4 } id && id.Distinct().Count() > 1
        && id is not ("UNKNOWN" or "NONE" or "DEFAULT STRING" or "NOT SPECIFIED" or "123456789" or "TO BE FILLED BY O.E.M.");

    internal static BatteryHealth? Parse(byte[] data)
    {
        if (data.Length < 36 || (ToUInt32(data) & 0xA0000000) != 0x80000000) return null;
        uint? Positive(int offset) => ToUInt32(data, offset) is > 0 and < uint.MaxValue and uint n ? n : null;
        return new BatteryHealth
        {
            Native = true, Relative = (ToUInt32(data) & 0x40000000) != 0,
            Chemistry = Encoding.ASCII.GetString(data, 8, 4).TrimEnd('\0'),
            Design = Positive(12), Full = Positive(16), Cycles = Positive(32)
        };
    }
}
