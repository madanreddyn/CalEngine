namespace CalEngine.Domain.Entities.Form6765;

public class MappingTestResult
{
    public bool Success { get; set; }
    public int MappedFields { get; set; }
    public int FailedFields { get; set; }
    public Dictionary<string, object?> Results { get; set; } = new();
    public List<string> Errors { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
}
