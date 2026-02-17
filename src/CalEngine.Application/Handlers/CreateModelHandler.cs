using MediatR;
using CalEngine.Application.Commands;
using CalEngine.Application.Common;
using CalEngine.Application.DTOs;
using CalEngine.Domain.Entities;
using CalEngine.Domain.Interfaces;

namespace CalEngine.Application.Handlers;

public class CreateModelHandler : IRequestHandler<CreateModelCommand, Result<ModelDto>>
{
    private readonly IModelRegistry _modelRegistry;

    public CreateModelHandler(IModelRegistry modelRegistry) => _modelRegistry = modelRegistry;

    public Task<Result<ModelDto>> Handle(CreateModelCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.ModelId))
            return Task.FromResult(Result<ModelDto>.Failure("ModelId is required"));

        if (_modelRegistry.Exists(request.ModelId))
            return Task.FromResult(Result<ModelDto>.Failure($"Model '{request.ModelId}' already exists"));

        var model = new ReactorModel
        {
            ModelId = request.ModelId,
            Name = request.Name,
            Version = request.Version,
            Description = request.Description,
            ProcessorType = request.ProcessorType,
            Tags = request.Tags,
            InputSheets = request.InputSheets,
            Formulas = request.Formulas,
            OutputSheets = request.OutputSheets,
            MaxRows = request.MaxRows
        };

        var created = _modelRegistry.Create(model);
        return Task.FromResult(Result<ModelDto>.Success(ModelDto.FromModel(created)));
    }
}
