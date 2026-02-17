using System.Collections.Concurrent;
using System.Text.Json;
using DuckDB.NET.Data;
using CalEngine.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace CalEngine.Infrastructure.Storage;

/// <summary>
/// DuckDB-based persistent storage layer matching Python's datastore.py.
/// Provides OLAP SQL analytics, Parquet I/O, indexing, and transactions.
/// </summary>
public class DuckDbDataStore : IDataStore
{
    private readonly string _dbPath;
    private readonly ILogger<DuckDbDataStore> _logger;
    private DuckDBConnection? _conn;
    private readonly ConcurrentDictionary<string, TableSchemaDefinition> _schemas = new();

    public DuckDbDataStore(string? dbPath, ILogger<DuckDbDataStore> logger)
    {
        _dbPath = dbPath ?? ":memory:";
        _logger = logger;
    }

    private DuckDBConnection Connection
    {
        get
        {
            if (_conn is null)
            {
                _conn = new DuckDBConnection($"DataSource={_dbPath}");
                _conn.Open();
                InitializeDb();
            }
            return _conn;
        }
    }

    private void InitializeDb()
    {
        ExecuteNonQuery("""
            CREATE TABLE IF NOT EXISTS _calengine_schemas (
                table_id VARCHAR PRIMARY KEY,
                schema_json VARCHAR NOT NULL,
                created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
                updated_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP
            )
        """);

        ExecuteNonQuery("""
            CREATE TABLE IF NOT EXISTS _calengine_formulas (
                table_id VARCHAR PRIMARY KEY,
                formula_json VARCHAR NOT NULL,
                version INTEGER DEFAULT 1,
                updated_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP
            )
        """);
    }

    // ══════════════════════════════════════════════════════════════════════
    // Schema Management
    // ══════════════════════════════════════════════════════════════════════

    public void CreateTable(TableSchemaDefinition schema)
    {
        var columnsSql = schema.Columns.Select(col =>
        {
            var def = $"\"{col.Name}\" {ToDuckDbType(col.Type)}";
            if (!col.Nullable) def += " NOT NULL";
            if (col.Default is not null) def += $" DEFAULT {FormatDefault(col.Default, col.Type)}";
            return def;
        });

        ExecuteNonQuery($"""
            CREATE TABLE IF NOT EXISTS "{schema.Id}" (
                {string.Join(", ", columnsSql)}
            )
        """);

        // Create indexes for indexed columns
        foreach (var col in schema.Columns.Where(c => c.Indexed))
        {
            var indexName = $"idx_{schema.Id}_{col.Name}";
            try
            {
                ExecuteNonQuery($"CREATE INDEX IF NOT EXISTS \"{indexName}\" ON \"{schema.Id}\" (\"{col.Name}\")");
            }
            catch (Exception ex)
            {
                _logger.LogWarning("Could not create index {IndexName}: {Error}", indexName, ex.Message);
            }
        }

        // Save schema metadata
        var schemaJson = JsonSerializer.Serialize(schema);
        ExecuteNonQuery(
            "INSERT OR REPLACE INTO _calengine_schemas (table_id, schema_json, updated_at) VALUES ($1, $2, CURRENT_TIMESTAMP)",
            schema.Id, schemaJson);

        _schemas[schema.Id] = schema;
        _logger.LogInformation("Created table {TableName} (id={TableId})", schema.Name, schema.Id);
    }

    public bool DropTable(string tableId)
    {
        try
        {
            ExecuteNonQuery($"DROP TABLE IF EXISTS \"{tableId}\"");
            ExecuteNonQuery("DELETE FROM _calengine_schemas WHERE table_id = $1", tableId);
            ExecuteNonQuery("DELETE FROM _calengine_formulas WHERE table_id = $1", tableId);
            _schemas.TryRemove(tableId, out _);
            _logger.LogInformation("Dropped table {TableId}", tableId);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to drop table {TableId}", tableId);
            return false;
        }
    }

    public TableSchemaDefinition? GetSchema(string tableId)
    {
        if (_schemas.TryGetValue(tableId, out var cached))
            return cached;

        using var cmd = Connection.CreateCommand();
        cmd.CommandText = "SELECT schema_json FROM _calengine_schemas WHERE table_id = $1";
        cmd.Parameters.Add(new DuckDBParameter { Value = tableId });

        var result = cmd.ExecuteScalar();
        if (result is string json)
        {
            var schema = JsonSerializer.Deserialize<TableSchemaDefinition>(json);
            if (schema is not null)
            {
                _schemas[tableId] = schema;
                return schema;
            }
        }
        return null;
    }

