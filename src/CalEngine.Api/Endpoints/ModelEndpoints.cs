using MediatR;
using CalEngine.Application.Commands;
using CalEngine.Application.Queries;
using CalEngine.Domain.Entities;
using Microsoft.AspNetCore.Mvc;

namespace CalEngine.Api.Endpoints;

public static class ModelEndpoints
{
    public static void MapModelEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/v2/models").WithTags("Models");

        group.MapGet("", async (IMediator mediator, [FromQuery] string? name, [FromQuery] string? processorType) =>
        {
            var result = await mediator.Send(new ListModelsQuery(name, processorType));
            return result.IsSuccess ? Results.Ok(result.Value) : Results.BadRequest(new { detail = result.Error });
        });

        group.MapGet("/{modelId}", async (string modelId, IMediator mediator) =>
        {
            var result = await mediator.Send(new GetModelQuery(modelId));
            return result.IsSuccess ? Results.Ok(result.Value) : Results.NotFound(new { detail = result.Error });
        });

        group.MapGet("/{modelId}/template", async (string modelId, IMediator mediator) =>
        {
            var result = await mediator.Send(new DownloadTemplateQuery(modelId));
            if (!result.IsSuccess) return Results.NotFound(new { detail = result.Error });
            return Results.File(result.Value!, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"{modelId}_template.xlsx");
        });

        group.MapPost("", async ([FromBody] CreateModelCommand command, IMediator mediator) =>
        {
            var result = await mediator.Send(command);
            return result.IsSuccess ? Results.Created($"/api/v2/models/{result.Value!.ModelId}", result.Value) : Results.BadRequest(new { detail = result.Error });
        });

        group.MapPut("/{modelId}", async (string modelId, [FromBody] UpdateModelCommand command, IMediator mediator) =>
        {
            var cmd = command with { ModelId = modelId };
            var result = await mediator.Send(cmd);
            return result.IsSuccess ? Results.Ok(result.Value) : Results.NotFound(new { detail = result.Error });
        });

        group.MapDelete("/{modelId}", async (string modelId, IMediator mediator) =>
        {
            var result = await mediator.Send(new DeleteModelCommand(modelId));
            return result.IsSuccess ? Results.Ok(new { message = $"Model '{modelId}' deleted" }) : Results.BadRequest(new { detail = result.Error });
        });
    }
}
