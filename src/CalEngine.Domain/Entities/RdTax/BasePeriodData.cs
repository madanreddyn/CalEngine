namespace CalEngine.Domain.Entities.RdTax;

public class BasePeriodData
{
    public string BasePeriodId { get; set; } = Guid.NewGuid().ToString();
    public string TaxpayerId { get; set; } = string.Empty;
    public int BaseYear { get; set; }
    public decimal GrossReceipts { get; set; }
    public decimal QualifiedResearchExpenses { get; set; }
    public bool IsBasePeriodYear { get; set; }
    public bool ShortYearFlag { get; set; }
}
