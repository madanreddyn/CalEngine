namespace CalEngine.Domain.Entities.RdTax;

public class PayrollTaxCredit
{
    public string TaxYearId { get; set; } = string.Empty;
    public bool IsQualifiedSmallBusiness { get; set; }
    public decimal AggregateGr5yr { get; set; }
    public int? FirstGrYear { get; set; }
    public decimal CurrentYearRdCredit { get; set; }
    public decimal PayrollCreditCap { get; set; } = 250_000m;
    public decimal PayrollCreditElected { get; set; }
    public decimal Quarter1Credit { get; set; }
    public decimal Quarter2Credit { get; set; }
    public decimal Quarter3Credit { get; set; }
    public decimal Quarter4Credit { get; set; }
    public decimal FicaLiability { get; set; }
    public bool ErtcReceivedFlag { get; set; }
}
