using MediatR;
using CalEngine.Application.Common;
using CalEngine.Application.DTOs;

namespace CalEngine.Application.Queries;

public record GetModelQuery(string ModelId) : IRequest<Result<ModelDto>>;
