using CalEngine.Domain.Enums;

namespace CalEngine.Domain.Entities.RdTax;

/// <summary>
/// Document sample selection methodology and parameters.
/// </summary>
public class SampleSelection
{
    public string SampleId { get; set; } = Guid.NewGuid().ToString();
    public string PopulationId { get; set; } = string.Empty;
    public int SampleSize { get; set; }
    public SamplingMethod SampleSelectionMethod { get; set; } = SamplingMethod.Srs;
    public decimal ConfidenceLevel { get; set; } = 0.95m;
    public decimal MarginOfError { get; set; } = 0.05m;
    public int? RandomSeed { get; set; }
    public DateTime SelectionDate { get; set; }
}
