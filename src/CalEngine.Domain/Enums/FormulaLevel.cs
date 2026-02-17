namespace CalEngine.Domain.Enums;

/// <summary>
/// Level at which a formula operates.
/// </summary>
public enum FormulaLevel
{
    /// <summary>Row-wise calculations (e.g., margin = amount * 0.3).</summary>
    Row,

    /// <summary>Group aggregations (e.g., SUM(amount) BY region).</summary>
    Group,

    /// <summary>Table-level aggregations (e.g., grand_total = SUM(amount)).</summary>
    Table
}
