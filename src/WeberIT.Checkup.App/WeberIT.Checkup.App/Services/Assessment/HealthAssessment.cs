using WeberIT.Checkup.App.Models;

namespace WeberIT.Checkup.App.Services.Assessment;

internal static class HealthAssessment
{
    internal static void Apply(CheckupSession session, CheckupAssessment assessment, bool scoreHealth = false)
    {
        foreach (var finding in assessment.Findings)
        {
            if (finding.Code is "hardware.memory.very-low" or "hardware.memory.upgrade-recommended"
                or "hardware.storage.relevant-hdd")
            {
                finding.Severity = FindingSeverity.Information;
                finding.AssessmentTarget = FindingAssessmentTarget.InformationOnly;
                if (finding.Code == "hardware.storage.relevant-hdd")
                    finding.Title = "Optional: Wechsel auf SSD";
                else
                {
                    finding.Title = "Optional: Arbeitsspeicher erweitern";
                    finding.Description = $"Installiert: {session.HardwareInformation.InstalledMemory}. "
                        + "Bei hoher Speicherauslastung kann eine Erweiterung die Arbeit erleichtern. "
                        + "Die Kapazität allein ist kein technischer Mangel.";
                }
            }
            if (finding.Code == "hardware.tpm.older-version")
                finding.AssessmentTarget = FindingAssessmentTarget.InformationOnly;
        }

        foreach (var drive in session.StorageInformation.PhysicalDrives.Where(d => !d.IsExcludedFromAssessment))
        {
            if (drive.Health is not { } h) continue;
            var label = $"{drive.DiskNumberText} ({drive.Model})";
            void Report(string key, string reason, FindingSeverity severity)
            {
                assessment.Findings.Add(new CheckupFinding
                {
                    Code = "hardware.storage.sensor-" + key,
                    CauseGroup = "hardware.storage.physical-health",
                    Title = $"{label}: {reason}",
                    Description = severity == FindingSeverity.Critical
                        ? $"{reason}. Datensicherung und Zustand des Laufwerks umgehend prüfen."
                        : $"{reason}. Messwerte und Herstellerdiagnose prüfen.",
                    Category = FindingCategory.Storage, Severity = severity,
                    AssessmentTarget = (severity >= FindingSeverity.Warning || scoreHealth && severity == FindingSeverity.Recommendation)
                        ? FindingAssessmentTarget.HardwareCondition : FindingAssessmentTarget.InformationOnly
                });
            }
            if (h.PredictFailure == true)
                Report("smart", "SMART meldet eine Ausfallprognose", FindingSeverity.Critical);
            if (h.CriticalWarning is byte warning && (warning & 0x3f) != 0)
                Report("nvme", $"NVMe-Warnung 0x{warning:X2}", (warning & 0x0c) != 0
                    ? FindingSeverity.Critical : FindingSeverity.Warning);
            if (assessment.ScoringVersion >= 7 && h.WearPercent is >= 80)
                Report("wear", "Erhöhter Nennverschleiß – siehe Planung", FindingSeverity.Information);
            else if (h.WearPercent >= 100)
                Report("wear", "Nennverschleiß erreicht", FindingSeverity.Warning);
            else if (scoreHealth && h.WearPercent is >= 80)
                Report("wear", "Erhöhter Nennverschleiß", FindingSeverity.Recommendation);
            if (h.ReadErrors > 0 || h.WriteErrors > 0 || h.MediaErrors > 0)
                Report("errors", "Gespeicherte Fehlerzähler prüfen", FindingSeverity.Recommendation);
        }

        var health = session.HardwareInformation.Health;
        if (health is null) return;
        var batterySeverity = !scoreHealth || assessment.ScoringVersion >= 7 ? FindingSeverity.Information
            : health.Batteries.Any(b => b.CapacityPercent is < 60) ? FindingSeverity.Warning
            : health.Batteries.Any(b => b.CapacityPercent is < 80) ? FindingSeverity.Recommendation
            : FindingSeverity.Information;
        if (health.Batteries.Any(b => b.CapacityPercent is < 100))
            assessment.Findings.Add(new()
            {
                Code = "hardware.battery.capacity", CauseGroup = "hardware.battery.capacity",
                Category = FindingCategory.Hardware, Severity = batterySeverity,
                AssessmentTarget = batterySeverity == FindingSeverity.Information
                    ? FindingAssessmentTarget.InformationOnly : FindingAssessmentTarget.HardwareCondition,
                Title = "Akkukapazität unter Auslegung", Description = health.BatteryText
            });
        // Score only evidence with direct CPU/memory relevance. Generic or display-driver
        // events remain diagnostic hints, not an assumed hardware defect.
        var scoredEvents = scoreHealth && health.LogAvailable && session.ScanDate is DateTime date
            ? health.Events.Where(e => e.Latest >= date.AddDays(-7) && e.Latest <= date
                && (e.Level <= 2 || e.Count > 1)
                && (e.Provider == "Microsoft-Windows-WHEA-Logger" && e.Context == "WHEA mit Prozessorbezug"
                    || e.Provider == "Microsoft-Windows-MemoryDiagnostics-Results" && e.Level <= 2)).ToList()
            : new List<HardwareEventGroup>();
        if (health.LogAvailable && session.ScanDate is DateTime scan && health.Events.Any(e =>
            e.Latest >= scan.AddDays(-7) && e.Latest <= scan && (e.Level <= 2 || e.Count > 1)))
            assessment.Findings.Add(new()
            {
                Code = "hardware.events.review", CauseGroup = "hardware.events.review",
                Category = FindingCategory.Hardware, Severity = scoredEvents.Any(e => e.Level <= 2)
                    ? FindingSeverity.Warning : FindingSeverity.Recommendation,
                AssessmentTarget = scoredEvents.Count > 0
                    ? FindingAssessmentTarget.HardwareCondition : FindingAssessmentTarget.InformationOnly,
                Title = "Hardwareereignisse prüfen",
                Description = "Ein Fehler oder eine wiederholte Warnung mit aktuellem Eintrag wurde protokolliert. "
                    + "Zeitpunkt und Häufigkeit im Systemprotokoll prüfen. Ein Defekt ist damit nicht bestätigt."
            });
    }

