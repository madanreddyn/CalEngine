using CalEngine.Domain.Entities;
using CalEngine.Domain.ValueObjects;

namespace CalEngine.Domain.Interfaces;

public interface IFormulaEngine
{
    void RegisterSchema(TableSchema schema);
    TableSchema? GetSchema(string tableId);
    TableSchema? UpdateSchema(string tableId, TableSchema newSchema);
    void RegisterFormulas(string tableId, FormulaSet formulaSet);
    void IngestData(string tableId, List<Dictionary<string, object?>> rows);
    List<ExecutionResult> Calculate(string tableId, bool useCache = true);
    List<Dictionary<string, object?>> GetResults(string tableId);
    void ClearTable(string tableId);
}
