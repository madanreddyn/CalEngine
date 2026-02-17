using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using CalEngine.Domain.Entities;
using CalEngine.Domain.Enums;
using CalEngine.Domain.Interfaces;
using CalEngine.Domain.ValueObjects;

namespace CalEngine.Infrastructure.FormulaEngine;

public class FormulaEngineService : IFormulaEngine
{
    private readonly ConcurrentDictionary<string, TableSchema> _schemas = new();
    private readonly ConcurrentDictionary<string, FormulaSet> _formulaSets = new();
    private readonly ConcurrentDictionary<string, List<Dictionary<string, object?>>> _data = new();
    private readonly DependencyTracker _dependencyTracker = new();
    private readonly RowExecutor _rowExecutor = new();
    private readonly GroupExecutor _groupExecutor = new();
    private readonly TableExecutor _tableExecutor = new();
    private readonly ParallelFormulaExecutor _parallelExecutor;
    private readonly IFormulaParser _parser;

    /// <summary>
    /// Threshold: if a parallel group has more formulas than this, use parallel execution.
    /// </summary>
    private const int ParallelGroupThreshold = 2;

    public FormulaEngineService(IFormulaParser parser)
    {
        _parser = parser;
        _parallelExecutor = new ParallelFormulaExecutor(_rowExecutor, _groupExecutor, _tableExecutor);
    }

    public void RegisterSchema(TableSchema schema)
    {
        _schemas[schema.Id] = schema;
    }

    public TableSchema? GetSchema(string tableId) =>
        _schemas.TryGetValue(tableId, out var schema) ? schema : null;

    public TableSchema? UpdateSchema(string tableId, TableSchema newSchema)
    {
        if (!_schemas.TryGetValue(tableId, out var oldSchema))
            return null;

        var oldColumnMap = oldSchema.Columns.ToDictionary(c => c.Name, StringComparer.OrdinalIgnoreCase);
        var newColumnMap = newSchema.Columns.ToDictionary(c => c.Name, StringComparer.OrdinalIgnoreCase);

        // Migrate existing data if present
        if (_data.TryGetValue(tableId, out var rows) && rows.Count > 0)
        {
            var removedColumns = oldColumnMap.Keys
                .Where(name => !newColumnMap.ContainsKey(name))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var addedColumns = newSchema.Columns
                .Where(c => !oldColumnMap.ContainsKey(c.Name))
                .ToList();

            var typeChangedColumns = newSchema.Columns
                .Where(c => oldColumnMap.TryGetValue(c.Name, out var old) && old.Type != c.Type)
                .ToList();

            foreach (var row in rows)
            {
                // Remove dropped columns
                foreach (var removed in removedColumns)
                    row.Remove(removed);

                // Add new columns with defaults
                foreach (var added in addedColumns)
                {
                    if (!row.ContainsKey(added.Name))
                    {
                        row[added.Name] = added.Default ?? GetColumnDefault(added.Type);
                    }
                }

                // Convert types for changed columns
                foreach (var changed in typeChangedColumns)
                {
                    if (row.TryGetValue(changed.Name, out var value) && value is not null)
                    {
                        row[changed.Name] = ConvertValue(value, changed.Type);
                    }
                }
            }
        }

        newSchema.UpdatedAt = DateTime.UtcNow;
        _schemas[tableId] = newSchema;
        return newSchema;
    }

    private static object? GetColumnDefault(ColumnType type) => type switch
    {
        ColumnType.Int => 0,
        ColumnType.Float => 0.0,
        ColumnType.String => "",
        ColumnType.Bool => false,
        ColumnType.DateTime => null,
        _ => null
    };

    private static object? ConvertValue(object value, ColumnType targetType)
    {
        try
        {
            return targetType switch
            {
                ColumnType.Int => Convert.ToInt64(value),
                ColumnType.Float => Convert.ToDouble(value),
                ColumnType.String => Convert.ToString(value),
                ColumnType.Bool => Convert.ToBoolean(value),
                ColumnType.DateTime => Convert.ToDateTime(value),
                _ => value
            };
        }
        catch
        {
            return GetColumnDefault(targetType);
        }
    }

    public void RegisterFormulas(string tableId, FormulaSet formulaSet)
    {
        _formulaSets[tableId] = formulaSet;
        _dependencyTracker.Clear();

        // Register dependencies with formula level for execution planning
        foreach (var formula in formulaSet.GetEnabledFormulas())
        {
            _dependencyTracker.AddFormulaDependencies(formula.Name, formula.Dependencies, formula.Level);
        }
    }

    public void IngestData(string tableId, List<Dictionary<string, object?>> rows)
    {
        _data[tableId] = rows;
    }

    public List<ExecutionResult> Calculate(string tableId, bool useCache = true)
    {
        if (!_formulaSets.TryGetValue(tableId, out var formulaSet))
            return new List<ExecutionResult> { new("none", false, 0, 0, "No formulas registered") };

        if (!_data.TryGetValue(tableId, out var data))
            return new List<ExecutionResult> { new("none", false, 0, 0, "No data ingested") };

        // Get execution plan from dependency tracker (topological order + parallel groups)
        var plan = _dependencyTracker.GetExecutionPlan();

        // If the plan has parallel groups with multiple formulas, use the parallel executor
        bool useParallel = plan.ParallelGroups.Any(g => g.Count >= ParallelGroupThreshold);
        if (useParallel)
        {
            return _parallelExecutor.ExecuteWithPlan(plan, formulaSet, data);
        }

        // Otherwise use topological order with sequential execution
        return ExecuteInTopologicalOrder(plan, formulaSet, data);
    }

    /// <summary>
    /// Execute formulas in topological order determined by the dependency tracker.
    /// This ensures that each formula's dependencies are computed before it runs.
    /// </summary>
    private List<ExecutionResult> ExecuteInTopologicalOrder(
        ExecutionPlan plan,
        FormulaSet formulaSet,
        List<Dictionary<string, object?>> data)
    {
        var results = new List<ExecutionResult>();
        var formulaLookup = formulaSet.GetEnabledFormulas()
            .ToDictionary(f => f.Name, StringComparer.OrdinalIgnoreCase);

        foreach (var formulaName in plan.ExecutionOrder)
        {
            if (!formulaLookup.TryGetValue(formulaName, out var formula))
                continue;

            var result = ExecuteFormula(formula, data);
            results.Add(result);
        }

        // Execute any formulas not in the dependency graph (no dependencies registered)
        var executedNames = new HashSet<string>(plan.ExecutionOrder, StringComparer.OrdinalIgnoreCase);
        foreach (var formula in formulaSet.GetEnabledFormulas())
        {
            if (!executedNames.Contains(formula.Name))
            {
                var result = ExecuteFormula(formula, data);
                results.Add(result);
            }
        }

        return results;
    }

    /// <summary>
    /// Execute a single formula based on its level.
    /// </summary>
    private ExecutionResult ExecuteFormula(Formula formula, List<Dictionary<string, object?>> data)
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

    public List<Dictionary<string, object?>> GetResults(string tableId) =>
        _data.TryGetValue(tableId, out var data) ? data : new();

    public void ClearTable(string tableId)
    {
        _data.TryRemove(tableId, out _);
        _formulaSets.TryRemove(tableId, out _);
        _schemas.TryRemove(tableId, out _);
    }
}
