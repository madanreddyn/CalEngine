namespace CalEngine.Domain.ValueObjects;

public record ProcessorResult
{
    public bool Success { get; init; }
    public Dictionary<string, List<Dictionary<string, object?>>> OutputData { get; init; } = new();
    public List<string> Errors { get; init; } = new();
    public List<string> Warnings { get; init; } = new();
    public double ProcessingTimeMs { get; init; }
    public int RowCount { get; init; }

    public static ProcessorResult Ok(Dictionary<string, List<Dictionary<string, object?>>>? data = null, List<string>? warnings = null) =>
        new() { Success = true, OutputData = data ?? new(), Warnings = warnings ?? new() };

    public static ProcessorResult Fail(List<string> errors) =>
        new() { Success = false, Errors = errors };

    public static ProcessorResult Fail(string error) =>
        new() { Success = false, Errors = new List<string> { error } };
}
