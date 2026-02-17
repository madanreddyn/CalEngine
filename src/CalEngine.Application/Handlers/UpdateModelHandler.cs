using MediatR;
using CalEngine.Application.Commands;
using CalEngine.Application.Common;
using CalEngine.Application.DTOs;
using CalEngine.Domain.Interfaces;

namespace CalEngine.Application.Handlers;

public class UpdateModelHandler : IRequestHandler<UpdateModelCommand, Result<ModelDto>>
{
    private readonly IModelRegistry _modelRegistry;

    public UpdateModelHandler(IModelRegistry modelRegistry) => _modelRegistry = modelRegistry;

    public Task<Result<ModelDto>> Handle(UpdateModelCommand request, CancellationToken cancellationToken)
    {
        var updated = _modelRegistry.Update(request.ModelId, m =>
        {
            if (request.Name is not null) m.Name = request.Name;
            if (request.Version is not null) m.Version = request.Version;
            if (request.Description is not null) m.Description = request.Description;
            if (request.ProcessorType is not null) m.ProcessorType = request.ProcessorType;
            if (request.Tags is not null) m.Tags = request.Tags;
            if (request.InputSheets is not null) m.InputSheets = request.InputSheets;
            if (request.Formulas is not null) m.Formulas = request.Formulas;
            if (request.OutputSheets is not null) m.OutputSheets = request.OutputSheets;
            m.UpdatedAt = DateTime.UtcNow;
        });

        return Task.FromResult(updated is null
            ? Result<ModelDto>.Failure($"Model '{request.ModelId}' not found")
            : Result<ModelDto>.Success(ModelDto.FromModel(updated)));
    }
}
