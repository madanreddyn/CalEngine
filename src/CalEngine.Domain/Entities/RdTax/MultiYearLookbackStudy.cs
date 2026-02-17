namespace CalEngine.Domain.Entities.RdTax;

/// <summary>
/// Track comprehensive lookback studies from 1983 for identifying unclaimed credits.
/// </summary>
public class MultiYearLookbackStudy
{
    public string LookbackId { get; set; } = Guid.NewGuid().ToString();
    public string TaxpayerId { get; set; } = string.Empty;
    public int StudyStartYear { get; set; } = 1983;
    public int StudyEndYear { get; set; }
    public int TotalYearsAnalyzed { get; set; }
    public decimal TotalCreditsIdentified { get; set; }
    public decimal TotalCreditsClaimed { get; set; }
    public decimal TotalCreditsCarryforward { get; set; }
    public DateTime? StudyCompletionDate { get; set; }
    public string? StudyMethodology { get; set; }
}
