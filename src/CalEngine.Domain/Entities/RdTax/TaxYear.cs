using CalEngine.Domain.Enums;

namespace CalEngine.Domain.Entities.RdTax;

public class TaxYear
{
    public string TaxYearId { get; set; } = Guid.NewGuid().ToString();
    public string TaxpayerId { get; set; } = string.Empty;
    public int TaxYearValue { get; set; }
    public DateOnly PeriodStartDate { get; set; }
    public DateOnly PeriodEndDate { get; set; }
    public bool ShortYearFlag { get; set; }
    public decimal? ShortYearMonths { get; set; }
    public FilingStatus FilingStatus { get; set; } = FilingStatus.Original;
    public CalculationMethod CalculationMethodValue { get; set; } = CalculationMethod.Both;
    public decimal CreditCarryforwardFromPrior { get; set; }
    public decimal FederalTaxLiability { get; set; }
    public decimal AmtLiability { get; set; }
    public decimal TentativeMinimumTax { get; set; }
}
