namespace CalEngine.Domain.Entities;

public class ColumnDefinition
{
    public string Name { get; set; } = string.Empty;
    public string DataType { get; set; } = "string";
    public bool Required { get; set; }
    public string Description { get; set; } = string.Empty;
    public List<string> EnumValues { get; set; } = new();
    public object? Default { get; set; }
}
