namespace CalEngine.Domain.Entities.RdTax;

/// <summary>
/// Convert calendar year W-2 wages to fiscal year QRE amounts
/// for taxpayers whose fiscal year crosses calendar year boundaries.
/// </summary>
public class W2Fiscalization
{
    public string FiscalizationId { get; set; } = Guid.NewGuid().ToString();
    public string TaxYearId { get; set; } = string.Empty;
    public string EmployeeId { get; set; } = string.Empty;
    public DateTime FiscalYearEnd { get; set; }
    public decimal Cy1W2Wages { get; set; }
    public decimal Cy2W2Wages { get; set; }
    public decimal Cy1QualifiedPercentage { get; set; }
    public decimal Cy2QualifiedPercentage { get; set; }
    public int Cy1MonthsInFiscal { get; set; }
    public int Cy2MonthsInFiscal { get; set; }
    public decimal FiscalizedWageQre { get; set; }
}
