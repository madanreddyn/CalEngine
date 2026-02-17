namespace CalEngine.Domain.Enums;

/// <summary>
/// Business entity types for tax purposes.
/// </summary>
public enum EntityType
{
    CCorp,
    SCorp,
    Partnership,
    Llc,
    SoleProprietor,
    Trust
}

/// <summary>
/// Tax return filing status.
/// </summary>
public enum FilingStatus
{
    Original,
    Amended,
    Protective
}

/// <summary>
/// R&amp;D credit calculation method under IRC Section 41.
/// </summary>
public enum CalculationMethod
{
    Regular,
    Asc,
    Both
}

/// <summary>
/// Type of controlled group relationship.
/// </summary>
public enum ControlledGroupType
{
    ParentSub,
    BrotherSister,
    Combined
}

/// <summary>
/// Method for allocating credits within a controlled group.
/// </summary>
public enum AllocationMethod
{
    ProRata,
    Special,
    TaxEffected
}

/// <summary>
/// Qualified Research Expense categories per IRC Section 41.
/// </summary>
public enum QRECategory
{
    Wages,
    Supplies,
    Contract,
    Computer
}

/// <summary>
/// Method for allocating employee time to qualified research.
/// </summary>
public enum WageAllocationMethod
{
    TimeStudy,
    Survey,
    ActivityBased
}

/// <summary>
/// Permitted purpose under Section 41(d)(3).
/// </summary>
public enum ResearchPurpose
{
    Function,
    Performance,
    Reliability,
    Quality
}

/// <summary>
/// Status of a research project for qualification.
/// </summary>
public enum ProjectStatus
{
    New,
    Improved,
    NotApplicable
}

/// <summary>
/// Type of business transaction affecting R&amp;D credit.
/// </summary>
public enum TransactionType
{
    Acquisition,
    Disposition,
    Merger
}

/// <summary>
/// Type of purchase in M&amp;A transaction.
/// </summary>
public enum PurchaseType
{
    Asset,
    Stock
}

/// <summary>
/// Type of state R&amp;D credit calculation.
/// </summary>
public enum StateCreditType
{
    Incremental,
    Volume,
    Hybrid,
    Super
}

/// <summary>
/// State credit calculation basis.
/// </summary>
public enum StateCalculationMethod
{
    FederalBased,
    StateSpecific
}

/// <summary>
/// How a state handles fiscal year taxpayers.
/// </summary>
public enum FiscalYearHandling
{
    Calendar,
    Fiscal,
    Hybrid
}

/// <summary>
/// Statistical sampling methodology.
/// </summary>
public enum SamplingMethod
{
    /// <summary>Simple Random Sample.</summary>
    Srs,
    Stratified,
    Systematic,
    Cluster
}

/// <summary>
/// Method for extrapolating sample results to the population.
/// </summary>
public enum ExtrapolationMethod
{
    Ratio,
    MeanPerUnit,
    Regression
}

/// <summary>
/// Type of population for statistical sampling.
/// </summary>
public enum PopulationType
{
    Employees,
    Projects,
    Invoices,
    TimeRecords
}
