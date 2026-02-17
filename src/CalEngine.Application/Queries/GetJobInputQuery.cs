using MediatR;
using CalEngine.Application.Common;

namespace CalEngine.Application.Queries;

public record GetJobInputQuery(string ReferenceNumber, string? SheetName = null) : IRequest<Result<object>>;
