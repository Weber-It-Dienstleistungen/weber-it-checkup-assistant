using WeberIT.Checkup.App.Models;
using WeberIT.Checkup.App.Services.Updates;

namespace WeberIT.Checkup.App.Services.Tasks;

/// <summary>Lesende Zuordnung einer Kontrolle zu genau der geprüften Aktion.</summary>
internal static class TaskVerificationEvidence
{
    internal static bool Covers(CustomerCheckupVisit? visit, CheckupTask task,
        CheckupTaskActionResult action)
    {
        if (visit is null || visit.Id == Guid.Empty || visit.BeforeCheckup?.ScanDate is not DateTime entrance
            || action.FinishedAt is not DateTimeOffset finished || finished < new DateTimeOffset(entrance)
            || action.StartedAt > finished)
            return false;

        var programTask = task.TaskCode == ManualProgramUpdateVerificationService.TaskCode;
        if (programTask && action.ManualProgramUpdateVerification is { } proof && proof.VisitId != visit.Id)
            return false;

        // Eine Zwischenprüfung gilt nur für den WinGet-Bestand. Ein weiterhin
        // angebotenes Paket bleibt als Befund in der Arbeitsliste sichtbar.
        if (programTask && action.ActionCode is ManualProgramUpdateVerificationService.ActionCode
                or "action.program-updates.selected-upgrades")
        {
            var latest = visit.ProgramUpdateIntermediateScans
                .Where(scan => scan.CustomerCheckupVisitId == visit.Id)
                .OrderByDescending(scan => scan.RecordedAt).FirstOrDefault();
            if (latest is { IsReliable: true } && latest.ScanInformation.AnalysisDate is DateTime measured
                && new DateTimeOffset(measured) > finished && new DateTimeOffset(measured) <= latest.RecordedAt)
                return true;
        }

        if (!visit.IsCompletionPrepared || visit.Comparison is not { } comparison
            || comparison.CustomerCheckupVisitId != visit.Id || comparison.BeforeScanDate != entrance
            || visit.AfterCheckup?.ScanDate is not DateTime after || comparison.AfterScanDate != after
            || comparison.VerificationStartedAt > new DateTimeOffset(after)
            || finished >= (comparison.VerificationStartedAt ?? new DateTimeOffset(after))
            || !comparison.Actions.Any(a => a.TaskId == task.Id && a.ActionResultId == action.Id
                && a.ActionCode == action.ActionCode && a.Status == action.Status && a.FinishedAt == finished))
            return false;

        var matches = comparison.Tasks.Where(t => t.TaskCode == task.TaskCode).Take(2).ToList();
        if (matches.Count != 1 || matches[0].Status == CustomerCheckupTaskComparisonStatus.NotReevaluatable
            || !comparison.Areas.Any(a => a.AreaCode == matches[0].AreaCode && a.IsAfterEvaluable))
            return false;

        if (!programTask) return true;
        var info = visit.AfterCheckup.ProgramUpdateInformation;
        return ProgramUpdateIntermediateScan.IsReliableAnalysis(info)
            && new DateTimeOffset(info.AnalysisDate!.Value) > finished;
    }
}