    internal static bool HasWindowsStatus(PhysicalDriveInformation disk) =>
        disk.HealthStatus is StorageHealthStatus.Healthy or StorageHealthStatus.Critical or StorageHealthStatus.Warning;

    internal static bool HasCondition(PhysicalDriveInformation disk) =>
        HasWindowsStatus(disk) || disk.Health?.PredictFailure is not null || disk.Health?.CriticalWarning is not null;

    internal static void DescribeCoverage(CheckupSession session, CheckupAssessment assessment, bool scoreHealth = false)
    {
        var disks = session.StorageInformation.PhysicalDrives.Where(d => !d.IsExcludedFromAssessment).ToList();
        var condition = assessment.HardwareCondition;
        var health = session.HardwareInformation.Health;
        var known = disks.Count(HasCondition);
        if (known == 0 || !session.StorageInformation.IsAnalysisSuccessful)
        {
            assessment.HardwarePlanningHorizon = HardwarePlanningHorizon.NotAvailable;
            assessment.HardwarePlanningSummary = "Laufwerkszustand nicht ausreichend beurteilbar.";
            condition.Score = null;
            condition.Rating = ConditionRating.NotAvailable;
            condition.DataQuality = AssessmentDataQuality.NotAvailable;
            condition.Summary = "Kein belastbarer physischer Laufwerkszustand verfügbar.";
        }
        else if (condition.Score.HasValue && (known < disks.Count || health is not { LogAvailable: true, LogTruncated: false }
            || scoreHealth && (disks.Any(d => d.Health?.PredictFailure is null && d.Health?.CriticalWarning is null)
                || health is not { BatteryQueryComplete: true }
                || health.Batteries.Any(b => !b.CapacityPercent.HasValue))))
        {
            condition.DataQuality = AssessmentDataQuality.Limited;
        }
        condition.Summary += $" Laufwerkszustand auswertbar: {known} von {disks.Count}. "
            + (scoreHealth ? "Die Bewertung umfasst nur verfügbare Daten einschließlich auswertbarer Akku- und relevanter Hardwareereignisse."
                : "Die Bewertung umfasst nur verfügbare Daten. Ereignisse und Akkukapazität dienen der Einordnung.");
        if (scoreHealth)
            condition.Summary += $" SMART/NVMe-Status: {disks.Count(d => d.Health?.PredictFailure is not null || d.Health?.CriticalWarning is not null)} von {disks.Count}; "
                + $"Verschleißwert: {disks.Count(d => d.Health?.WearPercent is not null)} von {disks.Count}. "
                + (health is { BatteryQueryComplete: true, Batteries.Count: 0 } ? "Kein auswertbarer Akku vorhanden. "
                    : $"Akkukapazität: {health?.Batteries.Count(b => b.CapacityPercent.HasValue) ?? 0} von {health?.Batteries.Count ?? 0}. ")
                + (health is { LogAvailable: true, LogTruncated: false } ? "Hardwareprotokoll ausgewertet." : "Hardwareprotokoll fehlt oder ist unvollständig.");
        if (condition.DataQuality != AssessmentDataQuality.Good
            && assessment.HardwarePlanningHorizon == HardwarePlanningHorizon.LongTermSuitable)
        {
            assessment.HardwarePlanningHorizon = HardwarePlanningHorizon.NotAvailable;
            assessment.HardwarePlanningSummary = "Für eine langfristige Einschätzung fehlen Messwerte.";
        }
        if (scoreHealth && assessment.HardwarePlanningHorizon == HardwarePlanningHorizon.LongTermSuitable
            && assessment.Findings.Any(f => f.AssessmentTarget == FindingAssessmentTarget.HardwareCondition
                && f.Severity >= FindingSeverity.Recommendation))
        {
            assessment.HardwarePlanningHorizon = HardwarePlanningHorizon.NotAvailable;
            assessment.HardwarePlanningSummary = "Vor einer langfristigen Einschätzung die erkannten Hardwarebefunde prüfen.";
        }
        if (condition.Score.HasValue && known == disks.Count && assessment.Findings.Any(f => f.Code is "hardware.memory.very-low"
            or "hardware.memory.upgrade-recommended" or "hardware.storage.relevant-hdd")
            && !assessment.Findings.Any(f => f.AssessmentTarget == FindingAssessmentTarget.HardwareCondition
                && f.Severity >= (scoreHealth ? FindingSeverity.Recommendation : FindingSeverity.Warning)))
        {
            assessment.HardwarePlanningHorizon = HardwarePlanningHorizon.ConsiderUpgrade;
            assessment.HardwarePlanningSummary = string.Join(" · ", assessment.Findings
                .Where(f => f.Title.StartsWith("Optional:", StringComparison.Ordinal)).Select(f => f.Title));
        }
    }
}
