namespace CalEngine.Domain.Entities.RdTax;

public class USRDTaxCreditCalculation
{
    public string CalculationId { get; set; } = Guid.NewGuid().ToString();
    public Taxpayer Taxpayer { get; set; } = new();
    public TaxYear TaxYear { get; set; } = new();

    // QRE Inputs
    public List<QREWageDetail> WageQres { get; set; } = new();
    public List<QRESupplyDetail> SupplyQres { get; set; } = new();
    public List<QREContractResearch> ContractQres { get; set; } = new();
    public List<QREComputerLease> ComputerQres { get; set; } = new();

    // Research Projects
    public List<ResearchProject> Projects { get; set; } = new();

    // Historical Data
    public List<BasePeriodData> BasePeriodData { get; set; } = new();
    public List<GrossReceiptsHistory> GrossReceiptsHistory { get; set; } = new();

    // Calculation Results
    public RegularMethodCalculation? RegularMethodCalc { get; set; }
    public ASCMethodCalculation? AscMethodCalc { get; set; }
    public MethodComparison? MethodComparison { get; set; }
    public CreditLimitation? CreditLimitation { get; set; }

    // Special Calculations
    public PayrollTaxCredit? PayrollTaxCredit { get; set; }
    public TCJATransitionCalculation? TcjaCalculation { get; set; }

    // State Credits
    public List<StateRDCalculation> StateCalculations { get; set; } = new();

    // Controlled Group
    public ControlledGroup? ControlledGroup { get; set; }
    public ControlledGroupMemberAllocation? MemberAllocation { get; set; }

    // Adjustments
    public List<BusinessTransaction> Transactions { get; set; } = new();
    public List<HistoricalQREGRAdjustment> HistoricalAdjustments { get; set; } = new();

    // Sampling
    public List<SamplePopulation> SamplePopulations { get; set; } = new();
    public List<Extrapolation> Extrapolations { get; set; } = new();

    // W-2 Fiscalization
    public List<W2Fiscalization> Fiscalizations { get; set; } = new();

    // Audit Trail
    public List<Form6765Workpaper> Workpapers { get; set; } = new();

    // Computed totals
    public decimal TotalWageQre => WageQres.Sum(w => w.QualifiedWageAmount);
    public decimal TotalSupplyQre => SupplyQres.Sum(s => s.QualifiedAmount);
    public decimal TotalContractQre => ContractQres
        .Where(c => !c.ForeignResearchFlag && c.SubstantialRightsRetained)
        .Sum(c => c.QualifiedAmount * c.QrcPercentage / 100m);
    public decimal TotalComputerQre => ComputerQres.Sum(c => c.QualifiedAmount);
    public decimal TotalQre => TotalWageQre + TotalSupplyQre + TotalContractQre + TotalComputerQre;
}
