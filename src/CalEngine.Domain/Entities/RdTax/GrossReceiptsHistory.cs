namespace CalEngine.Domain.Entities.RdTax;

/// <summary>
/// Annual gross receipts tracking for ASC and Regular method base amount calculations.
/// </summary>
public class GrossReceiptsHistory
{
    public string GrHistoryId { get; set; } = Guid.NewGuid().ToString();
    public string TaxpayerId { get; set; } = string.Empty;
    public int CalendarYear { get; set; }
    public int TaxYear { get; set; }
    public decimal TotalGrossReceipts { get; set; }
    public bool ShortYearFlag { get; set; }
    public decimal? ShortYearMonths { get; set; }
    public decimal AnnualizedGr { get; set; }
    public decimal AcquisitionGrAdjustment { get; set; }
    public decimal DispositionGrAdjustment { get; set; }
    public decimal AdjustedGr { get; set; }
}
