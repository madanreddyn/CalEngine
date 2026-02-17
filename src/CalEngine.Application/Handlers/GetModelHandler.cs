using MediatR;
using CalEngine.Application.Common;
using CalEngine.Application.DTOs;
using CalEngine.Application.Queries;
using CalEngine.Domain.Interfaces;

namespace CalEngine.Application.Handlers;

public class GetModelHandler : IRequestHandler<GetModelQuery, Result<ModelDto>>
{
    private readonly IModelRegistry _modelRegistry;

    public GetModelHandler(IModelRegistry modelRegistry) => _modelRegistry = modelRegistry;

    public Task<Result<ModelDto>> Handle(GetModelQuery request, CancellationToken cancellationToken)
    {
        var model = _modelRegistry.Get(request.ModelId);
        return Task.FromResult(model is null
            ? Result<ModelDto>.Failure($"Model '{request.ModelId}' not found")
            : Result<ModelDto>.Success(ModelDto.FromModel(model)));
    }
}
