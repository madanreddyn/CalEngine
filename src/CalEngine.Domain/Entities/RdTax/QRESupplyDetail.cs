namespace CalEngine.Domain.Entities.RdTax;

public class QRESupplyDetail
{
    public string SupplyQreId { get; set; } = Guid.NewGuid().ToString();
    public string TaxYearId { get; set; } = string.Empty;
    public string VendorName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public decimal QualifiedPercentage { get; set; } = 100m;
    public decimal QualifiedAmount { get; set; }
    public string? ProjectId { get; set; }
}
