using MediatR;
using CalEngine.Application.Common;
using CalEngine.Application.Queries;
using CalEngine.Domain.Interfaces;

namespace CalEngine.Application.Handlers;

public class GetJobInputHandler : IRequestHandler<GetJobInputQuery, Result<object>>
{
    private readonly IJobStore _jobStore;

    public GetJobInputHandler(IJobStore jobStore) => _jobStore = jobStore;

    public Task<Result<object>> Handle(GetJobInputQuery request, CancellationToken cancellationToken)
    {
        var job = _jobStore.GetByReference(request.ReferenceNumber);
        if (job is null)
            return Task.FromResult(Result<object>.Failure($"Job '{request.ReferenceNumber}' not found"));

        if (request.SheetName is not null)
        {
            var rows = job.GetInputRows(request.SheetName);
            return Task.FromResult(Result<object>.Success(new { sheet = request.SheetName, rows, row_count = rows.Count }));
        }

        var sheets = job.InputData.Select(d => new
        {
            sheet = d.SheetName,
            row_count = d.RowCount,
            rows = d.Rows
        }).ToList();

        return Task.FromResult(Result<object>.Success((object)new { sheets }));
    }
}
