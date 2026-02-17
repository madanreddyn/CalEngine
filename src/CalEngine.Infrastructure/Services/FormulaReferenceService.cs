namespace CalEngine.Infrastructure.Services;

public record FormulaReference(
    string FormulaName,
    string Formula,
    string Description,
    string IrcReference,
    string Example);

public class FormulaReferenceService
{
    private static readonly List<FormulaReference> _references = new()
    {
        new("Total QRE", "Wage QRE + Supply QRE + Contract QRE + Computer QRE", "Sum of all qualified research expense categories", "§41(b)", "W:$500K + S:$100K + C:$200K + Comp:$50K = $850K"),
        new("Wage QRE", "SUM(W-2 wages * qualified_percentage / 100)", "Wages for qualified services per §41(b)(2)(A)", "§41(b)(2)(A)", "$100,000 W-2 * 60% = $60,000"),
        new("Contract QRE (65%)", "qualified_amount * 0.65", "65% of amounts paid for qualified research", "§41(b)(3)(A)", "$100,000 contract * 65% = $65,000"),
        new("Contract QRE (75% QRC)", "qualified_amount * 0.75", "75% if qualified research consortium", "§41(b)(3)(C)", "$100,000 QRC * 75% = $75,000"),
        new("Computer QRE", "SUM(qualified_amount for computer leases)", "Computer rental for research purposes", "§41(b)(2)(A)(iii)", "Lease $50,000 * 80% qualified = $40,000"),
        new("Fixed-Base Percentage", "MIN(Total Base QREs / Total Base GRs * 100, 16%)", "FBP from 1984-1988 base period, capped at 16%", "§41(c)(3)", "$1M QRE / $10M GR = 10%"),
        new("Base Amount", "FBP * Average Annual GR (4 years)", "Base amount for Regular Method credit", "§41(c)(1)", "10% * $8M avg GR = $800,000"),
        new("Regular Method Credit", "20% * MAX(Current QRE - Base Amount, 0)", "Traditional R&D credit under Section 41(a)(1)", "§41(a)(1)", "20% * ($2M - $800K) = $240,000"),
        new("Reduced Regular Credit", "13% * MAX(Current QRE - Base Amount, 0)", "Reduced credit election under Section 280C(c)(3)", "§280C(c)(3)", "13% * ($2M - $800K) = $156,000"),
        new("ASC Method Credit", "14% * MAX(Current QRE - 50% * Avg 3yr QRE, 0)", "Alternative Simplified Credit", "§41(c)(4)", "14% * ($2M - 50%*$1.5M) = $175,000"),
        new("Reduced ASC Credit", "6% * MAX(Current QRE - 50% * Avg 3yr QRE, 0)", "Reduced ASC election", "§280C(c)(3)", "6% * ($2M - $750K) = $75,000"),
        new("Fiscalized W-2 Wages", "(CY1_W2 * m1/12 * pct1/100) + (CY2_W2 * m2/12 * pct2/100)", "Convert calendar year W-2 to fiscal year QRE", "§41(b)(2)", "($120K * 6/12 * 50%) + ($130K * 6/12 * 55%) = $65,750"),
        new("Controlled Group Allocation", "(Member QREs / Total Group QREs) * Group Credit", "Pro-rata allocation to controlled group members", "§41(f)(1)", "40% * $800K credit = $320,000"),
        new("Credit Limitation", "MIN(Credit, Available Offset, Regular Tax)", "Tax liability limitation on credit utilization", "§38(c)", "MIN($240K credit, $200K offset, $500K tax) = $200K"),
        new("Payroll Tax Credit", "MIN(R&D Credit, $250,000)", "Qualified small business payroll tax offset", "§41(h)", "MIN($300K, $250K) = $250,000"),
        new("State Credit (Incremental)", "State Rate * MAX(Apportioned QRE - Base, 0)", "State-level incremental R&D credit", "Various", "24% * ($2.5M - $1.5M) = $240,000"),
        new("State Credit (Volume)", "State Rate * Apportioned QRE", "State-level volume R&D credit", "Various", "5% * $2,500,000 = $125,000"),
        new("Annualization Factor", "12 / actual_months", "Annualize amounts for short tax years", "§41(f)(4)", "12 / 9 months = 1.333"),
        new("TCJA Blended Rate", "(Pre-2018 days * 35% + Post-2018 days * 21%) / Total days", "Blended rate for fiscal years straddling 12/31/2017", "§15(a)", "(182*35% + 183*21%) / 365 = 27.97%"),
        new("Regression Extrapolation", "N * ȳ + b * (X_total - N * x̄)", "OLS regression-based statistical extrapolation", "Rev. Proc. 2011-16", "1000 * $500 + 0.6 * ($2M - 1000*$800) = $380,000"),
    };

    public static List<FormulaReference> GetAll() => _references;

    public static List<string> GetCategories() => new()
    {
        "QRE Calculations", "Federal Credit Methods", "Credit Limitations",
        "Special Calculations", "State Credits", "Statistical Sampling"
    };
}
