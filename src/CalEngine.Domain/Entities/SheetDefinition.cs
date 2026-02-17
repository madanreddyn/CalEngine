namespace CalEngine.Domain.Entities;

public class SheetDefinition
{
    public string Name { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public List<ColumnDefinition> Columns { get; set; } = new();
    public bool IsInput { get; set; } = true;
    public bool HasMultipleRows { get; set; } = true;
}
