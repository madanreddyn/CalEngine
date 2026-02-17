using MediatR;
using CalEngine.Application.Common;
using CalEngine.Application.DTOs;

namespace CalEngine.Application.Queries;

public record GetJobQuery(string ReferenceNumber) : IRequest<Result<JobResultDto>>;
