using CalEngine.Domain.Enums;

namespace CalEngine.Domain.Entities.RdTax;

/// <summary>
/// Handle state fiscal vs calendar year differences for multi-state filers.
/// </summary>
public class StateFiscalYearMapping
{
    public string FiscalMappingId { get; set; } = Guid.NewGuid().ToString();
    public string TaxpayerId { get; set; } = string.Empty;
    public int FederalTaxYear { get; set; }
    public string StateCode { get; set; } = string.Empty;
    public int StateFiscalYear { get; set; }
    public DateTime FiscalYearStart { get; set; }
    public DateTime FiscalYearEnd { get; set; }
    public AllocationMethod AllocationMethod { get; set; } = AllocationMethod.ProRata;
}
