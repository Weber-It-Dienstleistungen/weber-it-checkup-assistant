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
        Test("V7: RAM, HDD und Betriebsstunden neutral", entry.ScoringVersion == 7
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
        Test("Verschleiß allein neutral", wearScore == 100);
        drive.Health.MediaErrors = 1;
        Test("Medienfehler trotz neutralem Verschleiß erkannt", Assess().HardwareCondition.Score < wearScore);
        drive.Health.MediaErrors = null;
        drive.Health.WearPercent = null;
        health.BatteryQueryComplete = true;
        health.Batteries.Add(new() { Design = 100, Full = 100 });
        Test("Gesunder Akku neutral", Assess().HardwareCondition.Score == 100);
        health.Batteries[0].Full = 70;
        var batteryAssessment = Assess();
        Test("Verringerte Kapazität allein neutral", batteryAssessment.HardwareCondition.Score == 100
            && batteryAssessment.Findings.Any(f => f.Code == "hardware.battery.capacity" && f.AssessmentTarget == FindingAssessmentTarget.InformationOnly));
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
        Test("Nennverschleiß allein neutral", Assess().HardwareCondition.Score == 100);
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

        var nativeBattery = Hardware.NativeBattery.Parse(Convert.FromHexString(
            "00000080000000004C496F6E528100005281000040090000DC0F0000000000006A000000"));
        Test("Battery API Feldpositionen", nativeBattery is { Design: 33106, Full: 33106, Cycles: 106, Relative: false });
        Test("USV und unvollständige Batterieantwort ausgeschlossen", Hardware.NativeBattery.Parse(new byte[36]) is null
            && Hardware.NativeBattery.Parse(new byte[12]) is null);

        var sample = new CheckupSession { ScanDate = now };
        sample.HardwareInformation.InstalledMemory = "8 GB";
        var ssdHealth = new DriveHealth { WearPercent = 0 };
        bytes[48] = 0;
        bytes[51] = 100;
        bytes[52] = 5;
        bytes[53] = 40;
        BitConverter.TryWriteBytes(bytes.AsSpan(96), 86414458UL);
        DriveHealthReader.DecodeNvme(bytes, ssdHealth);
        Test("Gerätewert vor Windows-Nullwert", ssdHealth is { WearPercent: 40, Spare: 100, SpareThreshold: 5,
            WrittenUnits: 86414458, UnsafeShutdowns: 0 });
        var disk = new PhysicalDriveInformation { DiskNumber = 0, BusType = StorageBusType.Raid, MediaType = StorageMediaType.Ssd,
            Model = "Test NVMe", SerialNumber = "SSD-001", IsSystemDrive = true, HealthStatus = StorageHealthStatus.Healthy,
            Health = ssdHealth };
        sample.StorageInformation.PhysicalDrives.Add(disk);
        var cell = new BatteryHealth { Identity = "battery-A", Design = 100, Full = 80 };
        sample.HardwareInformation.Health = new() { BatteryQueryComplete = true, Batteries = [cell], LogAvailable = true };
        CheckupAssessment Forecast() => sample.Assessment = service.Assess(sample);
        Test("Erster Scan ohne Hochrechnung", Forecast().HardwareWarning == "" && sample.Assessment.HardwareOutlook.Contains("fehlen"));
        var prior = CheckupSnapshot.Capture(sample);
        prior.ScanDate = now.AddDays(-365);
        sample.CustomerCheckupVisits.Add(new() { Status = CustomerCheckupVisitStatus.Completed, AfterCheckup = prior });
        ssdHealth.WearPercent = 70;
        cell.Full = 70;
        var forecast = Forecast();
        Test("Genau 365 Tage und beide Komponenten", forecast.HardwareWarning.Contains("Test NVMe")
            && forecast.HardwareWarning.Contains("Akku 1") && forecast.HardwareCondition.Score == 100);
        Test("Warnung bleibt im Snapshot", CheckupSnapshot.Capture(sample).Assessment.HardwareWarning == forecast.HardwareWarning);
        prior.ScanDate = now.AddDays(-366);
        Test("Grenze erst nach 365 Tagen", Forecast().HardwareWarning == "");
        prior.ScanDate = now.AddDays(-89);
        Test("Kurzer Messabstand", Forecast().HardwareWarning == "");
        prior.ScanDate = now.AddDays(-180);
        disk.SerialNumber = "SSD-002";
        cell.Identity = "battery-B";
        Test("Komponententausch", Forecast().HardwareWarning == "");
        disk.SerialNumber = "SSD-001";
        cell.Identity = "battery-A";
        cell.CapacityLimitation = "Unbestätigt";
        prior.StorageInformation.PhysicalDrives.Single().Health!.Spare = null;
        Test("Altes Adapterprotokoll nicht als Gerätehistorie verwenden", Forecast().HardwareWarning == "");
        prior.StorageInformation.PhysicalDrives.Single().Health!.CriticalWarning = null;
        Test("Unvergleichbarer Windows-Wert und fehlende Akkureferenz", Forecast().HardwareWarning == "");
        ssdHealth.WearPercent = 100;
        Test("Nennlebensdauer ohne Punktabzug", Forecast().HardwareWarning.Contains("Nennverschleiß")
            && sample.Assessment.HardwareCondition.Score == 100);
        ssdHealth.PredictFailure = true;
        Test("Akute SMART-Warnung auch ohne Verlauf", Forecast().HardwareWarning.Contains("SOFORT")
            && sample.Assessment.HardwareCondition.Score < 100);
        Test("Veraltete Messung verworfen", HardwareForecast.Project(95, [(731, 80)]) is null);
        Test("Keine Hochrechnung mit fehlender Zwischenmessung", HardwareForecast.Project(95, [(10, null), (180, 80)]) is null);
        Test("Rückläufiger Verschleiß verwirft Trend", HardwareForecast.Project(95, [(20, 96), (200, 80)]) is null);

        var older = new CheckupSession { ScanDate = now };
        older.HardwareInformation.InstalledMemory = "8 GB";
        older.StorageInformation.PhysicalDrives.Add(new() { IsSystemDrive = true, HealthStatus = StorageHealthStatus.Healthy,
            MediaType = StorageMediaType.Ssd, Health = new() { WearPercent = 85 } });
        older.Assessment = service.Assess(older);
        older.Assessment.ScoringVersion = 6;
        var active = new CustomerCheckupVisit { StartedAt = now, BeforeCheckup = CheckupSnapshot.Capture(older) };
        older.CustomerCheckupVisits.Add(active);
        var control = CheckupSnapshot.Capture(older).RestoreAsSession();
        control.ScanDate = now.AddMinutes(10);
        var v6 = service.AssessCompletion(control, older, active, new DateTimeOffset(now.AddMinutes(5)));
        Test("V6-Abschluss gewichtet weiterhin Verschleiß", v6.ScoringVersion == 6 && v6.HardwareCondition.Score < 100);

        return $"Alle {passed.Count} Gesundheits- und Vergleichstests bestanden." + Environment.NewLine
            + string.Join(Environment.NewLine, passed);
    }
}
#endif
