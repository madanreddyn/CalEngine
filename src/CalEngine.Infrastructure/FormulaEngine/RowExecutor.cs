using System.Diagnostics;
using System.Text.RegularExpressions;
using CalEngine.Domain.Entities;
using CalEngine.Domain.ValueObjects;

namespace CalEngine.Infrastructure.FormulaEngine;

public class RowExecutor
{
    private readonly NoStringFormulaEvaluator _evaluator = new();

    /// <summary>
    /// Threshold for switching to vectorized execution.
    /// Below this, per-row evaluation has less overhead.
    /// </summary>
    private const int VectorizeThreshold = 100;

    public ExecutionResult Execute(
        Formula formula,
        List<Dictionary<string, object?>> data,
        string outputColumn)
    {
        if (data.Count == 0)
            return new ExecutionResult(formula.Name, true, 0, 0);

        // Use vectorized path for large datasets with pure arithmetic expressions
        if (data.Count >= VectorizeThreshold && IsVectorizable(formula.Expression, formula.Dependencies))
            return ExecuteVectorized(formula, data, outputColumn);

        return ExecutePerRow(formula, data, outputColumn);
    }

    /// <summary>
    /// Standard per-row evaluation using NoStringEvaluator.
    /// </summary>
    private ExecutionResult ExecutePerRow(
        Formula formula,
        List<Dictionary<string, object?>> data,
        string outputColumn)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            foreach (var row in data)
            {
                var variables = new Dictionary<string, double>();
                foreach (var dep in formula.Dependencies)
                {
                    if (row.TryGetValue(dep, out var val) && val is not null)
                        variables[dep] = Convert.ToDouble(val);
                    else
                        variables[dep] = 0.0;
                }

                var result = _evaluator.EvaluateWithDefaults(formula.Expression, variables);
                row[outputColumn] = result;
            }

            sw.Stop();
            return new ExecutionResult(formula.Name, true, sw.Elapsed.TotalMilliseconds, data.Count);
        }
        catch (Exception ex)
        {
            sw.Stop();
            return new ExecutionResult(formula.Name, false, sw.Elapsed.TotalMilliseconds, 0, ex.Message);
        }
    }

    /// <summary>
    /// Vectorized batch execution: extracts columns as double[], computes all rows
    /// in a tight loop, then writes results back in bulk.
    /// Avoids per-row dictionary lookups and boxing overhead.
    /// </summary>
    private ExecutionResult ExecuteVectorized(
        Formula formula,
        List<Dictionary<string, object?>> data,
        string outputColumn)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            int rowCount = data.Count;
            var deps = formula.Dependencies.ToList();

            // Extract dependency columns into contiguous arrays
            var columns = new Dictionary<string, double[]>(deps.Count);
            foreach (var dep in deps)
            {
                var arr = new double[rowCount];
                for (int i = 0; i < rowCount; i++)
                {
                    if (data[i].TryGetValue(dep, out var val) && val is not null)
                        arr[i] = Convert.ToDouble(val);
                    // else remains 0.0 (default)
                }
                columns[dep] = arr;
            }

            // Evaluate all rows using pre-extracted arrays
            var results = new double[rowCount];
            var variables = new Dictionary<string, double>(deps.Count);

            for (int i = 0; i < rowCount; i++)
            {
                foreach (var dep in deps)
                    variables[dep] = columns[dep][i];

                results[i] = _evaluator.EvaluateWithDefaults(formula.Expression, variables);
            }

            // Write results back in bulk
            for (int i = 0; i < rowCount; i++)
                data[i][outputColumn] = results[i];

            sw.Stop();
            return new ExecutionResult(formula.Name, true, sw.Elapsed.TotalMilliseconds, rowCount);
        }
        catch (Exception)
        {
            sw.Stop();
            // Fall back to per-row on failure
            return ExecutePerRow(formula, data, outputColumn);
        }
    }

    /// <summary>
    /// Check if an expression is suitable for vectorized computation.
    /// Pure arithmetic with column references works well; function-heavy expressions less so.
    /// </summary>
    private static bool IsVectorizable(string expression, HashSet<string> dependencies)
    {
        if (dependencies.Count == 0) return false;

        // Expressions with unsupported functions shouldn't be vectorized
        var unsupported = new[] { "where(", "if(", "IF(" };
        foreach (var pattern in unsupported)
        {
            if (expression.Contains(pattern, StringComparison.OrdinalIgnoreCase))
                return false;
        }

        return true;
    }
}
