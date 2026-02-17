using CalEngine.Domain.Enums;

namespace CalEngine.Domain.Entities.RdTax;

public class StateRDConfiguration
{
    public string StateCode { get; set; } = string.Empty;
    public string StateName { get; set; } = string.Empty;
    public StateCreditType CreditType { get; set; }
    public StateCalculationMethod CalculationMethod { get; set; }
    public decimal CreditRate { get; set; }
    public bool HasAnnualCap { get; set; }
    public decimal? AnnualCapAmount { get; set; }
}
