using MediatR;
using CalEngine.Application.Common;

namespace CalEngine.Application.Commands;

public record DeleteJobCommand(string ReferenceNumber) : IRequest<Result<bool>>;
