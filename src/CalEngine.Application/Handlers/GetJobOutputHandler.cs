using MediatR;
using CalEngine.Application.Common;
using CalEngine.Application.Queries;
using CalEngine.Domain.Enums;
using CalEngine.Domain.Interfaces;

namespace CalEngine.Application.Handlers;

public class GetJobOutputHandler : IRequestHandler<GetJobOutputQuery, Result<object>>
{
    private readonly IJobStore _jobStore;

    public GetJobOutputHandler(IJobStore jobStore) => _jobStore = jobStore;

    public Task<Result<object>> Handle(GetJobOutputQuery request, CancellationToken cancellationToken)
    {
        var job = _jobStore.GetByReference(request.ReferenceNumber);
        if (job is null)
            return Task.FromResult(Result<object>.Failure($"Job '{request.ReferenceNumber}' not found"));

        if (job.Status != JobStatus.Completed)
            return Task.FromResult(Result<object>.Failure($"Job is not completed. Status: {job.Status}"));

        if (request.SheetName is not null)
        {
            var rows = job.GetOutputRows(request.SheetName);
            return Task.FromResult(Result<object>.Success(new { sheet = request.SheetName, rows, row_count = rows.Count }));
        }

        var sheets = job.OutputData.Select(d => new
        {
            sheet = d.SheetName,
            row_count = d.RowCount,
            rows = d.Rows
        }).ToList();

        return Task.FromResult(Result<object>.Success((object)new { sheets }));
    }
}
