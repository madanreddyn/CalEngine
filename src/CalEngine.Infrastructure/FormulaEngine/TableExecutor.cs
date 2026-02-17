using System.Diagnostics;
using CalEngine.Domain.Entities;
using CalEngine.Domain.ValueObjects;

namespace CalEngine.Infrastructure.FormulaEngine;

public class TableExecutor
{
    public ExecutionResult Execute(
        Formula formula,
        List<Dictionary<string, object?>> data,
        string aggregateFunction,
        string sourceColumn,
        string outputColumn)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            var values = data
                .Select(row => row.TryGetValue(sourceColumn, out var v) && v is not null
                    ? Convert.ToDouble(v) : 0.0)
                .ToList();

            var result = AggregateHelper.Compute(aggregateFunction, values);

            // Write to all rows (broadcast scalar)
            foreach (var row in data)
                row[outputColumn] = result;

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
    /// Execute a table-level formula and return the scalar result without broadcasting to rows.
    /// </summary>
    public (double Value, ExecutionResult Result) ExecuteScalar(
        Formula formula,
        List<Dictionary<string, object?>> data,
        string aggregateFunction,
        string sourceColumn)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            var values = data
                .Select(row => row.TryGetValue(sourceColumn, out var v) && v is not null
                    ? Convert.ToDouble(v) : 0.0)
                .ToList();

            var result = AggregateHelper.Compute(aggregateFunction, values);
            sw.Stop();
            return (result, new ExecutionResult(formula.Name, true, sw.Elapsed.TotalMilliseconds, data.Count));
        }
        catch (Exception ex)
        {
            sw.Stop();
            return (0, new ExecutionResult(formula.Name, false, sw.Elapsed.TotalMilliseconds, 0, ex.Message));
        }
    }
}
