namespace CalEngine.Domain.Entities;

public class TableSchema
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = string.Empty;
    public List<Column> Columns { get; set; } = new();
    public string? Description { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Dictionary<string, object> Metadata { get; set; } = new();

    public Column? GetColumn(string name) =>
        Columns.FirstOrDefault(c => c.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    public List<Column> GetIndexedColumns() =>
        Columns.Where(c => c.Indexed).ToList();

    public List<string> GetColumnNames() =>
        Columns.Select(c => c.Name).ToList();
}
