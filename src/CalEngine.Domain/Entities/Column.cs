using CalEngine.Domain.Enums;

namespace CalEngine.Domain.Entities;

public class Column
{
    public string Name { get; set; } = string.Empty;
    public ColumnType Type { get; set; } = ColumnType.String;
    public bool Indexed { get; set; }
    public bool Nullable { get; set; } = true;
    public object? Default { get; set; }
    public string? Description { get; set; }
}
