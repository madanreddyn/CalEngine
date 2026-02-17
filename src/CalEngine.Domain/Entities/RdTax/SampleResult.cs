namespace CalEngine.Domain.Entities.RdTax;

/// <summary>
/// Store sample outcomes for extrapolation to the population.
/// </summary>
public class SampleResult
{
    public string SampleResultId { get; set; } = Guid.NewGuid().ToString();
    public string SampleId { get; set; } = string.Empty;
    public string SampleItemId { get; set; } = string.Empty;
    public decimal SampleItemValue { get; set; }
    public bool QualifiedFlag { get; set; }
    public decimal QualifiedPercentage { get; set; }
    public decimal QualifiedAmount { get; set; }
}
