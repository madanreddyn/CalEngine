namespace CalEngine.Domain.Entities.RdTax;

public class CreditLimitation
{
    public string TaxYearId { get; set; } = string.Empty;
    public decimal CurrentYearCredit { get; set; }
    public decimal RegularTaxLiability { get; set; }
    public decimal TentativeMinimumTax { get; set; }
    public decimal NetIncomeTax { get; set; }
    public decimal TwentyFivePctExcess { get; set; }
    public decimal AvailableOffsetLimit { get; set; }
    public decimal CreditUtilizedCurrent { get; set; }
    public decimal CreditCarryforward { get; set; }
    public int CarryforwardExpirationYear { get; set; }
}
