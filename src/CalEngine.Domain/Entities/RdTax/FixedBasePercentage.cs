namespace CalEngine.Domain.Entities.RdTax;

public class FixedBasePercentage
{
    public string TaxpayerId { get; set; } = string.Empty;
    public string TaxYearId { get; set; } = string.Empty;
    public decimal TotalBasePeriodQres { get; set; }
    public decimal TotalBasePeriodGr { get; set; }
    public decimal ComputedFbp { get; set; }
    public decimal FinalFbp { get; set; }
    public bool StartupFirmFlag { get; set; }
    public decimal? StartupFirmPercentage { get; set; }
}
