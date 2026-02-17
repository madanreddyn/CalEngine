using MediatR;
using CalEngine.Application.Commands;
using CalEngine.Application.Common;
using CalEngine.Domain.Interfaces;

namespace CalEngine.Application.Handlers;

public class DeleteModelHandler : IRequestHandler<DeleteModelCommand, Result<bool>>
{
    private readonly IModelRegistry _modelRegistry;

    public DeleteModelHandler(IModelRegistry modelRegistry) => _modelRegistry = modelRegistry;

    public Task<Result<bool>> Handle(DeleteModelCommand request, CancellationToken cancellationToken)
    {
        try
        {
            var deleted = _modelRegistry.Delete(request.ModelId);
            return Task.FromResult(deleted
                ? Result<bool>.Success(true)
                : Result<bool>.Failure($"Model '{request.ModelId}' not found"));
        }
        catch (InvalidOperationException ex)
        {
            return Task.FromResult(Result<bool>.Failure(ex.Message));
        }
    }
}
