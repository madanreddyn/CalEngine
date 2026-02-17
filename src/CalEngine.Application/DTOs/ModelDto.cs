using CalEngine.Domain.Entities;

namespace CalEngine.Application.DTOs;

public record ModelDto
{
    public string ModelId { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Version { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string ProcessorType { get; init; } = string.Empty;
    public List<string> Tags { get; init; } = new();
    public int InputSheetCount { get; init; }
    public int OutputSheetCount { get; init; }
    public int FormulaCount { get; init; }
    public DateTime CreatedAt { get; init; }

    public static ModelDto FromModel(ReactorModel model) => new()
    {
        ModelId = model.ModelId,
        Name = model.Name,
        Version = model.Version,
        Description = model.Description,
        ProcessorType = model.ProcessorType,
        Tags = model.Tags,
        InputSheetCount = model.InputSheets.Count,
        OutputSheetCount = model.OutputSheets.Count,
        FormulaCount = model.Formulas.Count,
        CreatedAt = model.CreatedAt
    };
}
