using MediatR;
using CalEngine.Application.Common;
using CalEngine.Application.Interfaces;
using CalEngine.Application.Queries;
using CalEngine.Domain.Interfaces;

namespace CalEngine.Application.Handlers;

public class DownloadTemplateHandler : IRequestHandler<DownloadTemplateQuery, Result<byte[]>>
{
    private readonly IModelRegistry _modelRegistry;
    private readonly IProcessorFactory _processorFactory;

    public DownloadTemplateHandler(IModelRegistry modelRegistry, IProcessorFactory processorFactory)
    {
        _modelRegistry = modelRegistry;
        _processorFactory = processorFactory;
    }

    public Task<Result<byte[]>> Handle(DownloadTemplateQuery request, CancellationToken cancellationToken)
    {
        var model = _modelRegistry.Get(request.ModelId);
        if (model is null)
            return Task.FromResult(Result<byte[]>.Failure($"Model '{request.ModelId}' not found"));

        var processor = _processorFactory.GetProcessor(model);
        var bytes = processor.GenerateTemplate();
        return Task.FromResult(Result<byte[]>.Success(bytes));
    }
}
