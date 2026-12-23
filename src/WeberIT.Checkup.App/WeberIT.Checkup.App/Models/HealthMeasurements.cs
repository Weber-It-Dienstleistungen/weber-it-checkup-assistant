using System.Text.Json.Serialization;

namespace WeberIT.Checkup.App.Models;

public sealed class DriveHealth
{
    public string? Firmware { get; set; }
    public bool? PredictFailure { get; set; }
    public int? TemperatureC { get; set; }
    public int? WearPercent { get; set; }
    public ulong? PowerOnHours { get; set; }
    public ulong? PowerCycles { get; set; }
    public ulong? ReadErrors { get; set; }
    public ulong? WriteErrors { get; set; }
    public ulong? MediaErrors { get; set; }
    public ulong? WrittenUnits { get; set; }
    public byte? CriticalWarning { get; set; }
    public string? SmartRaw { get; set; }
    public string? Source { get; set; }

    private static string Value(ulong? n) => n?.ToString("N0") ?? "k. A.";
    [JsonIgnore]
    public string Summary => string.Join(Environment.NewLine, new[]
    {
        $"Quelle: {Source ?? "keine erweiterten Messwerte"} · Firmware: {Firmware ?? "k. A."}",
        $"SMART-Ausfallprognose: {(PredictFailure switch { true => "Warnung", false => "keine Warnung", _ => "k. A." })}"
        + $" · NVMe-Warnbits: {(CriticalWarning is byte b ? $"0x{b:X2}" : "k. A.")}",
        $"Temperatur: {(TemperatureC is int c ? $"{c} °C" : "k. A.")} · Verschleiß: "
        + (WearPercent is int wear ? $"{wear} %" : "k. A."),
        $"Betriebsstunden: {Value(PowerOnHours)} · Einschaltvorgänge: {Value(PowerCycles)} · Geschrieben: "
        + (WrittenUnits is ulong units ? $"ca. {units * 512000m / 1000000000m:N2} GB" : "k. A."),
        $"Nicht korrigierbare Fehler (Lesen / Schreiben): {Value(ReadErrors)} / {Value(WriteErrors)}"
        + $" · NVMe-Medienfehler: {Value(MediaErrors)}",
        SmartRaw ?? "SMART-Sektorattribute: k. A."
    });
}

public sealed class BatteryHealth
{
    public uint? Design { get; set; }
    public uint? Full { get; set; }
    public uint? Cycles { get; set; }
    public string? CapacityLimitation { get; set; }
    [JsonIgnore] public double? CapacityPercent => CapacityLimitation is null && Design is > 0 && Full is > 0
        ? 100d * Full.Value / Design.Value : null;
    [JsonIgnore] public string Summary =>
        $"Auslegung / Vollladung (Treiberwerte): {Design?.ToString() ?? "k. A."} / {Full?.ToString() ?? "k. A."}"
        + $" · Kapazität: {(CapacityPercent is double p ? $"{p:F1} %" : "k. A.")}"
        + $" · Ladezyklen (gemeldet): {Cycles?.ToString() ?? "k. A."}"
        + (CapacityLimitation is null ? "" : $" · {CapacityLimitation}");
}

public sealed class HardwareEventGroup
{
    public string Provider { get; set; } = "";
    public string Context { get; set; } = "";
    public int EventId { get; set; }
    public int Level { get; set; }
    public int Count { get; set; }
    public DateTime Latest { get; set; }
    [JsonIgnore] public string Summary =>
        $"{Context} · {Provider} · ID {EventId} · {(Level switch { 1 => "Kritisch", 2 => "Fehler", _ => "Warnung" })}"
        + $" · {Count}×, zuletzt {Latest:dd.MM.yyyy HH:mm}";
}

public sealed class HardwareHealth
{
    public List<BatteryHealth> Batteries { get; set; } = new();
    public bool BatteryQueryComplete { get; set; }
    public List<HardwareEventGroup> Events { get; set; } = new();
    public bool LogAvailable { get; set; }
    public bool LogTruncated { get; set; }

    [JsonIgnore] public string BatteryText => Batteries.Count > 0
        ? string.Join(Environment.NewLine, Batteries.Select((b,i) => $"Akku {i+1} · {b.Summary}"))
        : BatteryQueryComplete ? "Kein Akku mit auslesbaren Stammdaten gefunden." : "Akkudaten nicht verfügbar.";

    [JsonIgnore] public string EventText => !LogAvailable ? "Hardwareereignisse nicht auswertbar."
        : (Events.Count == 0 ? "Keine passenden Ereignisse im verfügbaren Systemprotokoll (30 Tage)."
            : string.Join(Environment.NewLine, Events.OrderBy(e => e.Level).ThenByDescending(e => e.Latest)
                .Select(e => e.Summary)))
        + (LogTruncated ? "\nNur die jüngsten 500 Ereignisse berücksichtigt." : "");

    [JsonIgnore] public string Summary => BatteryText + Environment.NewLine + EventText;
}
