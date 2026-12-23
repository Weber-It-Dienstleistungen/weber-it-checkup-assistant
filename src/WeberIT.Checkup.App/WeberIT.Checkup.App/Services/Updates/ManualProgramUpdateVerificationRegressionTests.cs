#if DEBUG
using WeberIT.Checkup.App.Models;

namespace WeberIT.Checkup.App.Services.Updates;

public static class ManualProgramUpdateVerificationRegressionTests
{
    public static string RunAll()
    {
        var results = new List<string>();
        void Run(string title, Action test)
        {
            try { test(); results.Add("OK: " + title); }
            catch (Exception exception) { throw new InvalidOperationException(title, exception); }
        }

        Run("Manuelle Zielversion mit Pruefquelle wird separat dokumentiert", () =>
        {
            var (session, visit, update) = Scenario();
            var result = ManualProgramUpdateVerificationService.CreateResult(session, visit,
                update, "2.0", "Info-Dialog des Programms", DateTimeOffset.Now);
            Require(result.ManualProgramUpdateVerification?.VisitId == visit.Id
                && result.ManualProgramUpdateVerification.ObservedVersion == "2.0"
                && result.Status == CheckupTaskActionStatus.Successful);
            Require(session.ProgramUpdateInformation.AvailableUpdateCount == 1
                && session.TaskList.Tasks[0].Status == CheckupTaskStatus.Open);
            session.TaskList.AddTaskActionResult(session.TaskList.Tasks[0], result);
            var restored = CheckupSnapshot.Capture(session).RestoreAsSession();
            Require(restored.TaskList.Tasks[0].ActionResults[0]
                .ManualProgramUpdateVerification?.Evidence == "Info-Dialog des Programms");
            Require(ManualProgramUpdateVerificationService.GetCandidates(session, visit).Count == 0);
        });
        Run("Abweichende Version oder fehlender Nachweis wird abgewiesen", () =>
        {
            var (session, visit, update) = Scenario();
            Reject(() => ManualProgramUpdateVerificationService.CreateResult(session, visit,
                update, "1.0", "Info", DateTimeOffset.Now));
            Reject(() => ManualProgramUpdateVerificationService.CreateResult(session, visit,
                update, "2.0", "", DateTimeOffset.Now));
        });
        Run("Fremdes Paket und fremder Vorgang werden abgewiesen", () =>
        {
            var (session, visit, update) = Scenario();
            Reject(() => ManualProgramUpdateVerificationService.CreateResult(session, visit,
                new AvailableProgramUpdate { PackageId = "Other.App", Source = "winget", InstalledVersion = "1.0", AvailableVersion = "2.0" },
                "2.0", "Info", DateTimeOffset.Now));
            Require(ManualProgramUpdateVerificationService.GetCandidates(session, new CustomerCheckupVisit()).Count == 0);
        });
        Run("Unvollstaendiger Eingangsscan erlaubt keine Versionsbestaetigung", () =>
        {
            var (session, visit, _) = Scenario();
            visit.BeforeCheckup.ProgramUpdateInformation.IsResultTruncated = true;
            Require(ManualProgramUpdateVerificationService.GetCandidates(session, visit).Count == 0);
        });
        Run("WinGet-Anzeige unterscheidet Nullbefund von fehlender Auswertung", () =>
        {
            var info = new ProgramUpdateInformation();
            Require(info.EmptyUpdateListText.Contains("Keine auswertbare"));
            info.IsWingetAvailable = true; info.IsAnalysisPerformed = true; info.IsAnalysisSuccessful = true;
            Require(info.EmptyUpdateListText.Contains("Keine auswertbare") && info.AvailableUpdateCountText != "0");
            info.AnalysisDate = DateTime.Now;
            Require(info.EmptyUpdateListText.Contains("Keine ausstehenden") && info.WingetAvailabilityText == "Ja");
            info.IsAnalysisSuccessful = false;
            Require(info.EmptyUpdateListText.Contains("Keine auswertbare"));
        });
        Run("Edge akzeptiert die neuere Herstellerversion und sperrt eine Wiederholung", () =>
        {
            var (session, visit, update) = Scenario("159.0.4402.70");
            var task = session.TaskList.Tasks.Single();
            var builder = new Tasks.ProgramUpdateActionPlanBuilder();
            var selection = new ProgramUpdateActionSelection { PackageId = update.PackageId, Source = update.Source };
            builder.Build(task, session.ProgramUpdateInformation, [selection]);
            var action = ManualProgramUpdateVerificationService.CreateResult(session, visit,
                update, "159.0.4402.72", "Edge – Info", DateTimeOffset.Now);
            session.TaskList.AddTaskActionResult(task, action);
            var restored = CheckupSnapshot.Capture(session).RestoreAsSession();
            var status = ProgramUpdatePackageWorkStatusService.Evaluate(
                restored.ProgramUpdateInformation, restored.TaskList).Single();
            Require(status.State == ProgramUpdatePackageWorkState.ManuallyConfirmed
                && !status.CanOfferInstallation && status.Explanation.Contains("159.0.4402.72"));
            Reject(() => builder.Build(task, session.ProgramUpdateInformation, [selection]));
            Require(ManualProgramUpdateVerificationService.GetCandidates(session, visit).Count == 0);
        });
        Run("Numerische Komponenten statt alphabetischer Reihenfolge", () =>
        {
            Require(ProgramVersionComparison.MeetsTarget("2.10", "2.9"));
            Require(!ProgramVersionComparison.MeetsTarget("2.9", "2.10"));
            Require(ProgramVersionComparison.MeetsTarget("2026.12.21.1.10", "2026.12.21.1.9"));
        });
        Run("Unbekannte Schemata werden nicht automatisch geordnet", () =>
        {
            Require(!ProgramVersionComparison.MeetsTarget("3.0-beta", "2.0"));
            Require(!ProgramVersionComparison.MeetsTarget("2.1.0", "2.0"));
            Require(!ProgramVersionComparison.MeetsTarget("Unknown", "Unknown"));
            Require(!ProgramVersionComparison.MeetsTarget("2..3", "2.0.1"));
            Require(ProgramVersionComparison.MeetsTarget("2.0-rc1", "2.0-rc1"));
        });
        Run("Spätere WinGet-Meldung trotz Herstellerbestätigung zeigt Konflikt", () =>
        {
            var (session, visit, update) = Scenario();
            Confirm(session, visit, update);
            var scan = Rescan(visit, "2.1");
            var status = ProgramUpdatePackageWorkStatusService.Evaluate(scan.ScanInformation, session.TaskList).Single();
            Require(status.State == ProgramUpdatePackageWorkState.SourceConflict
                && status.NeedsManualReview && !status.CanOfferInstallation);
            Require(ManualProgramUpdateVerificationService.GetCandidates(session, visit).Count == 0);
        });
        Run("Neues Ziel nach Bestätigung bleibt bearbeitbar", () =>
        {
            var (session, visit, update) = Scenario();
            Confirm(session, visit, update);
            var scan = Rescan(visit, "2.3");
            var status = ProgramUpdatePackageWorkStatusService.Evaluate(scan.ScanInformation, session.TaskList).Single();
            Require(status.CanOfferInstallation && status.State == ProgramUpdatePackageWorkState.NewTarget);
            Require(ManualProgramUpdateVerificationService.GetCandidates(session, visit).Single().AvailableVersion == "2.3");
            Require(visit.BeforeCheckup.ProgramUpdateInformation.AvailableUpdates.Single().AvailableVersion == "2.0");
            Reject(() => ManualProgramUpdateVerificationService.CreateResult(session, visit,
                update, "2.3", "Info", DateTimeOffset.Now));
        });
        Run("Zuverlässiger Nullbefund entfernt alte Kandidaten ohne Veränderung des Eingangs", () =>
        {
            var (session, visit, _) = Scenario();
            Rescan(visit, null);
            Require(ManualProgramUpdateVerificationService.GetCandidates(session, visit).Count == 0);
            Require(visit.BeforeCheckup.ProgramUpdateInformation.AvailableUpdateCount == 1);
        });
        Run("Fehlerhafte oder fremde Zwischenprüfung liefert keine Freigabe", () =>
        {
            var (session, visit, _) = Scenario();
            var scan = Rescan(visit, "2.1");
            scan.ScanInformation.IsResultTruncated = true;
            Require(ManualProgramUpdateVerificationService.GetCandidates(session, visit).Count == 0);
            scan.ScanInformation.IsResultTruncated = false;
            scan.CustomerCheckupVisitId = Guid.NewGuid();
            Require(ManualProgramUpdateVerificationService.GetCandidates(session, visit).Count == 0);
        });
        Run("Andere Paketquelle und fehlgeschlagene Bestätigung sperren keine Installation", () =>
        {
            var (session, visit, update) = Scenario();
            Confirm(session, visit, update);
            var scan = Rescan(visit, "2.0");
            var package = scan.ScanInformation.AvailableUpdates.Single();
            package.Source = "other";
            Require(ProgramUpdatePackageWorkStatusService.Evaluate(scan.ScanInformation, session.TaskList).Single().CanOfferInstallation);
            package.Source = update.Source;
            session.TaskList.Tasks.Single().ActionResults.Single().Status = CheckupTaskActionStatus.Failed;
            Require(ProgramUpdatePackageWorkStatusService.Evaluate(scan.ScanInformation, session.TaskList).Single().CanOfferInstallation);
        });
        Run("Windows-Terminal: registrierte neuere AppX-Version löst widersprüchliches Angebot auf", () =>
        {
            var (session, _, update) = Scenario("1.25.3521.0");
            update.PackageId = "Microsoft.WindowsTerminal";
            update.InstalledVersion = "1.25.3131.0";
            var info = session.ProgramUpdateInformation;
            ProgramUpdateInformationProvider.ReconcileTerminalVersion(info, "1.25.3521.0");
            Require(info.AvailableUpdates.Count == 0 && info.AvailableUpdateCount == 0
                && info.AnalysisDetails.Contains("1.25.3131.0") && info.AnalysisDetails.Contains("1.25.3521.0"));
        });
        Run("Terminal: unter Ziel, mehrdeutige oder fehlende Registrierung bleiben offen", () =>
        {
            var (session, _, update) = Scenario("1.25.3521.0");
            update.PackageId = "Microsoft.WindowsTerminal";
            foreach (var output in new[] { "1.25.3131.0", "1.25.3521.0\n1.25.3521.0", null })
                ProgramUpdateInformationProvider.ReconcileTerminalVersion(session.ProgramUpdateInformation, output);
            Require(session.ProgramUpdateInformation.AvailableUpdateCount == 1);
            update.PackageId = "Microsoft.WindowsTerminal.Preview";
            ProgramUpdateInformationProvider.ReconcileTerminalVersion(session.ProgramUpdateInformation, "1.26.0.0");
            Require(session.ProgramUpdateInformation.AvailableUpdateCount == 1);
        });
        Run("Zuverlässiger Nullbefund schließt Aufgabe; neue oder unklare Prüfung öffnet sie wieder", () =>
        {
            var (session, visit, _) = Scenario();
            var task = session.TaskList.Tasks.Single();
            var zero = Rescan(visit, null);
            ProgramUpdateIntermediateScanService.ReconcileTask(session.TaskList, zero);
            Require(task.Status == CheckupTaskStatus.Completed);
            Require(session.ProgramUpdateInformation.AvailableUpdateCount == 1);
            ProgramUpdateIntermediateScanService.ReconcileTask(session.TaskList, Rescan(visit, "2.3"));
            Require(task.Status == CheckupTaskStatus.Open);
            ProgramUpdateIntermediateScanService.ReconcileTask(session.TaskList, zero);
            zero.ScanInformation.IsAnalysisSuccessful = false;
            ProgramUpdateIntermediateScanService.ReconcileTask(session.TaskList, zero);
            Require(task.Status == CheckupTaskStatus.Open);
        });
        return $"Alle {results.Count} manuellen Versionspruefungs-Regressionstests erfolgreich."
            + Environment.NewLine + string.Join(Environment.NewLine, results);
    }

