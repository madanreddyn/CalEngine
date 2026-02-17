using CalEngine.Domain.Enums;

namespace CalEngine.Domain.Entities.RdTax;

/// <summary>
/// Track IRC Section 41(f)(3) major acquisitions and dispositions
/// that require recalculation of base amounts and gross receipts.
/// </summary>
public class BusinessTransaction
{
    public string TransactionId { get; set; } = Guid.NewGuid().ToString();
    public string TaxpayerId { get; set; } = string.Empty;
    public TransactionType TransactionType { get; set; }
    public DateTime TransactionDate { get; set; }
    public string AcquiredEntityName { get; set; } = string.Empty;
    public string? AcquiredEntityEin { get; set; }
    public string TradeOrBusinessAcquired { get; set; } = string.Empty;
    public decimal PurchasePrice { get; set; }
    public PurchaseType AssetVsStock { get; set; } = PurchaseType.Asset;
    public bool StepInRightsApply { get; set; }
}
