#if DEBUG
using WeberIT.Checkup.App.Models;
using WeberIT.Checkup.App.Services.Assessment;

namespace WeberIT.Checkup.App.Services.Updates;

public static class WindowsUpdateHistoryRegressionTests
{
    public static string RunAll()
    {
        var results = new List<string>();
        var id = Guid.NewGuid();
        var other = Guid.NewGuid();
        var at = DateTime.Now.AddDays(-1);
        void Test(string title, Guid? failedId, InstalledRevision success, int minutes,
            bool replacement, bool resolved)
        {
            var failure = new WindowsUpdateFailure
            {
                Title = "Sicherheitsupdate", UpdateId = failedId, RevisionNumber = 2,
                Date = at, ErrorCodeHex = "0x80000001"
            };
            var info = new WindowsUpdateInformation
            {
                HistoryReadSuccessfully = true, IsUpdateSearchPerformed = true,
                IsUpdateSearchSuccessful = true, LastSuccessfulInstallationDate = at.AddMinutes(minutes)
            };
            WindowsUpdateHistory.Evaluate(info, [failure], new() { [success] = at.AddMinutes(minutes) },
                candidates => replacement && candidates.Contains(success) ? new() { [id] = success } : new());
            var session = new CheckupSession { WindowsUpdateInformation = info };
            var warning = new WindowsUpdateAssessmentRule().Evaluate(session)
                .Any(f => f.Code == "system.windows-update.recent-failures");
            if (warning == resolved || info.RecentFailures.Count != (resolved ? 0 : 1)
                || info.ResolvedHistoryFailures.Count != (resolved ? 1 : 0)
                || (resolved && (failure.ResolvedByUpdateId != success.Id || failure.ResolvedAt != at.AddMinutes(minutes)))
                || failure.ErrorCodeHex != "0x80000001")
                throw new InvalidOperationException(title);
            results.Add("OK: " + title);
        }

        Test("Späterer Erfolg mit identischer Revision", id, new(id, 2), 1, false, true);
        Test("Erfolg mit höherer Revision", id, new(id, 3), 1, false, true);
        Test("Niedrigere Revision genügt nicht", id, new(id, 1), 1, false, false);
        Test("Gleichzeitige Installation genügt nicht", id, new(id, 2), 0, false, false);
        Test("Erfolg vor dem Fehler genügt nicht", id, new(id, 2), -1, false, false);
        Test("Fremde ID trotz leerer Update-Suche", id, new(other, 2), 1, false, false);
        Test("Fehlende Identität bleibt ungeklärt", null, new(id, 2), 1, false, false);
        Test("Später installierter direkter Ersatz", id, new(other, 1), 1, true, true);
        Test("Früherer Ersatz entkräftet späteren Fehler nicht", id, new(other, 1), -1, true, false);

        var missing = new CheckupSession { WindowsUpdateInformation = new() { HistoryReadSuccessfully = false } };
        if (new WindowsUpdateAssessmentRule().Evaluate(missing)
            .Any(f => f.Code == "system.windows-update.no-recent-failures"))
            throw new InvalidOperationException("Fehlender Verlauf als fehlerfrei dargestellt.");
        results.Add("OK: Keine Entwarnung bei fehlendem Verlauf");
        void BuildTest(string description, int build, int revision, bool resolved,
            bool pending = false, bool online = true, string kind = "Sicherheitsupdate")
        {
            var failure = new WindowsUpdateFailure
            {
                Date = at, UpdateId = id, Title = $"2026-12 {kind} (KB5135566) (26300.10248)"
            };
            var info = new WindowsUpdateInformation
            {
                HistoryReadSuccessfully = true, IsUpdateSearchPerformed = true, IsUpdateSearchSuccessful = online,
                UpdateSearchDate = at.AddHours(1), RecentFailures = [failure],
                PendingUpdates = pending ? [new() { KbArticleIds = ["5135566"] }] : []
            };
            WindowsUpdateHistory.ApplyInstalledBuild(info, build, revision);
            if (info.RecentFailures.Contains(failure) == resolved || info.ResolvedHistoryFailures.Contains(failure) != resolved
                || (failure.ResolutionEvidence != null) != resolved || failure.ResolvedAt.HasValue)
                throw new InvalidOperationException(description);
            results.Add("OK: " + description);
        }
        BuildTest("Zielrevision erreicht", 26300, 10248, true);
        BuildTest("Neuere Revision", 26300, 10300, true, kind: "Security Update");
        BuildTest("Revision zu alt", 26300, 10247, false);
        BuildTest("Anderer Build", 26400, 10300, false);
        BuildTest("KB noch offen", 26300, 10248, false, pending: true);
        BuildTest("Onlineprüfung fehlt", 26300, 10248, false, online: false);
        BuildTest("Andere Komponente", 26300, 10248, false, kind: ".NET Sicherheitsupdate");
        return $"Alle {results.Count} Windows-Verlaufstests erfolgreich.\n" + string.Join("\n", results);
    }
}
#endif
