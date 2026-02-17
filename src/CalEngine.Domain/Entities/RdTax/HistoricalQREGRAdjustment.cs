namespace CalEngine.Domain.Entities.RdTax;

/// <summary>
/// IRC Section 41(f)(3) basis adjustments for acquisitions and dispositions.
/// Adjusts historical QRE and gross receipts used in base period calculations.
/// </summary>
public class HistoricalQREGRAdjustment
{
    public string AdjustmentId { get; set; } = Guid.NewGuid().ToString();
    public string TransactionId { get; set; } = string.Empty;
    public int AdjustmentYear { get; set; }
    public decimal OriginalQre { get; set; }
    public decimal AcquiredQre { get; set; }
    public decimal AdjustedQre { get; set; }
    public decimal OriginalGr { get; set; }
    public decimal AcquiredGr { get; set; }
    public decimal AdjustedGr { get; set; }
    public decimal RecalculatedFbp { get; set; }
}
