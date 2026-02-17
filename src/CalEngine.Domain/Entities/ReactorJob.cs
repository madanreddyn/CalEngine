using CalEngine.Domain.Enums;

namespace CalEngine.Domain.Entities;

public class ReactorJob
{
    public string JobId { get; set; } = Guid.NewGuid().ToString();
    public string ReferenceNumber { get; set; } = string.Empty;
    public string ModelId { get; set; } = string.Empty;
    public JobStatus Status { get; set; } = JobStatus.Pending;
    public double Progress { get; set; }
    public string StatusMessage { get; set; } = string.Empty;
    public List<JobInputData> InputData { get; set; } = new();
    public List<JobOutputData> OutputData { get; set; } = new();
    public int TotalInputRows { get; set; }
    public int TotalOutputRows { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public double? ProcessingTimeMs { get; set; }
    public List<string> Errors { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
    public Dictionary<string, object> Metadata { get; set; } = new();

    public List<Dictionary<string, object?>> GetInputRows(string sheetName) =>
        InputData.FirstOrDefault(d => d.SheetName == sheetName)?.Rows ?? new();

    public List<Dictionary<string, object?>> GetOutputRows(string sheetName) =>
        OutputData.FirstOrDefault(d => d.SheetName == sheetName)?.Rows ?? new();

    public void AddInputData(string sheetName, List<Dictionary<string, object?>> rows)
    {
        InputData.Add(new JobInputData { SheetName = sheetName, Rows = rows, RowCount = rows.Count });
        TotalInputRows += rows.Count;
    }

    public void AddOutputData(string sheetName, List<Dictionary<string, object?>> rows)
    {
        OutputData.Add(new JobOutputData { SheetName = sheetName, Rows = rows, RowCount = rows.Count });
        TotalOutputRows += rows.Count;
    }
}
