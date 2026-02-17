namespace CalEngine.Domain.Entities.RdTax;

public class QREComputerLease
{
    public string ComputerQreId { get; set; } = Guid.NewGuid().ToString();
    public string TaxYearId { get; set; } = string.Empty;
    public string VendorName { get; set; } = string.Empty;
    public decimal TotalLeaseAmount { get; set; }
    public decimal QualifiedAmount { get; set; }
    public decimal QualifiedPercentage { get; set; } = 100m;
}
