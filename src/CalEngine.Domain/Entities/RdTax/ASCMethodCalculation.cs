namespace CalEngine.Domain.Entities.RdTax;

public class ASCMethodCalculation
{
    public string TaxYearId { get; set; } = string.Empty;
    public decimal CurrentYearQres { get; set; }
    public decimal QreYear1 { get; set; }
    public decimal QreYear2 { get; set; }
    public decimal QreYear3 { get; set; }
    public decimal AverageQre3yr { get; set; }
    public decimal FiftyPercentAvg { get; set; }
    public decimal ExcessOverFiftyPct { get; set; }
    public decimal AscCreditRate { get; set; } = 14m;
    public decimal CalculatedCreditAsc { get; set; }
    public bool ReducedCreditFlag { get; set; }
    public decimal ReducedCreditRate { get; set; } = 14m;
    public decimal FinalAscCredit { get; set; }
}
