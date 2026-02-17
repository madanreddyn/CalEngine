using CalEngine.Domain.Enums;

namespace CalEngine.Domain.Entities.Form6765;

public class FieldMapping
{
    public string MappingId { get; set; } = Guid.NewGuid().ToString();
    public string FieldId { get; set; } = string.Empty;
    public JobDataSource SourceType { get; set; } = JobDataSource.Output;
    public string? SheetName { get; set; }
    public string? ColumnName { get; set; }
    public int? RowIndex { get; set; }
    public string? MetadataKeyPath { get; set; }
    public string? Transformation { get; set; }
    public string? FormatString { get; set; }
    public string? DefaultValue { get; set; }
    public string? Condition { get; set; }
    public string? Notes { get; set; }
}
