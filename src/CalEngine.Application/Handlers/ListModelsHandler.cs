using MediatR;
using CalEngine.Application.Common;
using CalEngine.Application.DTOs;
using CalEngine.Application.Queries;
using CalEngine.Domain.Interfaces;

namespace CalEngine.Application.Handlers;

public class ListModelsHandler : IRequestHandler<ListModelsQuery, Result<List<ModelDto>>>
{
    private readonly IModelRegistry _modelRegistry;

    public ListModelsHandler(IModelRegistry modelRegistry) => _modelRegistry = modelRegistry;

    public Task<Result<List<ModelDto>>> Handle(ListModelsQuery request, CancellationToken cancellationToken)
    {
        var models = _modelRegistry.Search(request.Name, processorType: request.ProcessorType);
        var dtos = models.Select(ModelDto.FromModel).ToList();
        return Task.FromResult(Result<List<ModelDto>>.Success(dtos));
    }
}
