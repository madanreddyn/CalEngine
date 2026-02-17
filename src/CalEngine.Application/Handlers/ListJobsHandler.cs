using MediatR;
using CalEngine.Application.Common;
using CalEngine.Application.DTOs;
using CalEngine.Application.Queries;
using CalEngine.Domain.Enums;
using CalEngine.Domain.Interfaces;

namespace CalEngine.Application.Handlers;

public class ListJobsHandler : IRequestHandler<ListJobsQuery, Result<List<JobResultDto>>>
{
    private readonly IJobStore _jobStore;

    public ListJobsHandler(IJobStore jobStore) => _jobStore = jobStore;

    public Task<Result<List<JobResultDto>>> Handle(ListJobsQuery request, CancellationToken cancellationToken)
    {
        JobStatus? status = null;
        if (request.Status is not null && Enum.TryParse<JobStatus>(request.Status, true, out var parsed))
            status = parsed;

        var jobs = _jobStore.Search(request.ReferenceNumber, request.ModelId, status, request.Limit, request.Offset);
        var dtos = jobs.Select(JobResultDto.FromJob).ToList();
        return Task.FromResult(Result<List<JobResultDto>>.Success(dtos));
    }
}
