using System.Collections.Concurrent;
using CalEngine.Domain.Entities.Form6765;

namespace CalEngine.Infrastructure.Storage;

/// <summary>
/// In-memory store for uploaded PDF form templates.
/// </summary>
public class PdfTemplateStore
{
    private readonly ConcurrentDictionary<string, PdfFormTemplate> _templates = new();

    public PdfFormTemplate Store(PdfFormTemplate template)
    {
        _templates[template.TemplateId] = template;
        return template;
    }

    public PdfFormTemplate? Get(string templateId) =>
        _templates.TryGetValue(templateId, out var t) ? t : null;

    public List<PdfFormTemplate> GetAll() =>
        _templates.Values.OrderByDescending(t => t.CreatedAt).ToList();

    public List<PdfFormTemplate> GetByModel(string modelId) =>
        _templates.Values
            .Where(t => string.Equals(t.ModelId, modelId, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(t => t.CreatedAt)
            .ToList();

    public bool Delete(string templateId) =>
        _templates.TryRemove(templateId, out _);
}
