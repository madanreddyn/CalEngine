namespace CalEngine.Domain.Entities.RdTax;

/// <summary>
/// Audit trail for recalculated credits after acquisitions/dispositions.
/// </summary>
public class RecalculationLog
{
    public string RecalcLogId { get; set; } = Guid.NewGuid().ToString();
    public string TransactionId { get; set; } = string.Empty;
    public string TaxYearId { get; set; } = string.Empty;
    public decimal OriginalCreditAmount { get; set; }
    public decimal RecalculatedCreditAmount { get; set; }
    public decimal CreditDifference { get; set; }
    public DateTime RecalculationDate { get; set; }
    public string RecalculationReason { get; set; } = string.Empty;
}
