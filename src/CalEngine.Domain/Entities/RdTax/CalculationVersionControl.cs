using CalEngine.Domain.Enums;

namespace CalEngine.Domain.Entities.RdTax;

/// <summary>
/// Track calculation version changes and amendments for audit trail.
/// </summary>
public class CalculationVersionControl
{
    public string VersionId { get; set; } = Guid.NewGuid().ToString();
    public string TaxYearId { get; set; } = string.Empty;
    public int VersionNumber { get; set; } = 1;
    public DateTime CalculationDate { get; set; }
    public string CalculatedBy { get; set; } = string.Empty;
    public CalculationMethod CalculationMethod { get; set; }
    public decimal TotalCreditCalculated { get; set; }
    public string? ChangeDescription { get; set; }
    public bool FiledWithReturn { get; set; }
}
