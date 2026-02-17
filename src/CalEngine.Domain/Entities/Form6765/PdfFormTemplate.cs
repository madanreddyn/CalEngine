namespace CalEngine.Domain.Entities.Form6765;

/// <summary>
/// Represents an uploaded PDF form template with its extracted fillable fields.
/// </summary>
public class PdfFormTemplate
{
    public string TemplateId { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = string.Empty;
    public string? ModelId { get; set; }
    public byte[] PdfContent { get; set; } = Array.Empty<byte>();
    public List<PdfFormField> Fields { get; set; } = new();
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Represents a single fillable field extracted from a PDF form.
/// </summary>
public class PdfFormField
{
    public string PdfFieldName { get; set; } = string.Empty;
    public string FieldType { get; set; } = "text"; // text, checkbox, radio, dropdown
    public string? CurrentValue { get; set; }
    public bool IsReadOnly { get; set; }
    public bool IsRequired { get; set; }
}

/// <summary>
/// Defines the position and size of a form field to overlay on a flat PDF.
/// </summary>
public class FormFieldPosition
{
    public string FieldName { get; set; } = string.Empty;
    public string FieldType { get; set; } = "text"; // text, checkbox
    public int PageIndex { get; set; }
    public float X { get; set; }
    public float Y { get; set; }
    public float Width { get; set; }
    public float Height { get; set; }
}
