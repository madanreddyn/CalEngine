namespace CalEngine.Infrastructure.Filters;

public enum FilterOperator
{
    Eq, Ne, Gt, Ge, Lt, Le, In, Contains, StartsWith, EndsWith, Between, IsNull, NotNull
}

public record FilterCondition(string Field, FilterOperator Operator, object? Value);

public record FilterGroup(List<FilterCondition> Conditions, string LogicalOperator = "and");

public class ODataFilterParser
{
    private static readonly Dictionary<string, FilterOperator> OperatorMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["eq"] = FilterOperator.Eq, ["ne"] = FilterOperator.Ne,
        ["gt"] = FilterOperator.Gt, ["ge"] = FilterOperator.Ge,
        ["lt"] = FilterOperator.Lt, ["le"] = FilterOperator.Le,
        ["in"] = FilterOperator.In, ["contains"] = FilterOperator.Contains,
        ["startswith"] = FilterOperator.StartsWith, ["endswith"] = FilterOperator.EndsWith,
        ["between"] = FilterOperator.Between, ["isnull"] = FilterOperator.IsNull, ["notnull"] = FilterOperator.NotNull
    };

    public List<FilterGroup> Parse(string filterString)
    {
        if (string.IsNullOrWhiteSpace(filterString)) return new();

        // Check for OData style (has 'and'/'or' keywords between conditions)
        if (filterString.Contains(" and ", StringComparison.OrdinalIgnoreCase) ||
            filterString.Contains(" or ", StringComparison.OrdinalIgnoreCase) ||
            filterString.Contains(" eq ", StringComparison.OrdinalIgnoreCase) ||
            filterString.Contains(" gt ", StringComparison.OrdinalIgnoreCase))
            return ParseOData(filterString);

        // Simple format: field:op:value,field:op:value
        return ParseSimple(filterString);
    }

    private List<FilterGroup> ParseOData(string filter)
    {
        var groups = new List<FilterGroup>();

        // Split by 'or' first for separate groups
        var orParts = System.Text.RegularExpressions.Regex.Split(filter, @"\s+or\s+", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        foreach (var orPart in orParts)
        {
            // Split by 'and' within each group
            var andParts = System.Text.RegularExpressions.Regex.Split(orPart.Trim(), @"\s+and\s+", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            var conditions = new List<FilterCondition>();
            foreach (var part in andParts)
            {
                var condition = ParseSingleOData(part.Trim());
                if (condition is not null) conditions.Add(condition);
            }
            if (conditions.Count > 0) groups.Add(new FilterGroup(conditions));
        }
        return groups;
    }

    private FilterCondition? ParseSingleOData(string expr)
    {
        // Function style: contains(field, 'value')
        var funcMatch = System.Text.RegularExpressions.Regex.Match(expr, @"(\w+)\s*\(\s*(\w+)\s*,\s*'([^']*)'\s*\)");
        if (funcMatch.Success)
        {
            var func = funcMatch.Groups[1].Value.ToLower();
            var field = funcMatch.Groups[2].Value;
            var value = funcMatch.Groups[3].Value;
            if (OperatorMap.TryGetValue(func, out var op))
                return new FilterCondition(field, op, value);
        }

        // Standard: field op value
        var parts = expr.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 2)
        {
            var field = parts[0];
            var opStr = parts[1];
            if (OperatorMap.TryGetValue(opStr, out var op))
            {
                if (op is FilterOperator.IsNull or FilterOperator.NotNull)
                    return new FilterCondition(field, op, null);
                if (parts.Length >= 3)
                    return new FilterCondition(field, op, ParseValue(parts[2]));
            }
        }
        return null;
    }

    private List<FilterGroup> ParseSimple(string filter)
    {
        var conditions = new List<FilterCondition>();
        foreach (var part in filter.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var segments = part.Trim().Split(':', 3);
            if (segments.Length >= 2)
            {
                var field = segments[0].Trim();
                var opStr = segments[1].Trim();
                if (OperatorMap.TryGetValue(opStr, out var op))
                {
                    var value = segments.Length > 2 ? ParseValue(segments[2].Trim()) : null;
                    conditions.Add(new FilterCondition(field, op, value));
                }
            }
        }
        return conditions.Count > 0 ? new() { new FilterGroup(conditions) } : new();
    }

    public static object? ParseValue(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return null;
        raw = raw.Trim();
        if (raw.Equals("null", StringComparison.OrdinalIgnoreCase)) return null;
        if (raw.Equals("true", StringComparison.OrdinalIgnoreCase)) return true;
        if (raw.Equals("false", StringComparison.OrdinalIgnoreCase)) return false;
        if ((raw.StartsWith('\'') && raw.EndsWith('\'')) || (raw.StartsWith('"') && raw.EndsWith('"')))
            return raw[1..^1];
        if (int.TryParse(raw, out var i)) return i;
        if (decimal.TryParse(raw, out var d)) return d;
        return raw;
    }

    public string ToSql(List<FilterGroup> groups)
    {
        if (groups.Count == 0) return "1=1";
        var groupSqls = groups.Select(g =>
        {
            var conditions = g.Conditions.Select(c => c.Operator switch
            {
                FilterOperator.Eq => $"{c.Field} = {SqlValue(c.Value)}",
                FilterOperator.Ne => $"{c.Field} <> {SqlValue(c.Value)}",
                FilterOperator.Gt => $"{c.Field} > {SqlValue(c.Value)}",
                FilterOperator.Ge => $"{c.Field} >= {SqlValue(c.Value)}",
                FilterOperator.Lt => $"{c.Field} < {SqlValue(c.Value)}",
                FilterOperator.Le => $"{c.Field} <= {SqlValue(c.Value)}",
                FilterOperator.Contains => $"{c.Field} LIKE '%{c.Value}%'",
                FilterOperator.StartsWith => $"{c.Field} LIKE '{c.Value}%'",
                FilterOperator.EndsWith => $"{c.Field} LIKE '%{c.Value}'",
                FilterOperator.IsNull => $"{c.Field} IS NULL",
                FilterOperator.NotNull => $"{c.Field} IS NOT NULL",
                _ => "1=1"
            });
            return $"({string.Join(" AND ", conditions)})";
        });
        return string.Join(" OR ", groupSqls);
    }

    private static string SqlValue(object? value) => value switch
    {
        null => "NULL",
        string s => $"'{s.Replace("'", "''")}'",
        bool b => b ? "1" : "0",
        _ => value.ToString() ?? "NULL"
    };
}
