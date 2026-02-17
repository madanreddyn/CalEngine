using MediatR;
using CalEngine.Application.Queries;
using CalEngine.Domain.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace CalEngine.Api.Endpoints;

public static class SearchEndpoints
{
    public static void MapSearchEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/v2/search").WithTags("Search");

        // Free-text search (matches Python's GET /search?q=...)
        group.MapGet("", (IJobStore jobStore, IModelRegistry modelRegistry,
            [FromQuery] string q, [FromQuery] int limit = 50) =>
        {
            if (string.IsNullOrWhiteSpace(q))
                return Results.BadRequest(new { detail = "Query parameter 'q' is required and must not be empty" });

            // Search jobs by reference number (partial match)
            var jobs = jobStore.Search(referenceNumber: q, limit: limit);

            // Also search models by name
            var models = modelRegistry.Search(name: q);

            return Results.Ok(new
            {
                query = q,
                results = jobs.Select(j => new
                {
                    j.JobId,
                    j.ReferenceNumber,
                    j.ModelId,
                    status = j.Status.ToString().ToLower(),
                    j.CreatedAt,
                    j.CompletedAt,
                    j.ProcessingTimeMs
                }),
                count = jobs.Count,
                models = models.Select(m => new
                {
                    m.ModelId,
                    m.Name,
                    m.Description,
                    m.ProcessorType
                }),
                model_count = models.Count
            });
        });

        // Job-specific search with structured filters
        group.MapGet("/jobs", async (IMediator mediator,
            [FromQuery] string? reference_number, [FromQuery] string? model_id,
            [FromQuery] string? status, [FromQuery] int limit = 100, [FromQuery] int offset = 0) =>
        {
            var result = await mediator.Send(new ListJobsQuery(reference_number, model_id, status, limit, offset));
            return result.IsSuccess ? Results.Ok(result.Value) : Results.BadRequest(new { detail = result.Error });
        });

        // System statistics
        group.MapGet("/stats", (IJobStore jobStore, IModelRegistry modelRegistry) =>
        {
            return Results.Ok(new
            {
                models = new
                {
                    count = modelRegistry.GetAll().Count,
                    preset_models = new[] { "Model001", "Model002" }
                },
                jobs = jobStore.GetStats()
            });
        });
    }
}
