using System.Diagnostics;
using CalEngine.Domain.Entities;
using CalEngine.Domain.ValueObjects;

namespace CalEngine.Infrastructure.FormulaEngine;

public class GroupExecutor
{
    public ExecutionResult Execute(
        Formula formula,
        List<Dictionary<string, object?>> data,
        string aggregateFunction,
        string sourceColumn,
        List<string> groupByColumns,
        string outputColumn)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            var groups = data.GroupBy(row =>
                string.Join("|", groupByColumns.Select(g =>
                    row.TryGetValue(g, out var v) ? v?.ToString() ?? "" : "")));

            var groupResults = new Dictionary<string, double>();

            foreach (var group in groups)
            {
                var values = group
                    .Select(row => row.TryGetValue(sourceColumn, out var v) && v is not null
                        ? Convert.ToDouble(v) : 0.0)
                    .ToList();

                groupResults[group.Key] = AggregateHelper.Compute(aggregateFunction, values);
            }

            // Write results back to rows
            foreach (var row in data)
            {
                var key = string.Join("|", groupByColumns.Select(g =>
                    row.TryGetValue(g, out var v) ? v?.ToString() ?? "" : ""));
                if (groupResults.TryGetValue(key, out var val))
                    row[outputColumn] = val;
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
}
