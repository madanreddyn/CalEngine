namespace CalEngine.Domain.Enums;

/// <summary>
/// Status of a reactor job through its lifecycle.
/// </summary>
public enum JobStatus
{
    Pending,
    Processing,
    Completed,
    Failed,
    Cancelled
}
