using WeberIT.Checkup.App.Models;
using WeberIT.Checkup.App.Services.Hardware;

namespace WeberIT.Checkup.App.Services.Assessment;

internal static class HardwareForecast
{
    // Policy limits for a trend, not a statistical failure model.
    internal const int MinimumDays = 90, MaximumDays = 730;
    internal const double BatteryServiceLimit = 60;

    internal static double? Project(double current, IEnumerable<(int Days, double? Value)> previous)
    {
        double last = current;
        foreach (var (days, value) in previous)
        {
            if (days <= 0 || days > MaximumDays || value is not double old || old > last) return null;
            last = old;
            if (days >= MinimumDays) return current + (current - old) * 365d / days;
        }
        return null;
    }

    internal static void Apply(CheckupSession session, CheckupAssessment assessment, IEnumerable<CustomerCheckupVisit> visits)
    {
        if (assessment.ScoringVersion < 7) return;
        var history = visits.Where(v => v.IsCompleted).Select(v => v.AfterCheckup).OfType<CheckupSnapshot>()
            .Where(s => s.ScanDate.HasValue).OrderByDescending(s => s.ScanDate)
            .Select(s => (Days: ((session.ScanDate?.Date ?? DateTime.MinValue) - s.ScanDate!.Value.Date).Days, Scan: s)).ToList();
        // V6 had no spare field and could mix adapter logs into device measurements.
        // Only measurements from the new device-scoped reader qualify for SSD trends.
        var warnings = new List<string>();
        var details = new List<string>();
        bool urgent = false;
        var drives = session.StorageInformation.PhysicalDrives.Where(d => !d.IsExcludedFromAssessment).ToList();
        foreach (var d in drives)
        {
            var h = d.Health;
            var label = $"{d.DiskNumberText} ({d.Model})";
            if (d.HealthStatus == StorageHealthStatus.Critical || h?.PredictFailure == true
                || (h?.CriticalWarning.GetValueOrDefault() & 0x0C) is > 0)
            {
                urgent = true;
                warnings.Insert(0, $"{label} · Kritische Laufwerkswarnung. Daten sofort sichern und Austausch schnellstmöglich veranlassen.");
                continue;
            }
            if (d.HealthStatus == StorageHealthStatus.Warning || h?.CriticalWarning is > 0)
                warnings.Add($"{label} · Aktuelle Laufwerkswarnung. Ursache umgehend prüfen.");
            if (h?.Spare is null || h.CriticalWarning is null || h.WearPercent is not int wear)
            {
                details.Add($"{label} · Keine belastbare Verschleißprognose.");
                continue;
            }
            if (wear >= 100)
            {
                warnings.Add($"{label} · Nennverschleiß erreicht ({wear} %). Vorsorglichen Austausch zeitnah planen.");
                continue;
            }
            bool Same(PhysicalDriveInformation disk) => string.Equals(disk.SerialNumber?.Trim(),
                d.SerialNumber?.Trim(), StringComparison.OrdinalIgnoreCase);
            double? Previous(CheckupSnapshot scan)
            {
                var matches = scan.StorageInformation.PhysicalDrives.Where(Same).ToList();
                if (matches.Count != 1 || matches[0].IsExcludedFromAssessment || matches[0].Model != d.Model
                    || matches[0].CapacityBytes != d.CapacityBytes || matches[0].Health is not { CriticalWarning: not null, Spare: not null } old
                    || old.PowerOnHours > h.PowerOnHours || old.WrittenUnits > h.WrittenUnits) return null;
                return old.WearPercent;
            }
            var projected = NativeBattery.ReliableId(d.SerialNumber) && drives.Count(Same) == 1
                ? Project(wear, history.Select(x => (x.Days, Previous(x.Scan)))) : null;
            var text = $"{label} · Verschleiß {wear} %. ";
            if (projected >= 100)
                warnings.Add(text + "Bei gleichbleibender Nutzung wird die Nennlebensdauer voraussichtlich innerhalb von 365 Tagen erreicht. Austausch planen.");
            else details.Add(text + (projected is double p ? $"Hochrechnung in 365 Tagen ca. {p:F1} %."
                : "Vergleichbare Verlaufsmessungen fehlen."));
        }

        var batteries = session.HardwareInformation.Health?.Batteries ?? [];
        for (int i = 0; i < batteries.Count; i++)
        {
            var b = batteries[i];
            var label = $"Akku {i + 1} {b.Model}".TrimEnd();
            if (b.CapacityPercent is not double capacity || capacity > 100)
            {
                details.Add($"{label} · Keine belastbare Kapazitätsprognose.");
                continue;
            }
            if (capacity <= BatteryServiceLimit)
            {
                warnings.Add($"{label} · Nur {capacity:F1} % der Auslegungskapazität. Laufzeit prüfen und bei Bedarf austauschen.");
                continue;
            }
            double? Loss(CheckupSnapshot scan)
            {
                var matches = scan.HardwareInformation.Health?.Batteries.Where(a => a.Identity == b.Identity).ToList();
                if (matches?.Count != 1 || matches[0].Design != b.Design || matches[0].Relative != b.Relative
                    || matches[0].Cycles > b.Cycles || matches[0].CapacityPercent is not double old || old > 100) return null;
                return 100 - old;
            }
            var loss = !string.IsNullOrEmpty(b.Identity) && batteries.Count(a => a.Identity == b.Identity) == 1
                ? Project(100 - capacity, history.Select(x => (x.Days, Loss(x.Scan)))) : null;
            if (loss >= 100 - BatteryServiceLimit)
                warnings.Add($"{label} · Bei gleichbleibendem Verlauf sinkt die Kapazität innerhalb von 365 Tagen voraussichtlich auf 60 % oder weniger. Austauschbedarf prüfen.");
            else details.Add($"{label} · " + (loss is double x ? $"Hochrechnung in 365 Tagen ca. {100 - x:F1} % der Auslegungskapazität."
                : "Vergleichbare Verlaufsmessungen fehlen."));
        }
        if (session.HardwareInformation.Health?.BatteryQueryComplete != true)
            details.Add("Akkudaten unvollständig.");
        if (drives.Count == 0) details.Add("Keine auswertbaren Laufwerke.");
        assessment.HardwareWarning = warnings.Count == 0 ? "" :
            (urgent ? "ACHTUNG – SOFORTIGER HANDLUNGSBEDARF" : "ACHTUNG – HARDWARE PRÜFEN")
            + Environment.NewLine + string.Join(Environment.NewLine, warnings);
        assessment.HardwareOutlook = "365-Tage-Ausblick · Verschleißgrenzen sind keine Ausfalltermine."
            + Environment.NewLine + string.Join(Environment.NewLine, details);
        assessment.HardwarePlanningHorizon = urgent ? HardwarePlanningHorizon.ConsiderPromptReplacement
            : warnings.Count > 0 ? HardwarePlanningHorizon.ConsiderReplacementPlanning : HardwarePlanningHorizon.NotAvailable;
        assessment.HardwarePlanningSummary = assessment.HardwareOutlook;
    }
}
