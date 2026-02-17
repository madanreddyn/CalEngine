using CalEngine.Domain.Enums;

namespace CalEngine.Domain.Entities.RdTax;

/// <summary>
/// Define universe for statistical sampling of QREs.
/// </summary>
public class SamplePopulation
{
    public string PopulationId { get; set; } = Guid.NewGuid().ToString();
    public string TaxYearId { get; set; } = string.Empty;
    public string PopulationDescription { get; set; } = string.Empty;
    public PopulationType PopulationType { get; set; }
    public int TotalPopulationCount { get; set; }
    public decimal TotalPopulationValue { get; set; }
    public SamplingMethod StratificationMethod { get; set; } = SamplingMethod.Srs;
    public int StrataCount { get; set; } = 1;
}
