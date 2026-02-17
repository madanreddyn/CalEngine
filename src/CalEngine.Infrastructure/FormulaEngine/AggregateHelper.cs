namespace CalEngine.Infrastructure.FormulaEngine;

/// <summary>
/// Shared aggregate computation functions used by GroupExecutor and TableExecutor.
/// Supports SUM, AVG/MEAN, COUNT, MIN, MAX, FIRST, LAST, STD, VAR, and MEDIAN.
/// </summary>
internal static class AggregateHelper
{
    /// <summary>
    /// Compute the named aggregate function over a list of values.
    /// </summary>
    public static double Compute(string aggregateFunction, List<double> values)
    {
        return aggregateFunction.ToUpperInvariant() switch
        {
            "SUM" => values.Sum(),
            "AVG" or "MEAN" => values.Count > 0 ? values.Average() : 0,
            "COUNT" => values.Count,
            "MIN" => values.Count > 0 ? values.Min() : 0,
            "MAX" => values.Count > 0 ? values.Max() : 0,
            "FIRST" => values.Count > 0 ? values[0] : 0,
            "LAST" => values.Count > 0 ? values[^1] : 0,
            "STD" or "STDEV" => StandardDeviation(values),
            "VAR" or "VARIANCE" => Variance(values),
            "MEDIAN" => Median(values),
            _ => throw new ArgumentException($"Unsupported aggregate function: {aggregateFunction}")
        };
    }

    /// <summary>
    /// Compute the named aggregate over a span of doubles (vectorized path).
    /// </summary>
    public static double Compute(string aggregateFunction, ReadOnlySpan<double> values)
    {
        if (values.Length == 0)
            return 0;

        return aggregateFunction.ToUpperInvariant() switch
        {
            "SUM" => SpanSum(values),
            "AVG" or "MEAN" => SpanSum(values) / values.Length,
            "COUNT" => values.Length,
            "MIN" => SpanMin(values),
            "MAX" => SpanMax(values),
            "FIRST" => values[0],
            "LAST" => values[^1],
            "STD" or "STDEV" => SpanStd(values),
            "VAR" or "VARIANCE" => SpanVar(values),
            "MEDIAN" => SpanMedian(values),
            _ => throw new ArgumentException($"Unsupported aggregate function: {aggregateFunction}")
        };
    }

    /// <summary>Sample standard deviation (n-1 denominator).</summary>
    public static double StandardDeviation(List<double> values)
    {
        if (values.Count <= 1) return 0;
        return Math.Sqrt(Variance(values));
    }

    /// <summary>Sample variance (n-1 denominator).</summary>
    public static double Variance(List<double> values)
    {
        if (values.Count <= 1) return 0;
        var mean = values.Average();
        var sumSqDiff = 0.0;
        foreach (var v in values)
            sumSqDiff += (v - mean) * (v - mean);
        return sumSqDiff / (values.Count - 1);
    }

    /// <summary>Median of a list (average of two middle values for even counts).</summary>
    public static double Median(List<double> values)
    {
        if (values.Count == 0) return 0;
        var sorted = values.OrderBy(v => v).ToList();
        int mid = sorted.Count / 2;
        return sorted.Count % 2 == 0
            ? (sorted[mid - 1] + sorted[mid]) / 2.0
            : sorted[mid];
    }

    // ── Span-based helpers for vectorized path ──

    private static double SpanSum(ReadOnlySpan<double> values)
    {
        double sum = 0;
        foreach (var v in values) sum += v;
        return sum;
    }

    private static double SpanMin(ReadOnlySpan<double> values)
    {
        double min = values[0];
        for (int i = 1; i < values.Length; i++)
            if (values[i] < min) min = values[i];
        return min;
    }

    private static double SpanMax(ReadOnlySpan<double> values)
    {
        double max = values[0];
        for (int i = 1; i < values.Length; i++)
            if (values[i] > max) max = values[i];
        return max;
    }

    private static double SpanVar(ReadOnlySpan<double> values)
    {
        if (values.Length <= 1) return 0;
        var mean = SpanSum(values) / values.Length;
        double sumSqDiff = 0;
        foreach (var v in values)
            sumSqDiff += (v - mean) * (v - mean);
        return sumSqDiff / (values.Length - 1);
    }

    private static double SpanStd(ReadOnlySpan<double> values)
    {
        return Math.Sqrt(SpanVar(values));
    }

    private static double SpanMedian(ReadOnlySpan<double> values)
    {
        var arr = values.ToArray();
        Array.Sort(arr);
        int mid = arr.Length / 2;
        return arr.Length % 2 == 0
            ? (arr[mid - 1] + arr[mid]) / 2.0
            : arr[mid];
    }
}
