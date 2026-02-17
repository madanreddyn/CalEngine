using CalEngine.Domain.Enums;
using CalEngine.Domain.ValueObjects;

namespace CalEngine.Domain.Interfaces;

public interface IFormulaParser
{
    ParsedFormula Parse(string formulaStr, FormulaLevel level = FormulaLevel.Row);
    (bool IsValid, List<string> Errors) ValidateFormula(string formulaStr, FormulaLevel level, HashSet<string> availableColumns);
}
