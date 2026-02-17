namespace CalEngine.Domain.Entities.RdTax;

/// <summary>
/// Tax Cuts and Jobs Act blended rate calculation for fiscal year filers
/// whose tax year straddles the 12/31/2017 effective date.
/// </summary>
public class TCJATransitionCalculation
{
    public string TcjaCalcId { get; set; } = Guid.NewGuid().ToString();
    public string TaxYearId { get; set; } = string.Empty;
    public bool IsFiscalYearFiler { get; set; }
    public int Pre2018Days { get; set; }
    public int Post2018Days { get; set; }
    public int TotalDays { get; set; } = 365;
    public decimal Pre2018Rate { get; set; } = 35m;
    public decimal Post2018Rate { get; set; } = 21m;
    public decimal BlendedRate { get; set; } = 21m;
    public decimal ReductionRatio { get; set; } = 1m;
    public decimal GrossResearchCredit { get; set; }
    public decimal TcjaReducedCredit { get; set; }
}
