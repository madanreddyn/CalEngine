using MediatR;
using CalEngine.Application.Common;
using CalEngine.Application.Interfaces;
using CalEngine.Application.Queries;
using CalEngine.Domain.Enums;
using CalEngine.Domain.Interfaces;

namespace CalEngine.Application.Handlers;

public class DownloadJobOutputHandler : IRequestHandler<DownloadJobOutputQuery, Result<byte[]>>
{
    private readonly IJobStore _jobStore;
    private readonly IModelRegistry _modelRegistry;
    private readonly IProcessorFactory _processorFactory;

    public DownloadJobOutputHandler(IJobStore jobStore, IModelRegistry modelRegistry, IProcessorFactory processorFactory)
    {
        _jobStore = jobStore;
        _modelRegistry = modelRegistry;
        _processorFactory = processorFactory;
    }

    public Task<Result<byte[]>> Handle(DownloadJobOutputQuery request, CancellationToken cancellationToken)
    {
        var job = _jobStore.GetByReference(request.ReferenceNumber);
        if (job is null)
            return Task.FromResult(Result<byte[]>.Failure($"Job '{request.ReferenceNumber}' not found"));

        if (job.Status != JobStatus.Completed)
            return Task.FromResult(Result<byte[]>.Failure($"Job is not completed. Status: {job.Status}"));

        var model = _modelRegistry.Get(job.ModelId);
        if (model is null)
            return Task.FromResult(Result<byte[]>.Failure($"Model '{job.ModelId}' not found"));

        var processor = _processorFactory.GetProcessor(model);
        var bytes = processor.GenerateOutputExcel(job);
        return Task.FromResult(Result<byte[]>.Success(bytes));
    }
}
