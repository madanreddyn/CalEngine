namespace CalEngine.Domain.Entities.RdTax;

public class StateRDCalculation
{
    public string TaxYearId { get; set; } = string.Empty;
    public string StateCode { get; set; } = string.Empty;
    public int StateTaxYear { get; set; }
    public decimal TotalQres { get; set; }
    public decimal ApportionedQres { get; set; }
    public decimal ApportionmentFactor { get; set; }
    public decimal StateBaseAmount { get; set; }
    public decimal ExcessQre { get; set; }
    public decimal StateCreditRate { get; set; }
    public decimal CalculatedStateCredit { get; set; }
    public bool PiggybackFederalFlag { get; set; }
}
