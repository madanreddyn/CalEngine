using MediatR;
using CalEngine.Application.Commands;
using CalEngine.Application.Common;
using CalEngine.Domain.Enums;
using CalEngine.Domain.Interfaces;

namespace CalEngine.Application.Handlers;

public class CancelJobHandler : IRequestHandler<CancelJobCommand, Result<bool>>
{
    private readonly IJobStore _jobStore;

    public CancelJobHandler(IJobStore jobStore) => _jobStore = jobStore;

    public Task<Result<bool>> Handle(CancelJobCommand request, CancellationToken cancellationToken)
    {
        var job = _jobStore.GetByReference(request.ReferenceNumber);
        if (job is null)
            return Task.FromResult(Result<bool>.Failure($"Job '{request.ReferenceNumber}' not found"));

        if (job.Status is not (JobStatus.Pending or JobStatus.Processing))
            return Task.FromResult(Result<bool>.Failure($"Cannot cancel job with status: {job.Status}"));

        _jobStore.Update(job.JobId, j =>
        {
            j.Status = JobStatus.Cancelled;
            j.StatusMessage = "Cancelled by user";
            j.CompletedAt = DateTime.UtcNow;
        });

        return Task.FromResult(Result<bool>.Success(true));
    }
}
