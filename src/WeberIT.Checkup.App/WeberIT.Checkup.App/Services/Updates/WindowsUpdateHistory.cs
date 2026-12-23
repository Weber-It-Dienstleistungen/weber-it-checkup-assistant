using WeberIT.Checkup.App.Models;

namespace WeberIT.Checkup.App.Services.Updates;

internal readonly record struct InstalledRevision(Guid Id, int Revision);

internal static class WindowsUpdateHistory
{
    // Nur bekannte monatliche Windows-Titel mit expliziter Zielrevision zulassen.
    private static readonly System.Text.RegularExpressions.Regex MonthlyUpdate = new(
        @"^[0-9]{4}-(?:0[1-9]|1[0-2]) (?:Sicherheitsupdate|Security Update|Kumulatives Update|Cumulative Update) "
        + @"\(KB(?<kb>[0-9]{6,8})\) \((?<build>[0-9]{5})\.(?<revision>[0-9]{1,6})\)$",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    internal static void ApplyInstalledBuild(WindowsUpdateInformation info, int build, int revision)
    {
        if (info.HistoryReadSuccessfully != true || !info.IsUpdateSearchPerformed || !info.IsUpdateSearchSuccessful
            || info.UpdateSearchDate is not DateTime searched || info.IsRestartRequired == true
            || build <= 0 || revision <= 0) return;

        foreach (var failure in info.RecentFailures.ToArray())
        {
            if (failure.Date is not DateTime failed || failed >= searched) continue;
            var target = MonthlyUpdate.Match(failure.Title.Trim());
            if (!target.Success || int.Parse(target.Groups["build"].Value) != build
                || !int.TryParse(target.Groups["revision"].Value, out var required)
                || required <= 0 || required > revision) continue;
            var kb = target.Groups["kb"].Value;
            if (info.PendingUpdates.Any(p =>
                (failure.UpdateId.HasValue && Guid.TryParse(p.UpdateId, out var id) && id == failure.UpdateId)
                || p.Title.Contains("KB" + kb, StringComparison.OrdinalIgnoreCase)
                || p.KbArticleIds.Any(k => k == kb || k.Equals("KB" + kb, StringComparison.OrdinalIgnoreCase))))
                continue;
            failure.ResolutionEvidence = $"KB{kb} · Zielbuild {build}.{required} erreicht"
                + $" (installiert {build}.{revision}, Onlineprüfung {searched:dd.MM.yyyy HH:mm}).";
            info.ResolvedHistoryFailures.Add(failure);
            info.RecentFailures.Remove(failure);
        }
    }

    internal static void Evaluate(WindowsUpdateInformation information,
        List<WindowsUpdateFailure> failures, Dictionary<InstalledRevision, DateTime> successes,
        Func<InstalledRevision[], Dictionary<Guid, InstalledRevision>> findReplacements)
    {
        // Gleiche Titel oder ein leerer Onlinebefund belegen keine erfolgreiche Installation.
        foreach (var failure in failures)
        {
            if (failure.UpdateId is not Guid id || failure.RevisionNumber is not int revision
                || failure.Date is not DateTime failedAt) continue;

            foreach (var (installed, date) in successes)
            {
                if (installed.Id != id || installed.Revision < revision || date <= failedAt) continue;
                failure.ResolvedByUpdateId = id;
                failure.ResolvedAt = date;
                break;
            }
        }

        var unresolved = failures.Where(f => f.UpdateId.HasValue && !f.ResolvedAt.HasValue).ToList();
        var candidates = successes.Where(s => unresolved.Any(f =>
            f.UpdateId != s.Key.Id && s.Value > f.Date)).Select(s => s.Key).ToArray();
        if (candidates.Length > 0)
        {
            var replacements = findReplacements(candidates);
            foreach (var failure in unresolved)
            {
                if (failure.UpdateId is Guid id && replacements.TryGetValue(id, out var replacement)
                    && replacement.Id != id && successes.TryGetValue(replacement, out var date)
                    && date > failure.Date)
                {
                    failure.ResolvedByUpdateId = replacement.Id;
                    failure.ResolvedAt = date;
                }
            }
        }

        information.ResolvedHistoryFailures = failures.Where(f => f.ResolvedAt.HasValue).ToList();
        information.RecentFailures = failures.Where(f => !f.ResolvedAt.HasValue)
            .OrderByDescending(f => f.Date).ToList();
    }
}
