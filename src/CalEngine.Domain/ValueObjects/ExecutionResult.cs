namespace CalEngine.Domain.ValueObjects;

public record ExecutionResult(
    string FormulaName,
    bool Success,
    double ExecutionTimeMs,
    int RowsAffected,
    string? Error = null
);