    private static void Confirm(CheckupSession session, CustomerCheckupVisit visit, AvailableProgramUpdate update)
    {
        var result = ManualProgramUpdateVerificationService.CreateResult(session, visit,
            update, "2.2", "Hersteller", DateTimeOffset.Now.AddMinutes(-2));
        session.TaskList.AddTaskActionResult(session.TaskList.Tasks.Single(), result);
    }

    private static ProgramUpdateIntermediateScan Rescan(CustomerCheckupVisit visit, string? target)
    {
        var scan = new ProgramUpdateIntermediateScan
        {
            CustomerCheckupVisitId = visit.Id,
            ScanInformation = new ProgramUpdateInformation
            {
                IsWingetAvailable = true, IsAnalysisPerformed = true, IsAnalysisSuccessful = true,
                AnalysisDate = DateTime.Now.AddMinutes(-1), AvailableUpdateCount = target is null ? 0 : 1,
                AvailableUpdates = target is null ? [] : [new AvailableProgramUpdate
                { PackageId = "Example.App", Source = "winget", InstalledVersion = "1.0", AvailableVersion = target }]
            }
        };
        visit.ProgramUpdateIntermediateScans.Add(scan);
        return scan;
    }

    private static (CheckupSession, CustomerCheckupVisit, AvailableProgramUpdate) Scenario(string target = "2.0")
    {
        var update = new AvailableProgramUpdate
        { PackageId = "Example.App", Source = "winget", Name = "Test", InstalledVersion = "1.0", AvailableVersion = target };
        var session = new CheckupSession
        {
            ScanDate = DateTime.Now.AddMinutes(-5),
            ProgramUpdateInformation = new ProgramUpdateInformation
            {
                IsWingetAvailable = true, IsAnalysisPerformed = true, IsAnalysisSuccessful = true,
                AnalysisDate = DateTime.Now.AddMinutes(-5), AvailableUpdateCount = 1,
                AvailableUpdates = new List<AvailableProgramUpdate> { update }
            },
            TaskList = new CheckupTaskList { Tasks = new List<CheckupTask>
            { new() { TaskCode = ManualProgramUpdateVerificationService.TaskCode } } }
        };
        var visit = CustomerCheckupVisit.Start(session);
        session.CustomerCheckupVisits.Add(visit);
        return (session, visit, update);
    }
    private static void Reject(Action action)
    {
        try { action(); } catch (InvalidOperationException) { return; }
        throw new InvalidOperationException("Unzulaessige Bestaetigung wurde angenommen.");
    }
    private static void Require(bool condition)
    {
        if (!condition) throw new InvalidOperationException("Erwartung nicht erfuellt.");
    }
}
#endif
