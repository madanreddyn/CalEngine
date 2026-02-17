using MediatR;
using CalEngine.Application.Common;
using CalEngine.Application.DTOs;

namespace CalEngine.Application.Queries;

public record ListJobsQuery(
    string? ReferenceNumber = null,
    string? ModelId = null,
    string? Status = null,
    int Limit = 100,
    int Offset = 0
) : IRequest<Result<List<JobResultDto>>>;
