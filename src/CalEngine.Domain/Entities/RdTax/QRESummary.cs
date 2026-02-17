using CalEngine.Domain.Enums;

namespace CalEngine.Domain.Entities.RdTax;

public class QRESummary
{
    public string QreSummaryId { get; set; } = Guid.NewGuid().ToString();
    public string TaxYearId { get; set; } = string.Empty;
    public QRECategory QreCategory { get; set; }
    public decimal TotalQreAmount { get; set; }
    public decimal FiscalizedAmount { get; set; }
    public decimal AnnualizedAmount { get; set; }
}
