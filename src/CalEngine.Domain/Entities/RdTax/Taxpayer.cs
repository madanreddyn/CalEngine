using CalEngine.Domain.Enums;

namespace CalEngine.Domain.Entities.RdTax;

public class Taxpayer
{
    public string TaxpayerId { get; set; } = Guid.NewGuid().ToString();
    public string LegalName { get; set; } = string.Empty;
    public string Ein { get; set; } = string.Empty;
    public EntityType EntityType { get; set; } = EntityType.CCorp;
    public string FiscalYearEnd { get; set; } = "12/31";
    public string? SicCode { get; set; }
    public string? NaicsCode { get; set; }
    public DateOnly? IncorporationDate { get; set; }
    public bool IsControlledGroupMember { get; set; }
    public string? ControlledGroupId { get; set; }
    public bool IsStartup { get; set; }
    public bool PayrollTaxCreditEligible { get; set; }
    public bool ErtcRecipient { get; set; }
}
