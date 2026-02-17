using MediatR;
using CalEngine.Application.Common;
using CalEngine.Application.DTOs;
using CalEngine.Domain.Entities;

namespace CalEngine.Application.Commands;

public record UpdateModelCommand(
    string ModelId,
    string? Name = null,
    string? Version = null,
    string? Description = null,
    string? ProcessorType = null,
    List<string>? Tags = null,
    List<SheetDefinition>? InputSheets = null,
    List<FormulaDefinition>? Formulas = null,
    List<SheetDefinition>? OutputSheets = null
) : IRequest<Result<ModelDto>>;
