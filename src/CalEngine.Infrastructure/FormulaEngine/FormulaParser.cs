using System.Text.RegularExpressions;
using CalEngine.Domain.Enums;
using CalEngine.Domain.Interfaces;
using CalEngine.Domain.ValueObjects;

namespace CalEngine.Infrastructure.FormulaEngine;

public class FormulaParser : IFormulaParser
{
    private static readonly HashSet<string> AggregateFunctions = new(StringComparer.OrdinalIgnoreCase)
        { "SUM", "AVG", "COUNT", "MIN", "MAX", "FIRST", "LAST", "STD", "VAR", "MEDIAN", "MEAN" };

    private static readonly HashSet<string> AllowedFunctions = new(StringComparer.OrdinalIgnoreCase)
        { "abs", "min", "max", "round", "sqrt", "log", "log10", "log2", "exp",
          "sin", "cos", "tan", "floor", "ceil", "where", "sum", "avg", "count",
          "mean", "std", "var", "median", "pow", "if" };

    private static readonly Regex IdentifierPattern = new(@"\b([a-zA-Z_][a-zA-Z0-9_]*)\b", RegexOptions.Compiled);

    public ParsedFormula Parse(string formulaStr, FormulaLevel level = FormulaLevel.Row)
    {
        formulaStr = formulaStr.Trim();
        var dependencies = ExtractDependencies(formulaStr);
        var aggFuncs = FindAggregateFunctions(formulaStr);
        var errors = ValidateExpression(formulaStr);

        if (level == FormulaLevel.Row && aggFuncs.Count > 0)
            errors.Add($"Aggregate functions {string.Join(",", aggFuncs)} not allowed in row-level formulas");

        if (level == FormulaLevel.Table && aggFuncs.Count == 0)
            errors.Add("Table-level formula must contain at least one aggregate function");

        return new ParsedFormula(
            Name: string.Empty,
            Expression: formulaStr,
            Dependencies: dependencies,
            AggregateFunctions: aggFuncs,
            IsValid: errors.Count == 0,
            Errors: errors,
            Level: level
        );
    }

    public (bool IsValid, List<string> Errors) ValidateFormula(string formulaStr, FormulaLevel level, HashSet<string> availableColumns)
    {
        var parsed = Parse(formulaStr, level);
        var errors = new List<string>(parsed.Errors);
        var missing = parsed.Dependencies.Except(availableColumns).ToList();
        if (missing.Count > 0)
            errors.Add($"Unknown columns referenced: {string.Join(", ", missing)}");
        return (errors.Count == 0, errors);
    }

    private HashSet<string> ExtractDependencies(string expression)
    {
        var deps = new HashSet<string>();
        foreach (Match m in IdentifierPattern.Matches(expression))
        {
            var id = m.Groups[1].Value;
            if (!AllowedFunctions.Contains(id) && id != "True" && id != "False"
                && !double.TryParse(id, out _))
                deps.Add(id);
        }
        return deps;
    }

    private HashSet<string> FindAggregateFunctions(string expression)
    {
        var found = new HashSet<string>();
        foreach (var func in AggregateFunctions)
        {
            if (Regex.IsMatch(expression, $@"\b{func}\s*\(", RegexOptions.IgnoreCase))
                found.Add(func);
        }
        return found;
    }

    private static List<string> ValidateExpression(string expression)
    {
        var errors = new List<string>();
        if (expression.Count(c => c == '(') != expression.Count(c => c == ')'))
            errors.Add("Unbalanced parentheses");

        var dangerous = new[] { "__", "import", "exec", "eval", "compile", "System.IO", "Process.Start" };
        foreach (var pattern in dangerous)
            if (expression.Contains(pattern, StringComparison.OrdinalIgnoreCase))
                errors.Add($"Expression contains forbidden pattern: {pattern}");

        return errors;
    }
}
