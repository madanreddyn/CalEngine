using MediatR;
using CalEngine.Application.Common;

namespace CalEngine.Application.Commands;

public record DeleteModelCommand(string ModelId) : IRequest<Result<bool>>;
