using CalEngine.Domain.Enums;

namespace CalEngine.Domain.Entities.RdTax;

/// <summary>
/// Link QREs to specific research projects for business component tracking.
/// </summary>
public class QREProjectMapping
{
    public string ProjectQreId { get; set; } = Guid.NewGuid().ToString();
    public string ProjectId { get; set; } = string.Empty;
    public string QreId { get; set; } = string.Empty;
    public QRECategory QreType { get; set; }
    public decimal AllocatedAmount { get; set; }
}
