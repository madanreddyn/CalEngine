namespace CalEngine.Domain.Enums;

/// <summary>
/// Supported aggregate functions for group and table level formulas.
/// </summary>
public enum AggregateFunction
{
    Sum,
    Avg,
    Count,
    Min,
    Max,
    First,
    Last,
    Std,
    Var,
    Median
}
