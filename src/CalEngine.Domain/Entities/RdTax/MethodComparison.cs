using CalEngine.Domain.Enums;

namespace CalEngine.Domain.Entities.RdTax;

public class MethodComparison
{
    public string TaxYearId { get; set; } = string.Empty;
    public decimal RegularCreditAmount { get; set; }
    public decimal AscCreditAmount { get; set; }
    public CalculationMethod ElectedMethod { get; set; }
    public decimal FinalCreditClaimed { get; set; }
    public bool ElectionBindingFlag { get; set; }
    public CalculationMethod? PriorYearMethod { get; set; }
}
