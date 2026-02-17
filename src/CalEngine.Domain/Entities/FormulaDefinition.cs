namespace CalEngine.Domain.Entities;

public class FormulaDefinition
{
    public string Name { get; set; } = string.Empty;
    public string Expression { get; set; } = string.Empty;
    public string Level { get; set; } = "row";
    public List<string>? GroupBy { get; set; }
    public string Description { get; set; } = string.Empty;
    public string OutputColumn { get; set; } = string.Empty;
}
