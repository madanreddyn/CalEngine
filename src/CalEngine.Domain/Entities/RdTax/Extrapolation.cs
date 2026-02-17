using CalEngine.Domain.Enums;

namespace CalEngine.Domain.Entities.RdTax;

/// <summary>
/// Project sample results to the full population using statistical extrapolation.
/// </summary>
public class Extrapolation
{
    public string ExtrapolationId { get; set; } = Guid.NewGuid().ToString();
    public string SampleId { get; set; } = string.Empty;
    public decimal SampleQualifiedAmount { get; set; }
    public decimal SampleMeanQualificationRate { get; set; }
    public decimal PopulationTotalValue { get; set; }
    public decimal ExtrapolatedQre { get; set; }
    public decimal StandardError { get; set; }
    public decimal ConfidenceIntervalLower { get; set; }
    public decimal ConfidenceIntervalUpper { get; set; }
    public ExtrapolationMethod ExtrapolationMethod { get; set; } = ExtrapolationMethod.Ratio;
}
