using WeberIT.Checkup.App.Models;

namespace WeberIT.Checkup.App.Services.Updates;

/// <summary>
/// Dokumentiert einen manuell überprüften Versionsstand. Verändert weder
/// WinGet-Messung, Ausnahmen, Aufgabenstatus noch den technischen Score.
/// </summary>
public static class ManualProgramUpdateVerificationService
{
    public const string TaskCode = "task.program-updates.available";
    public const string ActionCode = "action.program-updates.manual-verification";

    public static IReadOnlyList<AvailableProgramUpdate> GetCandidates(
        CheckupSession session, CustomerCheckupVisit visit)
    {
        if (!ReferenceEquals(session.CurrentCustomerCheckupVisit, visit)
            || !visit.IsInProgress || visit.IsCompletionPrepared || visit.Id == Guid.Empty
            || visit.BeforeCheckup?.ProgramUpdateInformation is not { } info
            || info.IsWingetAvailable != true || !info.IsAnalysisPerformed
            || !info.IsAnalysisSuccessful || info.IsResultTruncated
            || !info.AnalysisDate.HasValue || info.AvailableUpdates is null
            || info.AvailableUpdateCount != info.AvailableUpdates.Count
            || session.TaskList.Tasks.Count(t => t.TaskCode == TaskCode) != 1)
            return Array.Empty<AvailableProgramUpdate>();

        var task = session.TaskList.Tasks.Single(t => t.TaskCode == TaskCode);
        if (!visit.BeforeCheckup.TaskList.Tasks.Any(t => t.Id == task.Id && t.TaskCode == TaskCode))
            return Array.Empty<AvailableProgramUpdate>();

        var latest = visit.ProgramUpdateIntermediateScans
            .OrderByDescending(scan => scan.RecordedAt).FirstOrDefault();
        if (latest is not null)
        {
            if (latest.CustomerCheckupVisitId != visit.Id || !latest.IsReliable
                || latest.ScanInformation.AnalysisDate < info.AnalysisDate)
                return Array.Empty<AvailableProgramUpdate>();
            info = latest.ScanInformation;
        }

        return info.AvailableUpdates.Where(update => update is not null
                && !string.IsNullOrWhiteSpace(update.PackageId)
                && !string.IsNullOrWhiteSpace(update.Source))
            .GroupBy(update => (update.PackageId.Trim().ToUpperInvariant(),
                update.Source.Trim().ToUpperInvariant()))
            .Where(group => group.Count() == 1)
            .Select(group => group.Single())
            .Where(update => !string.IsNullOrWhiteSpace(update.InstalledVersion)
                && ProgramVersionComparison.IsVersion(update.AvailableVersion)
                && !ProgramVersionComparison.MeetsTarget(update.InstalledVersion, update.AvailableVersion)
                && !FindProofs(task, update, visit.Id).Any(action =>
                    ProgramVersionComparison.MeetsTarget(
                        action.ManualProgramUpdateVerification!.ObservedVersion, update.AvailableVersion)))
            .ToList();
    }

    internal static IEnumerable<CheckupTaskActionResult> FindProofs(CheckupTask task,
        AvailableProgramUpdate update, Guid? visitId = null) =>
        task.ActionResults.Where(action => task.TaskCode == TaskCode
            && action.ActionCode == ActionCode && action.Status == CheckupTaskActionStatus.Successful
            && action.FinishedAt.HasValue && action.ManualProgramUpdateVerification is { } proof
            && proof.VisitId != Guid.Empty && (!visitId.HasValue || proof.VisitId == visitId)
            && Same(proof.PackageId, update.PackageId) && Same(proof.Source, update.Source)
            && !string.IsNullOrWhiteSpace(proof.Evidence)
            && ProgramVersionComparison.MeetsTarget(proof.ObservedVersion, proof.TargetVersion));

    public static CheckupTaskActionResult CreateResult(CheckupSession session,
        CustomerCheckupVisit visit, AvailableProgramUpdate update,
        string observedVersion, string evidence, DateTimeOffset observedAt)
    {
        ArgumentNullException.ThrowIfNull(update);
        var matches = GetCandidates(session, visit).Where(candidate =>
            Same(candidate.PackageId, update.PackageId)
            && Same(candidate.Source, update.Source)
            && Same(candidate.InstalledVersion, update.InstalledVersion)
            && Same(candidate.AvailableVersion, update.AvailableVersion)).Take(2).ToList();

        if (matches.Count != 1 || !ProgramVersionComparison.MeetsTarget(observedVersion, matches[0].AvailableVersion)
            || string.IsNullOrWhiteSpace(evidence) || evidence.Trim().Length > 1000
            || visit.BeforeCheckup.ScanDate is not DateTime entrance
            || observedAt <= new DateTimeOffset(entrance))
            throw new InvalidOperationException(
                "Die manuelle Bestätigung benötigt eine eindeutige Paketidentität, die Zielversion oder eine nachweislich neuere Version und eine nachvollziehbare Prüfquelle im laufenden Checkup.");

        var package = matches[0];
        var proof = new ManualProgramUpdateVerification
        {
            VisitId = visit.Id, PackageId = package.PackageId, Source = package.Source,
            PreviousVersion = package.InstalledVersion, TargetVersion = package.AvailableVersion,
            ObservedVersion = observedVersion.Trim(), Evidence = evidence.Trim()
        };

        return new CheckupTaskActionResult
        {
            ActionCode = ActionCode,
            ActionTitle = "Programmversion manuell bestätigt",
            TargetDescription = $"{package.Name} ({proof.PackageId}, {proof.Source}): {proof.PreviousVersion} → {proof.TargetVersion}",
            Status = CheckupTaskActionStatus.Successful,
            Summary = $"Techniker bestätigt die installierte Version {proof.ObservedVersion}. Prüfquelle: {proof.Evidence}. Der WinGet-Befund wird erst durch eine erneute zuverlässige Prüfung technisch bewertet.",
            Details = "Manuelle Versionskontrolle; keine WinGet-Installation ausgeführt.",
            ManualProgramUpdateVerification = proof,
            RestartStatusWasConclusive = false,
            StartedAt = observedAt, FinishedAt = observedAt
        };
    }

    private static bool Same(string? left, string? right) =>
        !string.IsNullOrWhiteSpace(left) && !string.IsNullOrWhiteSpace(right)
        && string.Equals(left.Trim(), right.Trim(), StringComparison.OrdinalIgnoreCase);
}
