using MediatR;
using CalEngine.Application.Common;
using CalEngine.Application.DTOs;

namespace CalEngine.Application.Queries;

public record ListModelsQuery(string? Name = null, string? ProcessorType = null) : IRequest<Result<List<ModelDto>>>;
