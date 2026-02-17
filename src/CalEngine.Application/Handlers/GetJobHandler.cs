using MediatR;
using CalEngine.Application.Common;
using CalEngine.Application.DTOs;
using CalEngine.Application.Queries;
using CalEngine.Domain.Interfaces;

namespace CalEngine.Application.Handlers;

public class GetJobHandler : IRequestHandler<GetJobQuery, Result<JobResultDto>>
{
    private readonly IJobStore _jobStore;

    public GetJobHandler(IJobStore jobStore) => _jobStore = jobStore;

    public Task<Result<JobResultDto>> Handle(GetJobQuery request, CancellationToken cancellationToken)
    {
        var job = _jobStore.GetByReference(request.ReferenceNumber);
        return Task.FromResult(job is null
            ? Result<JobResultDto>.Failure($"Job '{request.ReferenceNumber}' not found")
            : Result<JobResultDto>.Success(JobResultDto.FromJob(job)));
    }
}
