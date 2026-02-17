namespace CalEngine.Domain.Entities.RdTax;

/// <summary>
/// Adjust QREs and gross receipts for short tax years to annualized equivalents.
/// </summary>
public class AnnualizationCalculation
{
    public string AnnualizationId { get; set; } = Guid.NewGuid().ToString();
    public string TaxYearId { get; set; } = string.Empty;
    public decimal ActualMonths { get; set; }
    public decimal ActualQre { get; set; }
    public decimal ActualGr { get; set; }
    public decimal AnnualizationFactor { get; set; } = 1m;
    public decimal AnnualizedQre { get; set; }
    public decimal AnnualizedGr { get; set; }
}
