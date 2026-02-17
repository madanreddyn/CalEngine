namespace CalEngine.Domain.Entities;

public class JobOutputData
{
    public string SheetName { get; set; } = string.Empty;
    public List<Dictionary<string, object?>> Rows { get; set; } = new();
    public int RowCount { get; set; }
    public DateTime CalculatedAt { get; set; } = DateTime.UtcNow;
}
