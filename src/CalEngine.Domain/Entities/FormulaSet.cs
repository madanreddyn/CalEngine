namespace CalEngine.Domain.Entities;

public class FormulaSet
{
    public string TableId { get; set; } = string.Empty;
    public List<Formula> RowFormulas { get; set; } = new();
    public List<Formula> GroupFormulas { get; set; } = new();
    public List<Formula> TableFormulas { get; set; } = new();
    public int Version { get; set; } = 1;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public List<Formula> GetAllFormulas() =>
        RowFormulas.Concat(GroupFormulas).Concat(TableFormulas).ToList();

    public Formula? GetFormulaByName(string name) =>
        GetAllFormulas().FirstOrDefault(f => f.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    public List<Formula> GetEnabledFormulas() =>
        GetAllFormulas().Where(f => f.Enabled).ToList();
}
