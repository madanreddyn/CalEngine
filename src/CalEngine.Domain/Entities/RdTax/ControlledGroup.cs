using CalEngine.Domain.Enums;

namespace CalEngine.Domain.Entities.RdTax;

public class ControlledGroup
{
    public string ControlledGroupId { get; set; } = Guid.NewGuid().ToString();
    public string GroupName { get; set; } = string.Empty;
    public ControlledGroupType GroupType { get; set; }
    public string ParentTaxpayerId { get; set; } = string.Empty;
}

public class ControlledGroupMemberAllocation
{
    public string ControlledGroupId { get; set; } = string.Empty;
    public string TaxpayerId { get; set; } = string.Empty;
    public string TaxYearId { get; set; } = string.Empty;
    public decimal MemberQres { get; set; }
    public decimal AllocationPercentage { get; set; }
    public decimal AllocatedCreditAmount { get; set; }
    public DateOnly FiscalYearEnd { get; set; }
    public decimal AnnualizationFactor { get; set; } = 1m;
}
