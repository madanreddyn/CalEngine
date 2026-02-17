using MediatR;
using CalEngine.Application.Commands;
using CalEngine.Application.Common;
using CalEngine.Domain.Interfaces;

namespace CalEngine.Application.Handlers;

public class DeleteJobHandler : IRequestHandler<DeleteJobCommand, Result<bool>>
{
    private readonly IJobStore _jobStore;

    public DeleteJobHandler(IJobStore jobStore) => _jobStore = jobStore;

    public Task<Result<bool>> Handle(DeleteJobCommand request, CancellationToken cancellationToken)
    {
        var deleted = _jobStore.DeleteByReference(request.ReferenceNumber);
        return Task.FromResult(deleted
            ? Result<bool>.Success(true)
            : Result<bool>.Failure($"Job '{request.ReferenceNumber}' not found"));
    }
}
