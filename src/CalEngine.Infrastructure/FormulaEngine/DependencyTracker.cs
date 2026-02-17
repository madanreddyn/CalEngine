using CalEngine.Domain.Enums;
using QuikGraph;
using QuikGraph.Algorithms;

namespace CalEngine.Infrastructure.FormulaEngine;

/// <summary>
/// Tracks formula dependencies using a directed acyclic graph (DAG).
/// Provides topological ordering, dirty flag propagation, and parallel execution planning.
/// </summary>
public class DependencyTracker
{
    private readonly AdjacencyGraph<string, Edge<string>> _graph = new();
    private readonly HashSet<string> _dirtyNodes = new();
    private readonly Dictionary<string, FormulaLevel> _nodeLevels = new();

    public void AddDependency(string dependent, string dependency)
    {
        if (!_graph.ContainsVertex(dependent))
            _graph.AddVertex(dependent);
        if (!_graph.ContainsVertex(dependency))
            _graph.AddVertex(dependency);

        _graph.AddEdge(new Edge<string>(dependency, dependent));
    }

    public void AddFormulaDependencies(string formulaName, IEnumerable<string> dependencies, FormulaLevel level = FormulaLevel.Row)
    {
        _nodeLevels[formulaName] = level;
        foreach (var dep in dependencies)
            AddDependency(formulaName, dep);
    }

    /// <summary>
    /// Get topologically sorted execution order for all formulas.
    /// </summary>
    public List<string> GetExecutionOrder()
    {
        try
        {
            var sorted = _graph.TopologicalSort().ToList();
            return sorted;
        }
        catch (NonAcyclicGraphException)
        {
            throw new InvalidOperationException("Circular dependency detected in formulas");
        }
    }

    /// <summary>
    /// Get execution order filtering to only dirty nodes.
    /// </summary>
    public List<string> GetDirtyExecutionOrder()
    {
        if (_dirtyNodes.Count == 0)
            return GetExecutionOrder();

        var fullOrder = GetExecutionOrder();
        return fullOrder.Where(n => _dirtyNodes.Contains(n)).ToList();
    }

    /// <summary>
    /// Generate an optimized execution plan with parallel groups.
    /// Formulas at the same DAG level with no inter-dependencies can execute in parallel.
    /// </summary>
    public ExecutionPlan GetExecutionPlan()
    {
        var executionOrder = _dirtyNodes.Count > 0
            ? GetDirtyExecutionOrder()
            : GetExecutionOrder();

        if (executionOrder.Count == 0)
        {
            return new ExecutionPlan
            {
                ExecutionOrder = new List<string>(),
                ParallelGroups = new List<List<string>>(),
                DirtyNodes = _dirtyNodes.ToHashSet(),
                LevelOrder = new Dictionary<FormulaLevel, List<string>>
                {
                    [FormulaLevel.Row] = new(),
                    [FormulaLevel.Group] = new(),
                    [FormulaLevel.Table] = new(),
                }
            };
        }

        // Compute DAG levels using longest path from sources
        var fullOrder = GetExecutionOrder();
        var levels = new Dictionary<string, int>();

        foreach (var node in fullOrder)
        {
            var predecessors = GetPredecessors(node);
            if (predecessors.Count == 0)
            {
                levels[node] = 0;
            }
            else
            {
                levels[node] = predecessors.Max(p => levels.GetValueOrDefault(p, 0)) + 1;
            }
        }

        // Build parallel groups by DAG level
        int maxLevel = levels.Values.DefaultIfEmpty(0).Max();
        var parallelGroups = new List<List<string>>();
        for (int level = 0; level <= maxLevel; level++)
        {
            var group = executionOrder.Where(n => levels.GetValueOrDefault(n, 0) == level).ToList();
            if (group.Count > 0)
                parallelGroups.Add(group);
        }

        // Organize by formula level
        var levelOrder = new Dictionary<FormulaLevel, List<string>>
        {
            [FormulaLevel.Row] = new(),
            [FormulaLevel.Group] = new(),
            [FormulaLevel.Table] = new(),
        };

        foreach (var name in executionOrder)
        {
            if (_nodeLevels.TryGetValue(name, out var formulaLevel))
                levelOrder[formulaLevel].Add(name);
        }

        return new ExecutionPlan
        {
            ExecutionOrder = executionOrder,
            ParallelGroups = parallelGroups,
            DirtyNodes = _dirtyNodes.ToHashSet(),
            LevelOrder = levelOrder
        };
    }

    public void MarkDirty(string node)
    {
        _dirtyNodes.Add(node);
        PropagateDirty(node);
    }

    public bool IsDirty(string node) => _dirtyNodes.Contains(node);

    public void ClearDirty() => _dirtyNodes.Clear();

    public void ClearDirty(string node) => _dirtyNodes.Remove(node);

    public bool HasCycles()
    {
        try
        {
            _graph.TopologicalSort();
            return false;
        }
        catch (NonAcyclicGraphException)
        {
            return true;
        }
    }

    public void Clear()
    {
        _graph.Clear();
        _dirtyNodes.Clear();
        _nodeLevels.Clear();
    }

    /// <summary>
    /// Get all immediate predecessor nodes (dependencies) of a given node.
    /// </summary>
    public List<string> GetPredecessors(string node)
    {
        if (!_graph.ContainsVertex(node))
            return new List<string>();

        // In our graph, edges go from dependency -> dependent.
        // So predecessors of 'node' are sources of edges targeting 'node'.
        var predecessors = new List<string>();
        foreach (var vertex in _graph.Vertices)
        {
            if (_graph.TryGetOutEdges(vertex, out var edges))
            {
                if (edges.Any(e => e.Target == node))
                    predecessors.Add(vertex);
            }
        }
        return predecessors;
    }

    /// <summary>
    /// Get all immediate successors (dependents) of a given node.
    /// </summary>
    public List<string> GetSuccessors(string node)
    {
        if (!_graph.ContainsVertex(node) || !_graph.TryGetOutEdges(node, out var edges))
            return new List<string>();
        return edges.Select(e => e.Target).ToList();
    }

    /// <summary>
    /// Get all transitive dependents of a node.
    /// </summary>
    public HashSet<string> GetAllDependents(string node)
    {
        var result = new HashSet<string>();
        CollectDependents(node, result);
        return result;
    }

    private void CollectDependents(string node, HashSet<string> visited)
    {
        if (!_graph.ContainsVertex(node) || !_graph.TryGetOutEdges(node, out var edges))
            return;

        foreach (var edge in edges)
        {
            if (visited.Add(edge.Target))
                CollectDependents(edge.Target, visited);
        }
    }

    private void PropagateDirty(string node)
    {
        if (!_graph.ContainsVertex(node)) return;

        if (_graph.TryGetOutEdges(node, out var edges))
        {
            foreach (var edge in edges)
            {
                if (_dirtyNodes.Add(edge.Target))
                    PropagateDirty(edge.Target);
            }
        }
    }
}

/// <summary>
/// Execution plan with topological order and parallel groups.
/// </summary>
public class ExecutionPlan
{
    /// <summary>Topologically sorted formula names.</summary>
    public List<string> ExecutionOrder { get; init; } = new();

    /// <summary>Groups of formulas that can execute in parallel (same DAG level).</summary>
    public List<List<string>> ParallelGroups { get; init; } = new();

    /// <summary>Set of currently dirty nodes.</summary>
    public HashSet<string> DirtyNodes { get; init; } = new();

    /// <summary>Formulas organized by FormulaLevel.</summary>
    public Dictionary<FormulaLevel, List<string>> LevelOrder { get; init; } = new();
}
