using CalEngine.Domain.Enums;

namespace CalEngine.Domain.Entities.Form6765;

public class Form6765MappingConfig
{
    public string ConfigId { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Version { get; set; } = "1.0";
    public string? ModelId { get; set; }
    public bool IsDefault { get; set; }
    public bool IsActive { get; set; } = true;
    public List<string> Tags { get; set; } = new();
    public List<FieldMapping> Mappings { get; set; } = new();
    public string? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public FieldMapping? GetMappingForField(string fieldId) =>
        Mappings.FirstOrDefault(m => m.FieldId.Equals(fieldId, StringComparison.OrdinalIgnoreCase));

    public List<FieldMapping> GetMappingsBySection(Form6765Section section, List<Form6765Field> fieldDefs) =>
        fieldDefs.Where(f => f.Section == section)
                 .Select(f => Mappings.FirstOrDefault(m => m.FieldId == f.FieldId))
                 .Where(m => m is not null)
                 .Cast<FieldMapping>()
                 .ToList();
}