    public List<TableSchemaDefinition> ListTables()
    {
        var tables = new List<TableSchemaDefinition>();
        using var cmd = Connection.CreateCommand();
        cmd.CommandText = "SELECT schema_json FROM _calengine_schemas";
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var json = reader.GetString(0);
            var schema = JsonSerializer.Deserialize<TableSchemaDefinition>(json);
            if (schema is not null) tables.Add(schema);
        }
        return tables;
    }

    // ══════════════════════════════════════════════════════════════════════
    // Data Operations
    // ══════════════════════════════════════════════════════════════════════

    public int Insert(string tableId, List<Dictionary<string, object?>> rows)
    {
        if (rows.Count == 0) return 0;

        var columns = rows[0].Keys.ToList();
        var colList = string.Join(", ", columns.Select(c => $"\"{c}\""));
        var paramPlaceholders = string.Join(", ", Enumerable.Range(1, columns.Count).Select(i => $"${i}"));

        using var appender = Connection.CreateCommand();
        foreach (var row in rows)
        {
            appender.CommandText = $"INSERT INTO \"{tableId}\" ({colList}) VALUES ({paramPlaceholders})";
            appender.Parameters.Clear();
            foreach (var col in columns)
            {
                var val = row.GetValueOrDefault(col);
                appender.Parameters.Add(new DuckDBParameter { Value = val ?? DBNull.Value });
            }
            appender.ExecuteNonQuery();
        }

        _logger.LogDebug("Inserted {RowCount} rows into {TableId}", rows.Count, tableId);
        return rows.Count;
    }

    public int Upsert(string tableId, List<Dictionary<string, object?>> rows, List<string> keyColumns)
    {
        if (rows.Count == 0) return 0;

        // DuckDB approach: DELETE matching keys, then INSERT
        foreach (var row in rows)
        {
            var keyConditions = keyColumns.Select(k =>
            {
                var val = row.GetValueOrDefault(k);
                return val is null
                    ? $"\"{k}\" IS NULL"
                    : $"\"{k}\" = {FormatValue(val)}";
            });

            ExecuteNonQuery($"DELETE FROM \"{tableId}\" WHERE {string.Join(" AND ", keyConditions)}");
        }

        return Insert(tableId, rows);
    }

    public int Delete(string tableId, string? where = null)
    {
        var sql = where is not null
            ? $"DELETE FROM \"{tableId}\" WHERE {where}"
            : $"DELETE FROM \"{tableId}\"";
        ExecuteNonQuery(sql);
        return -1; // DuckDB doesn't return affected rows directly
    }

    public void Truncate(string tableId)
    {
        ExecuteNonQuery($"DELETE FROM \"{tableId}\"");
        _logger.LogInformation("Truncated table {TableId}", tableId);
    }

    // ══════════════════════════════════════════════════════════════════════
    // Query Operations
    // ══════════════════════════════════════════════════════════════════════

    public List<Dictionary<string, object?>> Query(string sql, object[]? parameters = null)
    {
        using var cmd = Connection.CreateCommand();
        cmd.CommandText = sql;
        if (parameters is not null)
        {
            for (int i = 0; i < parameters.Length; i++)
                cmd.Parameters.Add(new DuckDBParameter { Value = parameters[i] ?? DBNull.Value });
        }

        return ReadResults(cmd);
    }

    public List<Dictionary<string, object?>> QueryTable(
        string tableId, List<string>? columns = null,
        string? where = null, string? orderBy = null,
        int? limit = null, int? offset = null)
    {
        var colList = columns is not null
            ? string.Join(", ", columns.Select(c => $"\"{c}\""))
            : "*";

        var sql = $"SELECT {colList} FROM \"{tableId}\"";
        if (where is not null) sql += $" WHERE {where}";
        if (orderBy is not null) sql += $" ORDER BY {orderBy}";
        if (limit.HasValue) sql += $" LIMIT {limit.Value}";
        if (offset.HasValue) sql += $" OFFSET {offset.Value}";

        return Query(sql);
    }

    public int Count(string tableId, string? where = null)
    {
        var sql = $"SELECT COUNT(*) FROM \"{tableId}\"";
        if (where is not null) sql += $" WHERE {where}";

        using var cmd = Connection.CreateCommand();
        cmd.CommandText = sql;
        var result = cmd.ExecuteScalar();
        return Convert.ToInt32(result);
    }

    public List<Dictionary<string, object?>> Aggregate(
        string tableId, Dictionary<string, string> aggregations,
        List<string>? groupBy = null, string? where = null)
    {
        var aggExprs = aggregations.Select(kv =>
            $"{kv.Value}(\"{kv.Key}\") AS \"{kv.Key}_{kv.Value.ToLowerInvariant()}\"");

        string sql;
        if (groupBy is not null && groupBy.Count > 0)
        {
            var groupCols = groupBy.Select(c => $"\"{c}\"").ToList();
            var selectCols = groupCols.Concat(aggExprs);
            sql = $"SELECT {string.Join(", ", selectCols)} FROM \"{tableId}\"";
            if (where is not null) sql += $" WHERE {where}";
            sql += $" GROUP BY {string.Join(", ", groupCols)}";
        }
        else
        {
            sql = $"SELECT {string.Join(", ", aggExprs)} FROM \"{tableId}\"";
            if (where is not null) sql += $" WHERE {where}";
        }

        return Query(sql);
    }

    // ══════════════════════════════════════════════════════════════════════
    // Bulk Operations
    // ══════════════════════════════════════════════════════════════════════

    public int BulkLoadParquet(string tableId, string parquetPath)
    {
        ExecuteNonQuery($"INSERT INTO \"{tableId}\" SELECT * FROM read_parquet('{parquetPath}')");
        var count = Count(tableId);
        _logger.LogInformation("Bulk loaded {Count} rows into {TableId} from {Path}", count, tableId, parquetPath);
        return count;
    }

    public string ExportParquet(string tableId, string outputPath, string? where = null)
    {
        var sql = $"SELECT * FROM \"{tableId}\"";
        if (where is not null) sql += $" WHERE {where}";

        ExecuteNonQuery($"COPY ({sql}) TO '{outputPath}' (FORMAT PARQUET)");
        _logger.LogInformation("Exported table {TableId} to {Path}", tableId, outputPath);
        return outputPath;
    }

    // ══════════════════════════════════════════════════════════════════════
    // Statistics
    // ══════════════════════════════════════════════════════════════════════

    public Dictionary<string, object> GetTableStats(string tableId)
    {
        var schema = GetSchema(tableId);
        if (schema is null)
            return new Dictionary<string, object>();

        var rowCount = Count(tableId);
        var columnStats = new Dictionary<string, object>();

        foreach (var col in schema.Columns)
        {
            if (col.Type is StoreColumnType.Int or StoreColumnType.Float)
            {
                var stats = Query(
                    $"SELECT MIN(\"{col.Name}\"), MAX(\"{col.Name}\"), AVG(\"{col.Name}\"), COUNT(DISTINCT \"{col.Name}\") FROM \"{tableId}\"");
                if (stats.Count > 0)
                {
                    var row = stats[0];
                    var keys = row.Keys.ToList();
                    columnStats[col.Name] = new Dictionary<string, object?>
                    {
                        ["min"] = keys.Count > 0 ? row[keys[0]] : null,
                        ["max"] = keys.Count > 1 ? row[keys[1]] : null,
                        ["avg"] = keys.Count > 2 ? row[keys[2]] : null,
                        ["distinct_count"] = keys.Count > 3 ? row[keys[3]] : null,
                    };
                }
            }
            else
            {
                var result = Query($"SELECT COUNT(DISTINCT \"{col.Name}\") FROM \"{tableId}\"");
                if (result.Count > 0)
                {
                    var val = result[0].Values.FirstOrDefault();
                    columnStats[col.Name] = new Dictionary<string, object?>
                    {
                        ["distinct_count"] = val
                    };
                }
            }
        }

        return new Dictionary<string, object>
        {
            ["table_id"] = tableId,
            ["table_name"] = schema.Name,
            ["row_count"] = rowCount,
            ["column_count"] = schema.Columns.Count,
            ["column_stats"] = columnStats,
        };
    }

    // ══════════════════════════════════════════════════════════════════════
    // Transaction Support
    // ══════════════════════════════════════════════════════════════════════

    public void BeginTransaction() => ExecuteNonQuery("BEGIN TRANSACTION");
    public void Commit() => ExecuteNonQuery("COMMIT");
    public void Rollback() => ExecuteNonQuery("ROLLBACK");

    // ══════════════════════════════════════════════════════════════════════
    // IDisposable
    // ══════════════════════════════════════════════════════════════════════

    public void Dispose()
    {
        if (_conn is not null)
        {
            _conn.Close();
            _conn.Dispose();
            _conn = null;
        }
    }

    // ══════════════════════════════════════════════════════════════════════
    // Helpers
    // ══════════════════════════════════════════════════════════════════════

    private void ExecuteNonQuery(string sql, params object[] parameters)
    {
        using var cmd = Connection.CreateCommand();
        cmd.CommandText = sql;
        for (int i = 0; i < parameters.Length; i++)
            cmd.Parameters.Add(new DuckDBParameter { Value = parameters[i] ?? DBNull.Value });
        cmd.ExecuteNonQuery();
    }

    private static List<Dictionary<string, object?>> ReadResults(DuckDBCommand cmd)
    {
        var results = new List<Dictionary<string, object?>>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var row = new Dictionary<string, object?>();
            for (int i = 0; i < reader.FieldCount; i++)
            {
                var name = reader.GetName(i);
                row[name] = reader.IsDBNull(i) ? null : reader.GetValue(i);
            }
            results.Add(row);
        }
        return results;
    }

    private static string ToDuckDbType(StoreColumnType type) => type switch
    {
        StoreColumnType.Int => "BIGINT",
        StoreColumnType.Float => "DOUBLE",
        StoreColumnType.String => "VARCHAR",
        StoreColumnType.DateTime => "TIMESTAMP",
        StoreColumnType.Bool => "BOOLEAN",
        _ => "VARCHAR"
    };

    private static string FormatDefault(object value, StoreColumnType type) => type switch
    {
        StoreColumnType.String => $"'{value}'",
        StoreColumnType.Bool => value is true or "true" or "True" ? "TRUE" : "FALSE",
        _ => value.ToString() ?? "NULL"
    };

    private static string FormatValue(object value) => value switch
    {
        string s => $"'{s.Replace("'", "''")}'",
        bool b => b ? "TRUE" : "FALSE",
        DateTime dt => $"'{dt:yyyy-MM-dd HH:mm:ss}'",
        _ => value.ToString() ?? "NULL"
    };
}
