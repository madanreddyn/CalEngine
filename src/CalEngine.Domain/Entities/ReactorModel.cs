namespace CalEngine.Domain.Entities;

public class ReactorModel
{
    public string ModelId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Version { get; set; } = "1.0.0";
    public string Description { get; set; } = string.Empty;
    public List<SheetDefinition> InputSheets { get; set; } = new();
    public List<FormulaDefinition> Formulas { get; set; } = new();
    public List<SheetDefinition> OutputSheets { get; set; } = new();
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public string CreatedBy { get; set; } = "system";
    public List<string> Tags { get; set; } = new();
    public Dictionary<string, object> Metadata { get; set; } = new();
    public string ProcessorType { get; set; } = "generic";
    public int? MaxRows { get; set; }
}
