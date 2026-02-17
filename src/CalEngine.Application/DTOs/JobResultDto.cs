using CalEngine.Domain.Entities;

namespace CalEngine.Application.DTOs;

public record JobResultDto
{
    public string JobId { get; init; } = string.Empty;
    public string ReferenceNumber { get; init; } = string.Empty;
    public string ModelId { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public double Progress { get; init; }
    public string StatusMessage { get; init; } = string.Empty;
    public int TotalInputRows { get; init; }
    public int TotalOutputRows { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? CompletedAt { get; init; }
    public double? ProcessingTimeMs { get; init; }
    public List<string> Errors { get; init; } = new();
    public List<string> Warnings { get; init; } = new();

    public static JobResultDto FromJob(ReactorJob job) => new()
    {
        JobId = job.JobId,
        ReferenceNumber = job.ReferenceNumber,
        ModelId = job.ModelId,
        Status = job.Status.ToString().ToLower(),
        Progress = job.Progress,
        StatusMessage = job.StatusMessage,
        TotalInputRows = job.TotalInputRows,
        TotalOutputRows = job.TotalOutputRows,
        CreatedAt = job.CreatedAt,
        CompletedAt = job.CompletedAt,
        ProcessingTimeMs = job.ProcessingTimeMs,
        Errors = job.Errors,
        Warnings = job.Warnings
    };
}
