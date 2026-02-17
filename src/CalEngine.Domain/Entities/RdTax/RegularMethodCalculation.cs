namespace CalEngine.Domain.Entities.RdTax;

public class RegularMethodCalculation
{
    public string TaxYearId { get; set; } = string.Empty;
    public decimal CurrentYearQres { get; set; }
    public decimal FixedBasePercentage { get; set; }
    public decimal AverageAnnualGr4yr { get; set; }
    public decimal BaseAmount { get; set; }
    public decimal ExcessQre { get; set; }
    public decimal CreditRate { get; set; } = 20m;
    public decimal CalculatedCreditRegular { get; set; }
    public bool ReducedCreditFlag { get; set; }
    public decimal ReducedCreditRate { get; set; } = 20m;
    public decimal FinalRegularCredit { get; set; }
}
