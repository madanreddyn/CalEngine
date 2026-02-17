using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.RegularExpressions;
using CalEngine.Domain.Entities;
using CalEngine.Domain.Enums;
using CalEngine.Domain.ValueObjects;

namespace CalEngine.Infrastructure.FormulaEngine;

/// <summary>
/// Orchestrates parallel execution of independent formulas.
/// Uses the DependencyTracker's execution plan to identify which formulas
/// can safely execute concurrently (same DAG level, no inter-dependencies).
/// </summary>
public class ParallelFormulaExecutor
{
    private readonly RowExecutor _rowExecutor;
    private readonly GroupExecutor _groupExecutor;
    private readonly TableExecutor _tableExecutor;
    private readonly int _maxDegreeOfParallelism;

    public ParallelFormulaExecutor(
        RowExecutor rowExecutor,
        GroupExecutor groupExecutor,
        TableExecutor tableExecutor,
        int maxDegreeOfParallelism = 4)
    {
        _rowExecutor = rowExecutor;
        _groupExecutor = groupExecutor;
        _tableExecutor = tableExecutor;
        _maxDegreeOfParallelism = maxDegreeOfParallelism;
    }

    /// <summary>
    /// Execute formulas in parallel groups according to the execution plan.
    /// Within each group, formulas are independent and can run concurrently.
    /// Groups are executed sequentially (each group depends on the previous).
    /// </summary>
    public List<ExecutionResult> ExecuteWithPlan(
        ExecutionPlan plan,
        FormulaSet formulaSet,
        List<Dictionary<string, object?>> data)
    {
        var allResults = new List<ExecutionResult>();
        var formulaLookup = formulaSet.GetEnabledFormulas().ToDictionary(f => f.Name, StringComparer.OrdinalIgnoreCase);

        foreach (var group in plan.ParallelGroups)
        {
            var formulas = group
                .Where(name => formulaLookup.ContainsKey(name))
                .Select(name => formulaLookup[name])
                .ToList();

            if (formulas.Count == 0) continue;

            if (formulas.Count == 1)
            {
                // Single formula, no parallelism needed
                var result = ExecuteSingleFormula(formulas[0], data);
                allResults.Add(result);
            }
            else
            {
                // Multiple independent formulas: execute in parallel
                var groupResults = ExecuteParallelGroup(formulas, data);
                allResults.AddRange(groupResults);
            }
        }

        return allResults;
    }

    /// <summary>
    /// Execute a group of independent formulas in parallel.
    /// Row formulas operate on snapshot copies to avoid data races, then merge results.
    /// Group and Table formulas execute sequentially (they modify shared aggregation state).
    /// </summary>
    private List<ExecutionResult> ExecuteParallelGroup(
        List<Formula> formulas,
        List<Dictionary<string, object?>> data)
    {
        // Separate by level - row formulas can truly parallelize, aggregations less so
        var rowFormulas = formulas.Where(f => f.Level == FormulaLevel.Row).ToList();
        var groupFormulas = formulas.Where(f => f.Level == FormulaLevel.Group).ToList();
        var tableFormulas = formulas.Where(f => f.Level == FormulaLevel.Table).ToList();

        var results = new ConcurrentBag<ExecutionResult>();

        // Parallel row formula execution
        if (rowFormulas.Count > 1)
        {
            var parallelOptions = new ParallelOptions
            {
                MaxDegreeOfParallelism = _maxDegreeOfParallelism
            };

            // Each row formula writes to a different output column, so they can
            // safely execute in parallel on the same data
            Parallel.ForEach(rowFormulas, parallelOptions, formula =>
            {
                var result = _rowExecutor.Execute(formula, data, formula.Name);
                results.Add(result);
            });
        }
        else if (rowFormulas.Count == 1)
        {
            results.Add(_rowExecutor.Execute(rowFormulas[0], data, rowFormulas[0].Name));
        }

        // Group formulas (sequential since they modify grouping state)
        foreach (var formula in groupFormulas)
        {
            var result = ExecuteSingleFormula(formula, data);
            results.Add(result);
        }

        // Table formulas (sequential since they broadcast to all rows)
        foreach (var formula in tableFormulas)
        {
            var result = ExecuteSingleFormula(formula, data);
            results.Add(result);
        }

        return results.ToList();
    }

    private ExecutionResult ExecuteSingleFormula(Formula formula, List<Dictionary<string, object?>> data)
    {
        switch (formula.Level)
        {
            case FormulaLevel.Row:
                return _rowExecutor.Execute(formula, data, formula.Name);

            case FormulaLevel.Group:
            {
                var aggMatch = Regex.Match(formula.Expression, @"(\w+)\s*\(\s*(\w+)\s*\)", RegexOptions.IgnoreCase);
                if (aggMatch.Success)
                {
                    var aggFunc = aggMatch.Groups[1].Value;
                    var sourceCol = aggMatch.Groups[2].Value;
                    var groupByCols = formula.GroupBy ?? new List<string>();
                    return _groupExecutor.Execute(formula, data, aggFunc, sourceCol, groupByCols, formula.Name);
                }
                return new ExecutionResult(formula.Name, false, 0, 0, "Could not parse group formula expression");
            }

            case FormulaLevel.Table:
            {
                var aggMatch = Regex.Match(formula.Expression, @"(\w+)\s*\(\s*(\w+)\s*\)", RegexOptions.IgnoreCase);
                if (aggMatch.Success)
                {
                    var aggFunc = aggMatch.Groups[1].Value;
                    var sourceCol = aggMatch.Groups[2].Value;
                    return _tableExecutor.Execute(formula, data, aggFunc, sourceCol, formula.Name);
                }
                return new ExecutionResult(formula.Name, false, 0, 0, "Could not parse table formula expression");
            }

            default:
                return new ExecutionResult(formula.Name, false, 0, 0, $"Unknown formula level: {formula.Level}");
        }
    }
}
