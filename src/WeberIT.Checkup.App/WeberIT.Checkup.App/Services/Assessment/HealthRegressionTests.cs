#if DEBUG
using WeberIT.Checkup.App.Models;
using WeberIT.Checkup.App.Services.Storage;
using WeberIT.Checkup.App.Services.Comparison;
using WeberIT.Checkup.App.Services.Reports;

namespace WeberIT.Checkup.App.Services.Assessment;

public static class HealthRegressionTests
{
    public static string RunAll()
    {
        var passed = new List<string>();
        void Test(string name, bool ok)
        {
            if (!ok) throw new InvalidOperationException(name);
            passed.Add(name);
        }

        var service = new CheckupAssessmentService([new StorageAssessmentRule(), new MemoryAssessmentRule()],
            new SystemConditionAssessmentService(), new HardwareConditionAssessmentService());
        var now = new DateTime(2026, 12, 21, 12, 0, 0, DateTimeKind.Local);
        var scan = new CheckupSession { ScanDate = now };
        scan.HardwareInformation.InstalledMemory = "8 GB";
        var health = scan.HardwareInformation.Health = new HardwareHealth { LogAvailable = true };
        var drive = new PhysicalDriveInformation
        {
            Model = "Test", DiskNumber = 0, IsSystemDrive = true, MediaType = StorageMediaType.Hdd,
            HealthStatus = StorageHealthStatus.Healthy, Health = new DriveHealth { PowerOnHours = 50000 }
        };
        scan.StorageInformation.PhysicalDrives.Add(drive);
        CheckupAssessment Assess() => scan.Assessment = service.Assess(scan);
        var entry = Assess();
        Test("V6: RAM, HDD und Betriebsstunden neutral", entry.ScoringVersion == 6
            && entry.HardwareCondition.Score == 100 && entry.Findings.Count(f => f.Title.StartsWith("Optional:")) == 2);
        Test("Keine Pflichtaufgabe zur Aufrüstung", !scan.TaskList.Tasks.Any(t => t.TaskCode.StartsWith("task.hardware.")));
        var visit = new CustomerCheckupVisit { StartedAt = now, BeforeCheckup = CheckupSnapshot.Capture(scan) };
        visit.BeforeCheckup.Assessment.ScoringVersion = 4;
        scan.CustomerCheckupVisits.Add(visit);
        var after = CheckupSnapshot.Capture(scan).RestoreAsSession();
        after.ScanDate = now.AddMinutes(10);
        var legacy = service.AssessCompletion(after, scan, visit, new DateTimeOffset(now.AddMinutes(5)));
        Test("V4-Abschluss behält alte Regeln", legacy.ScoringVersion == 4 && legacy.HardwareCondition.Score < 100);
        after.StorageInformation.PhysicalDrives.Single().MediaType = StorageMediaType.Ssd;
        var ramOnly = service.AssessCompletion(after, scan, visit, new DateTimeOffset(now.AddMinutes(5)));
        Test("V4: RAM allein kann 95 Punkte erklären", ramOnly.HardwareCondition.Score == 95);
        scan.DeviceInformation.Name = "SYNTHETIC-DEVICE";
        scan.DeviceInformation.SerialNumber = "FAKE-TEST-ONLY-010101";
        drive.HealthStatus = StorageHealthStatus.Unknown;
        Test("Fehlender Zustand bleibt offen", Assess().HardwareCondition.Score is null);
        drive.Health.PredictFailure = true;
        Test("SMART trotz unbekanntem Windows-Status", Assess().HardwareCondition.Score < 100
            && scan.TaskList.Tasks.Any(t => t.TaskCode == "task.storage.physical-health"));
        var saved = CheckupSnapshot.Capture(scan);
        drive.Health.PredictFailure = null;
        Test("Snapshot unabhängig", saved.StorageInformation.PhysicalDrives.Single().Health?.PredictFailure == true);
        Test("Verlorene Messquelle", !HealthComparison.SameCoverage(saved, CheckupSnapshot.Capture(scan)));
        var healthVisit = new CustomerCheckupVisit { StartedAt = now, BeforeCheckup = saved };
        scan.CustomerCheckupVisits.Add(healthVisit);
        scan.ScanDate = now.AddMinutes(10);
        Assess();
        var comparer = new CustomerCheckupComparisonService(new DeviceIdentityService());
        var lost = comparer.Compare(healthVisit, scan, scan);
        Test("SMART-Ausfallprognose ohne Folgemessung bleibt ungeklärt",
            lost.Findings.Any(f => f.Code == "hardware.storage.sensor-smart"
                && f.Status == CustomerCheckupFindingComparisonStatus.NotReevaluatable)
            && !lost.HardwareScore.IsComparable && lost.HealthDetails.Contains("Ausfallprognose"));
        drive.Health.PredictFailure = false;
        Assess();
        var cleared = comparer.Compare(healthVisit, scan, scan);
        Test("SMART erneut auswertbar", cleared.Findings.Any(f => f.Code == "hardware.storage.sensor-smart"
            && f.Status == CustomerCheckupFindingComparisonStatus.Resolved));
        drive.Health.PredictFailure = null;
        drive.HealthStatus = StorageHealthStatus.Healthy;
        drive.Health.MediaErrors = 1;
        Test("Nicht korrigierbare Fehler als Prüfbedarf gewichtet", Assess().HardwareCondition.Score < 100);
        drive.Health.MediaErrors = null;
        drive.Health.WearPercent = 85;
        var wearScore = Assess().HardwareCondition.Score;
        Test("Erhöhter Verschleiß gewichtet", wearScore < 100);
        drive.Health.MediaErrors = 1;
        Test("Datenträgerbefunde werden nicht doppelt abgezogen", Assess().HardwareCondition.Score == wearScore);
        drive.Health.MediaErrors = null;
        drive.Health.WearPercent = null;
        health.BatteryQueryComplete = true;
        health.Batteries.Add(new() { Design = 100, Full = 100 });
        Test("Gesunder Akku neutral", Assess().HardwareCondition.Score == 100);
        health.Batteries[0].Full = 70;
        var batteryAssessment = Assess();
        Test("Verschlissener Akku gewichtet", batteryAssessment.HardwareCondition.Score < 100
            && batteryAssessment.Findings.Any(f => f.Code == "hardware.battery.capacity" && f.AssessmentTarget == FindingAssessmentTarget.HardwareCondition));
        var batterySnapshot = CheckupSnapshot.Capture(scan);
        health.Batteries[0].Full = null;
        Test("Fehlender Akkumesswert nicht als Defekt gewertet", Assess().HardwareCondition.Score == 100
            && !HealthComparison.SameCoverage(batterySnapshot, CheckupSnapshot.Capture(scan)));
        health.Batteries.Clear();
        var v5Visit = new CustomerCheckupVisit { StartedAt = now, BeforeCheckup = CheckupSnapshot.Capture(scan) };
        v5Visit.BeforeCheckup.ScanDate = now;
        v5Visit.BeforeCheckup.Assessment.ScoringVersion = 5;
        var v5After = CheckupSnapshot.Capture(scan).RestoreAsSession();
        v5After.ScanDate = now.AddMinutes(10);
        v5After.HardwareInformation.Health!.Batteries.Add(new() { Design = 100, Full = 50 });
        var v5Working = CheckupSnapshot.Capture(scan).RestoreAsSession();
        v5Working.CustomerCheckupVisits.Add(v5Visit);
        var v5Result = service.AssessCompletion(v5After, v5Working, v5Visit, new DateTimeOffset(now.AddMinutes(5)));
        Test("V5 bleibt trotz neuer V6-Regeln unverändert", v5Result.ScoringVersion == 5 && v5Result.HardwareCondition.Score == 100
            && !v5After.TaskList.Tasks.Any(t => t.TaskCode == "task.hardware.battery"));
        drive.Health.WearPercent = 100;
        Test("Nennverschleiß als Warnung", Assess().HardwareCondition.Score < 100);
        drive.Health.WearPercent = null;
        health.Events.Add(new() { Count = 1, Level = 2, Latest = now.AddDays(-12) });
        Test("Alter Einzelbefund neutral", !Assess().Findings.Any(f => f.Code == "hardware.events.review"));
        health.Events[0].Latest = now.AddHours(-2);
        Test("Aktueller Fehler zur Prüfung", Assess().Findings.Any(f => f.Code == "hardware.events.review")
            && scan.Assessment.HardwareCondition.Score == 100);
        health.Events[0].Provider = "Microsoft-Windows-WHEA-Logger";
        health.Events[0].Context = "WHEA mit Prozessorbezug";
        Test("Belastbare WHEA-Ereignisse gewichtet", Assess().HardwareCondition.Score < 100);
        health.Events.Clear();
        Test("Akku ohne Nennwert", new BatteryHealth { Design = 0, Full = 40 }.CapacityPercent is null);
        Test("Akkuverhältnis", new BatteryHealth { Design = 50, Full = 40 }.CapacityPercent == 80);
        var bytes = new byte[560];
        bytes[0] = bytes[4] = 48;
        bytes[8] = 3;
        bytes[12] = 2;
        bytes[24] = 40;
        bytes[29] = 2;
        var nvme = new DriveHealth();
        DriveHealthReader.DecodeNvme(bytes, nvme);
        Test("Leeres NVMe-Protokoll", nvme.CriticalWarning is null);
        bytes[48] = 4;
        bytes[49] = 44;
        bytes[50] = 1;
        bytes[53] = 42;
        bytes[176] = 15;
        DriveHealthReader.DecodeNvme(bytes.AsSpan(0, 559), nvme);
        Test("Verkürztes NVMe-Protokoll", nvme.CriticalWarning is null);
        DriveHealthReader.DecodeNvme(bytes, nvme);
        Test("NVMe-Feldpositionen", nvme.CriticalWarning == 4 && nvme.TemperatureC == 27
            && nvme.WearPercent == 42 && nvme.PowerOnHours == 15);
        var ata = new byte[512];
        ata[0] = 1;
        ata[2] = 197;
        Test("Ungültige SMART-Prüfsumme", DriveHealthReader.SmartAttributes(ata) is null);
        ata[511] = 58;
        Test("SMART-Rohbytes", DriveHealthReader.SmartAttributes(ata)?.Contains("C5=") == true);
        var area = new CustomerCheckupAreaComparison { BeforePackageCount = 3, AfterPackageCount = 2,
            Status = CustomerCheckupAreaComparisonStatus.UnchangedNeedsAttention };
        Test("Teilverbesserung bei drei auf zwei Paketen", CustomerCheckupReportWording.TechnicalStatus(area)
            .StartsWith("Teilweise verbessert"));
        Test("Arbeitsfläche bei 150 %", Infrastructure.WindowLayout.Limits(1920, 1032, 1.5, 1.5) == (1280d, 688d));
        Test("Arbeitsfläche bei 200 %", Infrastructure.WindowLayout.Limits(1366, 725, 2, 2) == (683d, 362d));
        drive.Health.CriticalWarning = 4;
        Test("NVMe-Zuverlässigkeitswarnung begrenzt Score", Assess().HardwareCondition.Score <= 30);
        drive.IsVirtual = true;
        Test("Virtuelles Laufwerk ausgeschlossen", !Assess().Findings.Any(f => f.Code.StartsWith("hardware.storage.sensor-")));
        var ssd = new PhysicalDriveInformation { DiskNumber = 0, SerialNumber = "X", Health = new(), MediaType = StorageMediaType.Ssd };
        const string counters = """[{"Number":0,"Serial":"X","Temperature":60,"Wear":0,"Hours":null,"Reads":null}]""";
        DriveHealthReader.MergeCounters([ssd], counters.Replace("X", "Y"));
        Test("Abweichende Seriennummer verworfen", ssd.Health.Source is null);
        DriveHealthReader.MergeCounters([ssd, new() { DiskNumber = 0 }], counters);
        Test("Mehrdeutige Zuordnung verworfen", ssd.Health.Source is null);
        DriveHealthReader.MergeCounters([ssd], "[null,{}]");
        DriveHealthReader.MergeCounters([ssd], "ungültig");
        DriveHealthReader.MergeCounters([ssd], """[{"Number":0,"Temperature":0,"Wear":255}]""");
        Test("Leere oder unbrauchbare Quelle", ssd.Health.Source is null);
        DriveHealthReader.MergeCounters([ssd], counters);
        Test("Null Prozent Verschleiß und unbekannte Zähler", ssd.Health.TemperatureC == 60
            && ssd.Health.WearPercent == 0 && ssd.Health.PowerOnHours is null && ssd.Health.ReadErrors is null
            && ssd.Health.Source?.Contains("PowerShell") == true);
        DriveHealthReader.MergeCounters([ssd], """[{"Number":0,"Temperature":70,"Wear":5,"Hours":71000}]""");
        Test("Nur Lücken ergänzen", ssd.Health.TemperatureC == 60 && ssd.Health.WearPercent == 0 && ssd.Health.PowerOnHours == 71000);
        var battery = new BatteryHealth { Design = 33106, Full = 33106, Cycles = 106 };
        Hardware.BatteryCapacityCheck.Verify([battery, new BatteryHealth { Design = 25000, Full = 24000 }]);
        Test("Identische Werte ohne Verlauf", battery.CapacityPercent is null && battery.Summary.Contains("106"));
        const string report = """
            <BatteryReport xmlns="urn:test"><Batteries><Battery><DesignCapacity>33106</DesignCapacity>
            <FullChargeCapacity>33106</FullChargeCapacity></Battery></Batteries>
            <CapacityHistory><Entry DesignCapacity="34911" FullChargeCapacity="34911"/>
            <Entry DesignCapacity="33106" FullChargeCapacity="33106"/></CapacityHistory></BatteryReport>
            """;
        Hardware.BatteryCapacityCheck.CheckHistory(battery, System.Xml.Linq.XDocument.Parse(report));
        Test("Mitwandernde Nennkapazität", battery.CapacityPercent is null && battery.Summary.Contains("Veränderliche"));
        health.Batteries.Add(battery);
        Test("Einschränkung bleibt gespeichert", CheckupSnapshot.Capture(scan).HardwareInformation.Health!.Batteries
            .Single().CapacityPercent is null);
        health.Batteries.Clear();
        Hardware.BatteryCapacityCheck.CheckHistory(battery, System.Xml.Linq.XDocument.Parse(
            report.Replace("34911\" FullChargeCapacity=\"34911", "33106\" FullChargeCapacity=\"32000")));
        Test("Stabile Nennkapazität mit abweichender Vollladung", battery.CapacityPercent == 100);
        var partial = new CustomerCheckupAreaComparison { AreaCode = "program-updates", IsAfterEvaluable = true, AfterPackageCount = 0 };
        Test("Fehlender Erstscan ist kein Nullbefund", CustomerCheckupReportWording.AreaPackageCount(partial, true) == "k. A."
            && CustomerCheckupReportWording.AreaPackageCount(partial, false) == CustomerCheckupReportWording.PackageCount(0));

        return $"Alle {passed.Count} Gesundheits- und Vergleichstests bestanden." + Environment.NewLine
            + string.Join(Environment.NewLine, passed);
    }
}
#endif
