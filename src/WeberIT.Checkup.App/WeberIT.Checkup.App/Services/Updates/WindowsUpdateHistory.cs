using WeberIT.Checkup.App.Models;

namespace WeberIT.Checkup.App.Services.Updates;

internal readonly record struct InstalledRevision(Guid Id, int Revision);

internal static class WindowsUpdateHistory
{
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
            .OrderByDescending(f => f.Date).Take(5).ToList();
    }
}
