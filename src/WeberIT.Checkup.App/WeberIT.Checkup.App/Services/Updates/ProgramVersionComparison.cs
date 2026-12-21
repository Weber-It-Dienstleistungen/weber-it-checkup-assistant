using System.Globalization;

namespace WeberIT.Checkup.App.Services.Updates;

/// <summary>Vergleicht nur identische Angaben oder gleich aufgebaute numerische Versionen.</summary>
internal static class ProgramVersionComparison
{
    internal static bool IsVersion(string? value) =>
        value is { Length: > 0 and <= 200 } && value.Any(char.IsAsciiDigit);

    internal static bool MeetsTarget(string? observed, string? target) =>
        Compare(observed, target) is >= 0;

    // null bedeutet, dass die Reihenfolge vom Hersteller abhängt.
    internal static int? Compare(string? left, string? right)
    {
        left = left?.Trim();
        right = right?.Trim();
        if (left is null || right is null || !IsVersion(left) || !IsVersion(right))
            return null;

        if (left == right) return 0;

        var a = left.Split('.');
        var b = right.Split('.');
        if (a.Length != b.Length) return null;

        var order = 0;
        for (var i = 0; i < a.Length; i++)
        {
            if (!ulong.TryParse(a[i], NumberStyles.None, CultureInfo.InvariantCulture, out var x)
                || !ulong.TryParse(b[i], NumberStyles.None, CultureInfo.InvariantCulture, out var y))
                return null;
            // Auch nach der ersten Abweichung alle weiteren Segmente validieren.
            if (order == 0) order = x.CompareTo(y);
        }
        return order;
    }
}
