using MediatR;
using CalEngine.Application.Common;

namespace CalEngine.Application.Commands;

public record CancelJobCommand(string ReferenceNumber) : IRequest<Result<bool>>;
