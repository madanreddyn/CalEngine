namespace CalEngine.Domain.Entities;

public class JobInputData
{
    public string SheetName { get; set; } = string.Empty;
    public List<Dictionary<string, object?>> Rows { get; set; } = new();
    public int RowCount { get; set; }
}
