using CalEngine.Domain.Enums;

namespace CalEngine.Domain.Entities.RdTax;

/// <summary>
/// Define qualified research activities (business components) per IRC Section 41(d).
/// </summary>
public class ResearchProject
{
    public string ProjectId { get; set; } = Guid.NewGuid().ToString();
    public string TaxpayerId { get; set; } = string.Empty;
    public string TaxYearId { get; set; } = string.Empty;
    public string ProjectCode { get; set; } = string.Empty;
    public string ProjectName { get; set; } = string.Empty;
    public string BusinessComponent { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public string UncertaintyEliminated { get; set; } = string.Empty;
    public string ExperimentationProcess { get; set; } = string.Empty;
    public bool TechnologicalInNature { get; set; } = true;
    public ProjectStatus NewOrImproved { get; set; } = ProjectStatus.Improved;
    public ResearchPurpose PermittedPurpose { get; set; } = ResearchPurpose.Function;
    public decimal TotalProjectQres { get; set; }
    public bool FourPartTestMet { get; set; } = true;
}
