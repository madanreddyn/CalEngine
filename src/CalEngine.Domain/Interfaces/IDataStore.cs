namespace CalEngine.Domain.Interfaces;

/// <summary>
/// Persistent analytics storage layer interface (matches Python DuckDB datastore).
/// </summary>
public interface IDataStore : IDisposable
{
    // ── Schema Management ────────────────────────────────────────────────
    void CreateTable(TableSchemaDefinition schema);
    bool DropTable(string tableId);
    TableSchemaDefinition? GetSchema(string tableId);
    List<TableSchemaDefinition> ListTables();

    // ── Data Operations ──────────────────────────────────────────────────
    int Insert(string tableId, List<Dictionary<string, object?>> rows);
    int Upsert(string tableId, List<Dictionary<string, object?>> rows, List<string> keyColumns);
    int Delete(string tableId, string? where = null);
    void Truncate(string tableId);

    // ── Query Operations ─────────────────────────────────────────────────
    List<Dictionary<string, object?>> Query(string sql, object[]? parameters = null);
    List<Dictionary<string, object?>> QueryTable(string tableId, List<string>? columns = null,
        string? where = null, string? orderBy = null, int? limit = null, int? offset = null);
    int Count(string tableId, string? where = null);
    List<Dictionary<string, object?>> Aggregate(string tableId, Dictionary<string, string> aggregations,
        List<string>? groupBy = null, string? where = null);

    // ── Bulk Operations ──────────────────────────────────────────────────
    int BulkLoadParquet(string tableId, string parquetPath);
    string ExportParquet(string tableId, string outputPath, string? where = null);

    // ── Statistics ────────────────────────────────────────────────────────
    Dictionary<string, object> GetTableStats(string tableId);

    // ── Transaction Support ──────────────────────────────────────────────
    void BeginTransaction();
    void Commit();
    void Rollback();
}

/// <summary>
/// Supported column data types for the data store.
/// </summary>
public enum StoreColumnType
{
    Int,
    Float,
    String,
    DateTime,
    Bool
}

/// <summary>
/// Column definition for a data store table.
/// </summary>
public class StoreColumn
{
    public string Name { get; set; } = string.Empty;
    public StoreColumnType Type { get; set; } = StoreColumnType.String;
    public bool Indexed { get; set; }
    public bool Nullable { get; set; } = true;
    public object? Default { get; set; }
    public string? Description { get; set; }
}

/// <summary>
/// Complete table schema definition for the data store.
/// </summary>
public class TableSchemaDefinition
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public List<StoreColumn> Columns { get; set; } = new();
    public string? Description { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Dictionary<string, object> Metadata { get; set; } = new();
}
