#if DEBUG
using System.Text.Json;
using WeberIT.Checkup.App.Models;
using WeberIT.Checkup.App.Services.Updates;

namespace WeberIT.Checkup.App.Services.Tasks;

public static class VerificationRegressionTests
{
    private static readonly DateTimeOffset Start = DateTimeOffset.Now.AddHours(-1);
    public static string RunAll()
    {
        var results = new List<string>();
        void Test(string title, Action<CheckupSession, CustomerCheckupVisit, CheckupTask> scenario)
        {
            var task = new CheckupTask { TaskCode = ManualProgramUpdateVerificationService.TaskCode };
            var session = new CheckupSession { ScanDate = Start.LocalDateTime, TaskList = new() { Tasks = [task] } };
            var visit = CustomerCheckupVisit.Start(session);
            session.CustomerCheckupVisits = [visit];
            task.ActionResults.Add(new()
            {
                ActionCode = ManualProgramUpdateVerificationService.ActionCode,
                Status = CheckupTaskActionStatus.Successful, FinishedAt = Start.AddMinutes(2),
                ManualProgramUpdateVerification = new() { VisitId = visit.Id }
            });
            try { scenario(session, visit, task); }
            catch (Exception ex) { throw new InvalidOperationException(title, ex); }
            results.Add("OK: " + title);
        }

        Test("Manueller Nachweis wartet bis zur WinGet-Prüfung", (s,v,t) =>
        {
            Count(s, 1);
            v.RecordProgramUpdateIntermediateScan(Scan());
            Count(s, 0);
            Require(t.Status == CheckupTaskStatus.Open && s.TaskList.ActiveTasks.Contains(t));
        });
        Test("Zwischenprüfung gilt nur für Programmupdates", (s,v,t) =>
        {
            var other = new CheckupTask { TaskCode = "task.windows-update", ActionResults = [Success()] };
            s.TaskList.Tasks.Add(other);
            v.RecordProgramUpdateIntermediateScan(Scan());
            Count(s, 1);
            Require(s.TaskList.TasksAwaitingVerification.Single() == other);
        });
        Test("Unvollständige Prüfung entlastet keine Aktion", (s,v,t) =>
        {
            var info = Scan();
            info.IsResultTruncated = true;
            v.RecordProgramUpdateIntermediateScan(info);
            Count(s, 1);
        });
        Test("Ältere und fremde Prüfungen gelten nicht", (s,v,t) =>
        {
            v.RecordProgramUpdateIntermediateScan(Scan(1));
            v.ProgramUpdateIntermediateScans.Add(ProgramUpdateIntermediateScan.Capture(Guid.NewGuid(), Scan()));
            Count(s, 1);
        });
        Test("Weitere Installation nach Prüfung zählt wieder", (s,v,t) =>
        {
            v.RecordProgramUpdateIntermediateScan(Scan());
            t.ActionResults.Add(Success(6));
            Count(s, 1);
        });
        Test("Kontrollstand übersteht JSON-Wiederherstellung", (s,v,t) =>
        {
            v.RecordProgramUpdateIntermediateScan(Scan());
            Count(JsonSerializer.Deserialize<CheckupSession>(JsonSerializer.Serialize(s))!, 0);
        });
        Test("Gespeicherter Vergleich entlastet kontrollierte offene Aufgaben", (s,v,t) =>
        {
            Prepare(v,t);
            Count(s, 0);
            Require(t.Status == CheckupTaskStatus.Open && t.ActionResults.Count == 1
                && s.TaskList.LastCompletionCheckAt is null);
            Count(JsonSerializer.Deserialize<CheckupSession>(JsonSerializer.Serialize(s))!, 0);
        });
        Test("Verworfener Entwurf entfernt Kontrollnachweis", (s,v,t) =>
        {
            Prepare(v,t);
            v.AfterCheckup = null;
            Count(s, 1);
        });
        Test("Nicht auswertbarer Bereich bleibt kontrollbedürftig", (s,v,t) =>
        {
            Prepare(v,t);
            v.Comparison!.Areas.Single().IsAfterEvaluable = false;
            Count(s, 1);
        });
        Test("Fremde Aktions-ID im Vergleich wird abgewiesen", (s,v,t) =>
        {
            Prepare(v,t);
            v.Comparison!.Actions.Single().ActionResultId = Guid.NewGuid();
            Count(s, 1);
        });
        Test("Aktion während der Abschlusskontrolle bleibt unbestätigt", (s,v,t) =>
        {
            Prepare(v,t);
            v.Comparison!.VerificationStartedAt = Start.AddMinutes(1);
            Count(s, 1);
        });
        Test("Zwei Aufgaben im Abschlussentwurf ohne doppelte Kontrolle", (s,v,t) =>
        {
            var other = new CheckupTask { TaskCode = "task.windows-update", ActionResults = [Success()] };
            s.TaskList.Tasks.Add(other);
            Count(s, 2);
            Prepare(v,t,other);
            Count(s, 0);
            other.ActionResults.Add(Success(9));
            Count(s, 1);
        });
        return $"Alle {results.Count} Kontrollzählertests erfolgreich.\n" + string.Join("\n", results);
    }

    private static CheckupTaskActionResult Success(int minutes = 2) => new()
    {
        Status = CheckupTaskActionStatus.Successful, FinishedAt = Start.AddMinutes(minutes),
        ActionCode = "action.program-updates.selected-upgrades"
    };

    private static ProgramUpdateInformation Scan(int minutes = 5) => new()
    {
        AnalysisDate = Start.AddMinutes(minutes).LocalDateTime, IsWingetAvailable = true,
        IsAnalysisPerformed = true, IsAnalysisSuccessful = true, AvailableUpdates = [], AvailableUpdateCount = 0
    };

    private static void Prepare(CustomerCheckupVisit visit, params CheckupTask[] tasks)
    {
        visit.AfterCheckup = new() { ScanDate = Start.AddMinutes(7).LocalDateTime, ProgramUpdateInformation = Scan() };
        visit.Comparison = new()
        {
            CustomerCheckupVisitId = visit.Id, BeforeScanDate = visit.BeforeCheckup.ScanDate,
            AfterScanDate = visit.AfterCheckup.ScanDate, VerificationStartedAt = Start.AddMinutes(4),
            Areas = [new() { AreaCode = "area", IsAfterEvaluable = true }]
        };
        foreach (var task in tasks)
        {
            var action = task.ActionResults.Single();
            visit.Comparison.Tasks.Add(new() { TaskCode = task.TaskCode, AreaCode = "area",
                Status = CustomerCheckupTaskComparisonStatus.StillOpen });
            visit.Comparison.Actions.Add(new() { TaskId = task.Id, ActionResultId = action.Id,
                ActionCode = action.ActionCode, Status = action.Status, FinishedAt = action.FinishedAt });
        }
    }

    private static void Count(CheckupSession s, int count) =>
        Require(s.TaskList.AwaitingVerificationTaskCount == count
            && s.TaskList.TasksAwaitingVerification.Count == count
            && s.TaskList.HasTasksAwaitingVerification == (count > 0));

    private static void Require(bool ok)
    {
        if (!ok) throw new InvalidOperationException("Kontrollstatus unerwartet.");
    }
}
#endif
