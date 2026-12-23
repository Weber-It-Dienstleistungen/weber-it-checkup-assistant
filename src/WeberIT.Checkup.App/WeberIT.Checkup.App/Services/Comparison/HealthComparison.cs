using WeberIT.Checkup.App.Models;
using WeberIT.Checkup.App.Services.Assessment;

namespace WeberIT.Checkup.App.Services.Comparison;

internal static class HealthComparison
{
    private static IEnumerable<PhysicalDriveInformation> Drives(CheckupSnapshot scan) =>
        scan.StorageInformation.PhysicalDrives.Where(d => !d.IsExcludedFromAssessment);

    internal static bool SameCoverage(CheckupSnapshot before, CheckupSnapshot after)
    {
        static IEnumerable<string> Keys(CheckupSnapshot scan) =>
            Drives(scan).Select(d => string.Join("|", d.SerialNumber, d.Model, d.CapacityBytes,
                string.IsNullOrWhiteSpace(d.SerialNumber) ? d.DiskNumber : null,
                HealthAssessment.HasWindowsStatus(d), d.Health?.PredictFailure.HasValue,
                d.Health?.CriticalWarning.HasValue, d.Health?.WearPercent.HasValue,
                d.Health?.ReadErrors.HasValue, d.Health?.WriteErrors.HasValue, d.Health?.MediaErrors.HasValue))
            .OrderBy(k => k, StringComparer.Ordinal);
        if (!Keys(before).SequenceEqual(Keys(after))) return false;
        if (before.Assessment.ScoringVersion < 6) return true;
        static string Coverage(CheckupSnapshot scan)
        {
            var health = scan.HardwareInformation.Health;
            return health is null ? "missing" : $"{health.BatteryQueryComplete}|{health.Batteries.Count}|"
                + $"{health.Batteries.Count(b => b.CapacityPercent.HasValue)}|{health.LogAvailable}|{health.LogTruncated}";
        }
        return Coverage(before) == Coverage(after);
    }

    internal static string Describe(CheckupSnapshot before, CheckupSnapshot after)
    {
        if (before.Assessment.ScoringVersion < 5 || after.Assessment.ScoringVersion < 5) return "";
        var lines = new List<string>();
        void Add(string title, CheckupSnapshot scan)
        {
            lines.Add(title);
            if (scan.Assessment.ScoringVersion >= 7) lines.Add(scan.Assessment.HardwareOutlook);
            foreach (var disk in Drives(scan))
            {
                lines.Add($"{disk.DiskNumberText} · {disk.Manufacturer} {disk.Model} · {disk.HealthStatusText}");
                lines.Add(disk.Health?.Summary ?? "Erweiterte Messwerte nicht verfügbar.");
            }
            lines.Add(scan.HardwareInformation.Health?.Summary ?? "Akku und Ereignisprotokoll nicht ausgewertet.");
            lines.AddRange(scan.Assessment.Findings.Where(f => f.Title.StartsWith("Optional:", StringComparison.Ordinal))
                .Select(f => f.Title).Distinct());
        }
        Add("Hardwaremesswerte vor dem Checkup", before);
        Add("Hardwaremesswerte nach dem Checkup", after);
        return string.Join(Environment.NewLine, lines);
    }
}
