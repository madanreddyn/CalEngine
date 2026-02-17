using CalEngine.Domain.Enums;

namespace CalEngine.Domain.Entities.Form6765;

public class Form6765Field
{
    public string FieldId { get; set; } = string.Empty;
    public string LineNumber { get; set; } = string.Empty;
    public Form6765Section Section { get; set; }
    public FieldDataType DataType { get; set; } = FieldDataType.String;
    public bool Required { get; set; }
    public string Description { get; set; } = string.Empty;
    public string IrsInstructions { get; set; } = string.Empty;
}
