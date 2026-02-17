namespace CalEngine.Domain.Entities.RdTax;

/// <summary>
/// Link calculations to supporting documentation and workpapers for audit purposes.
/// </summary>
public class Form6765Workpaper
{
    public string WorkpaperId { get; set; } = Guid.NewGuid().ToString();
    public string TaxYearId { get; set; } = string.Empty;
    public string Form6765Section { get; set; } = string.Empty;
    public string CalculationType { get; set; } = string.Empty;
    public decimal CalculatedAmount { get; set; }
    public string? SupportingSchedule { get; set; }
    public string? WorkpaperFilePath { get; set; }
    public string? PreparerInitials { get; set; }
    public string? ReviewerInitials { get; set; }
    public DateTime? PreparationDate { get; set; }
}
