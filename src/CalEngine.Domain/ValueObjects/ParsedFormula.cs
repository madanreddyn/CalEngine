using CalEngine.Domain.Enums;

namespace CalEngine.Domain.ValueObjects;

public record ParsedFormula(
    string Name,
    string Expression,
    HashSet<string> Dependencies,
    HashSet<string> AggregateFunctions,
    bool IsValid,
    List<string> Errors,
    FormulaLevel Level,
    List<string>? GroupBy = null
);
