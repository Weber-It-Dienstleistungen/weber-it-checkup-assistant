using System.Text.Json.Serialization;

namespace WeberIT.Checkup.App.Models;

public sealed class DriveHealth
{
    public string? Controller { get; set; }
    public string? NvmeDiagnostic { get; set; }
    public ulong? ReadUnits { get; set; }
    public ulong? ReadCommands { get; set; }
    public ulong? WriteCommands { get; set; }
    public ulong? BusyMinutes { get; set; }
    public ulong? UnsafeShutdowns { get; set; }
    public ulong? ErrorEntries { get; set; }
    public byte? Spare { get; set; }
    public byte? SpareThreshold { get; set; }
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
        (SmartRaw ?? "SMART-Sektorattribute: k. A.")
            + (Controller is null ? "" : $" · Controllerdienst {Controller}")
            + (NvmeDiagnostic is null ? "" : $" · NVMe-Abfrage {NvmeDiagnostic}")
            + (Spare is null ? "" : $"\nNVMe · Reserve {Spare} % (Schwelle {SpareThreshold} %) · Unsichere Abschaltungen {Value(UnsafeShutdowns)}"
                + $" · Fehlerprotokoll {Value(ErrorEntries)} · Aktiv {Value(BusyMinutes)} min"
                + $"\nGelesen {(ReadUnits is ulong read ? $"{read * 0.000512m:N2} GB" : "k. A.")}"
                + $" · Lese-/Schreibbefehle {Value(ReadCommands)} / {Value(WriteCommands)}")
    });
}

public sealed class BatteryHealth
{
    public bool Native { get; set; }
    public bool Relative { get; set; }
    public string? Identity { get; set; }
    public string? Manufacturer { get; set; }
    public string? Model { get; set; }
    public string? Chemistry { get; set; }
    public DateTime? Manufactured { get; set; }
    public double? TemperatureC { get; set; }
    public uint? Voltage { get; set; }
    public uint? PowerState { get; set; }
    public uint? Current { get; set; }
    public int? Rate { get; set; }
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
        + (Native ? $" · Battery API · {Manufacturer} {Model} {Chemistry}"
            + (Manufactured is DateTime date ? $" · {date:dd.MM.yyyy}" : "")
            + $"\nLadung {Current?.ToString() ?? "k. A."} {(Relative ? "relativ" : "mWh")}"
            + $" · Spannung {Voltage?.ToString() ?? "k. A."} mV · Leistung {Rate?.ToString() ?? "k. A."} {(Relative ? "relativ/h" : "mW")}"
            + (PowerState is uint flags ? ((flags & 1) != 0 ? " · Netzbetrieb" : " · Akkubetrieb") : "")
            + (TemperatureC is double temp ? $" · {temp:F1} °C" : "") : "")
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
