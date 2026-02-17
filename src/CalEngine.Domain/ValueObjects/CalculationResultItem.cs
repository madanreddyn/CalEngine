namespace CalEngine.Domain.ValueObjects;

public record CalculationResultItem
{
    public string Name { get; init; } = string.Empty;
    public decimal Value { get; init; }
    public string Formula { get; init; } = string.Empty;
    public Dictionary<string, object> Inputs { get; init; } = new();
    public List<string> Notes { get; init; } = new();
    public List<string> WarningMessages { get; init; } = new();
}
