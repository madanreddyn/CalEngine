namespace CalEngine.Domain.Entities.RdTax;

public class Form6765Output
{
    // Part I - Regular Method
    public decimal Line1Wages { get; set; }
    public decimal Line2Supplies { get; set; }
    public decimal Line3ContractResearch { get; set; }
    public decimal Line4ComputerTime { get; set; }
    public decimal Line5TotalQre { get; set; }
    public decimal Line6BaseAmount { get; set; }
    public decimal Line7Excess { get; set; }
    public decimal Line8Credit { get; set; }

    // Part II - ASC Method
    public decimal Line24CurrentQre { get; set; }
    public decimal Line25PriorYearQre { get; set; }
    public decimal Line26SecondPriorQre { get; set; }
    public decimal Line27ThirdPriorQre { get; set; }
    public decimal Line28AvgQre { get; set; }
    public decimal Line29FiftyPct { get; set; }
    public decimal Line30Excess { get; set; }
    public decimal Line31Credit { get; set; }

    // Final
    public decimal FinalCredit { get; set; }
    public string MethodUsed { get; set; } = "ASC";
}
