namespace CalEngine.Domain.Entities.RdTax;

public class QREContractResearch
{
    public string ContractQreId { get; set; } = Guid.NewGuid().ToString();
    public string TaxYearId { get; set; } = string.Empty;
    public string ContractorName { get; set; } = string.Empty;
    public decimal TotalContractAmount { get; set; }
    public decimal QualifiedAmount { get; set; }
    public decimal QrcPercentage { get; set; } = 65m;
    public bool ForeignResearchFlag { get; set; }
    public bool SubstantialRightsRetained { get; set; } = true;
    public bool IsConsortia { get; set; }
}
