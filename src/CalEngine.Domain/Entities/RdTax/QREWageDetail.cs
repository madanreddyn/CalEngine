using CalEngine.Domain.Enums;

namespace CalEngine.Domain.Entities.RdTax;

public class QREWageDetail
{
    public string WageQreId { get; set; } = Guid.NewGuid().ToString();
    public string TaxYearId { get; set; } = string.Empty;
    public string EmployeeId { get; set; } = string.Empty;
    public string EmployeeName { get; set; } = string.Empty;
    public decimal TotalW2Wages { get; set; }
    public decimal QualifiedWagePercentage { get; set; }
    public decimal QualifiedWageAmount { get; set; }
    public bool IsSupervisor { get; set; }
    public bool DirectlySupervised { get; set; } = true;
    public int W2CalendarYear { get; set; }
    public WageAllocationMethod AllocationMethod { get; set; } = WageAllocationMethod.TimeStudy;

    public decimal CalculatedQreWage => TotalW2Wages * QualifiedWagePercentage / 100m;
}
