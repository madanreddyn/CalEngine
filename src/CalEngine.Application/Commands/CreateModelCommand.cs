using MediatR;
using CalEngine.Application.Common;
using CalEngine.Application.DTOs;
using CalEngine.Domain.Entities;

namespace CalEngine.Application.Commands;

public record CreateModelCommand(
    string ModelId,
    string Name,
    string Version,
    string Description,
    string ProcessorType,
    List<string> Tags,
    List<SheetDefinition> InputSheets,
    List<FormulaDefinition> Formulas,
    List<SheetDefinition> OutputSheets,
    int? MaxRows = null
) : IRequest<Result<ModelDto>>;
