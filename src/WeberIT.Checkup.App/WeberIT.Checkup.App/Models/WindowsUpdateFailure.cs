namespace WeberIT.Checkup.App.Models;

public class WindowsUpdateFailure
{
    public Guid? UpdateId { get; set; }
    public int? RevisionNumber { get; set; }
    public Guid? ResolvedByUpdateId { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public string? ResolutionEvidence { get; set; }

    public string Title { get; set; } =
        string.Empty;

    public DateTime? Date { get; set; }

    public int? ErrorCode { get; set; }

    public string ErrorCodeHex { get; set; } =
        string.Empty;
}