using CalEngine.Domain.Enums;

namespace CalEngine.Domain.Entities;

public class Formula
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = string.Empty;
    public string Expression { get; set; } = string.Empty;
    public FormulaLevel Level { get; set; } = FormulaLevel.Row;
    public List<string>? GroupBy { get; set; }
    public string? Description { get; set; }
    public bool Enabled { get; set; } = true;
    public int Priority { get; set; }
    public HashSet<string> Dependencies { get; set; } = new();
}
