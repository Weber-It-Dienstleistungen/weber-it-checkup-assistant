using System.Diagnostics.Eventing.Reader;
using System.Management;
using WeberIT.Checkup.App.Models;

namespace WeberIT.Checkup.App.Services.Hardware;

internal static class HardwareHealthReader
{
    internal static HardwareHealth Read()
    {
        var health = new HardwareHealth();
        var design = BatteryValues("BatteryStaticData", "DesignedCapacity");
        if (design is not null)
        {
            health.BatteryQueryComplete = true;
            if (design.Count > 0)
            {
                var full = BatteryValues("BatteryFullChargedCapacity", "FullChargedCapacity");
                var cycles = BatteryValues("BatteryCycleCount", "CycleCount");
                foreach (var (name, value) in design)
                    health.Batteries.Add(new BatteryHealth
                    {
                        Design = value,
                        Full = full?.GetValueOrDefault(name),
                        Cycles = cycles?.GetValueOrDefault(name)
                    });
            }
        }
        NativeBattery.Enrich(health);
        BatteryCapacityCheck.Verify(health.Batteries);
        try
        {
            const string filter = "*[System[(Level=1 or Level=2 or Level=3) and TimeCreated[timediff(@SystemTime) <= 2592000000] and "
                + "(Provider[@Name='Microsoft-Windows-WHEA-Logger'] or Provider[@Name='Microsoft-Windows-MemoryDiagnostics-Results'] "
                + "or (Provider[@Name='Display'] and EventID=4101))]]";
            using var reader = new EventLogReader(new EventLogQuery("System", PathType.LogName, filter)
                { ReverseDirection = true });
            for (int i = 0; i <= 500; i++)
            {
                using var record = reader.ReadEvent();
                if (record is null) break;
                if (i == 500) { health.LogTruncated = true; break; }
                if (record.ProviderName is not string provider || record.Level is not byte level
                    || record.TimeCreated is not DateTime at || at > DateTime.Now) continue;
                var context = provider switch
                {
                    "Display" => "Anzeigetreiber",
                    "Microsoft-Windows-MemoryDiagnostics-Results" => "Speicherdiagnose",
                    _ => WheaContext(record)
                };
                var group = health.Events.FirstOrDefault(e =>
                    e.Context == context &&
                    e.Provider == provider && e.EventId == record.Id && e.Level == level);
                if (group is null)
                {
                    group = new() { Context = context, Provider = provider, Level = level, EventId = record.Id, Latest = at };
                    health.Events.Add(group);
                }
                group.Count++;
                if (at > group.Latest) group.Latest = at;
            }
            health.LogAvailable = true;
        }
        catch (Exception ex) when (ex is EventLogException or UnauthorizedAccessException
            or System.Security.SecurityException or PlatformNotSupportedException)
        {
            health.Events.Clear();
        }
        return health;
    }

    private static string WheaContext(EventRecord record)
    {
        try
        {
            var xml = System.Xml.Linq.XElement.Parse(record.ToXml());
            if (xml.Descendants().Any(n => n.Name.LocalName == "Data"
                && n.Attribute("Name")?.Value == "ApicId" && uint.TryParse(n.Value, out _)))
                return "WHEA mit Prozessorbezug";
        }
        catch (Exception ex) when (ex is System.Xml.XmlException or EventLogException) { }
        return "Hardwareereignis";
    }

    private static Dictionary<string, uint?>? BatteryValues(string type, string property)
    {
        try
        {
            var values = new Dictionary<string, uint?>(StringComparer.OrdinalIgnoreCase);
            using var query = new ManagementObjectSearcher(@"root\WMI", $"SELECT * FROM {type}");
            query.Options.Timeout = TimeSpan.FromSeconds(4);
            using var rows = query.Get();
            foreach (ManagementObject row in rows)
            using (row)
            {
                if (row["InstanceName"] is not string id || string.IsNullOrWhiteSpace(id) || row["Active"] is false)
                    continue;
                uint? value = row[property] is uint n && n is > 0 and < uint.MaxValue ? n : null;
                if (!values.TryAdd(id, value)) values[id] = null;
            }
            return values;
        }
        catch (Exception ex) when (ex is ManagementException or UnauthorizedAccessException
            or System.Runtime.InteropServices.COMException or ArgumentException
            or System.Security.SecurityException or PlatformNotSupportedException) { return null; }
    }
}
