using System.Text.Json;
using MediatR;
using CalEngine.Application.Commands;
using CalEngine.Application.Queries;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi.Models;

namespace CalEngine.Api.Endpoints;

public static class JobEndpoints
{
    public static void MapJobEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/v2/jobs").WithTags("Jobs");

        // POST /api/v2/jobs - Create and execute a new job
        // Supports multiple input formats:
        //   1. Form data with job_create JSON string + file upload (Python-compatible)
        //   2. Form data with model_id/modelNumber + reference_number/referenceNumber + file
        //   3. JSON body with model_id/modelNumber + reference_number/referenceNumber (no file)
        group.MapPost("", async (HttpRequest request, IMediator mediator) =>
        {
            string? modelId = null;
            string? refNumber = null;
            byte[]? fileContent = null;
            string? fileName = null;
            Dictionary<string, object>? metadata = null;

            var contentType = request.ContentType ?? "";

            if (contentType.Contains("multipart/form-data", StringComparison.OrdinalIgnoreCase)
                || contentType.Contains("application/x-www-form-urlencoded", StringComparison.OrdinalIgnoreCase))
            {
                // ── Form-data path ───────────────────────────────────────────
                var form = await request.ReadFormAsync();
                var file = form.Files.GetFile("file");

                var jobCreateJson = form["job_create"].ToString();

                if (!string.IsNullOrEmpty(jobCreateJson))
                {
                    // Path 1: job_create JSON string (Python-compatible)
                    try
                    {
                        var jobData = JsonSerializer.Deserialize<JsonElement>(jobCreateJson);
                        modelId = TryGetJsonString(jobData, "model_id")
                               ?? TryGetJsonString(jobData, "modelNumber")
                               ?? TryGetJsonString(jobData, "model_number");
                        refNumber = TryGetJsonString(jobData, "reference_number")
                                 ?? TryGetJsonString(jobData, "referenceNumber");
                        if (jobData.TryGetProperty("metadata", out var md))
                            metadata = JsonSerializer.Deserialize<Dictionary<string, object>>(md.GetRawText());
                    }
                    catch (JsonException ex)
                    {
                        return Results.UnprocessableEntity(new { detail = $"Invalid JSON in job_create field: {ex.Message}" });
                    }
                }
                else
                {
                    // Path 2: Direct form fields (model_id / modelNumber, reference_number / referenceNumber)
                    modelId = form["model_id"].ToString();
                    if (string.IsNullOrEmpty(modelId)) modelId = form["modelNumber"].ToString();
                    if (string.IsNullOrEmpty(modelId)) modelId = form["model_number"].ToString();

                    refNumber = form["reference_number"].ToString();
                    if (string.IsNullOrEmpty(refNumber)) refNumber = form["referenceNumber"].ToString();
                    if (string.IsNullOrEmpty(refNumber)) refNumber = null;
                }

                if (file is not null)
                {
                    using var ms = new MemoryStream();
                    await file.CopyToAsync(ms);
                    fileContent = ms.ToArray();
                    fileName = file.FileName;
                }
            }
            else
            {
                // ── JSON body path ───────────────────────────────────────────
                try
                {
                    var body = await JsonSerializer.DeserializeAsync<JsonElement>(request.Body);
                    modelId = TryGetJsonString(body, "model_id")
                           ?? TryGetJsonString(body, "modelNumber")
                           ?? TryGetJsonString(body, "model_number");
                    refNumber = TryGetJsonString(body, "reference_number")
                             ?? TryGetJsonString(body, "referenceNumber");
                    if (body.TryGetProperty("metadata", out var md))
                        metadata = JsonSerializer.Deserialize<Dictionary<string, object>>(md.GetRawText());
                }
                catch (JsonException ex)
                {
                    return Results.UnprocessableEntity(new { detail = $"Invalid JSON body: {ex.Message}" });
                }
            }

            if (string.IsNullOrEmpty(modelId))
                return Results.BadRequest(new { detail = "model_id (or modelNumber) is required" });
            if (fileContent is null || fileContent.Length == 0)
                return Results.BadRequest(new { detail = "File is required. Upload an Excel file via multipart form data." });

            var command = new CreateJobCommand(modelId, fileContent, fileName, refNumber, metadata);
            var result = await mediator.Send(command);
            return result.IsSuccess
                ? Results.Created($"/api/v2/jobs/{result.Value!.ReferenceNumber}", result.Value)
                : Results.BadRequest(new { detail = result.Error });
        }).DisableAntiforgery()
        .WithOpenApi(operation =>
        {
            operation.Summary = "Create and execute a new job";
            operation.Description =
                "Upload an Excel file with input data along with job configuration. " +
                "Use multipart/form-data with direct fields (model_id, file) " +
                "or a job_create JSON string (Python-compatible).";
            operation.RequestBody = new OpenApiRequestBody
            {
                Required = true,
                Description = "Excel file and job configuration",
                Content =
                {
                    ["multipart/form-data"] = new OpenApiMediaType
                    {
                        Schema = new OpenApiSchema
                        {
                            Type = "object",
                            Required = new HashSet<string> { "file", "model_id" },
                            Properties =
                            {
                                ["file"] = new OpenApiSchema
                                {
                                    Type = "string",
                                    Format = "binary",
                                    Description = "Excel file with input data (.xlsx)"
                                },
                                ["model_id"] = new OpenApiSchema
                                {
                                    Type = "string",
                                    Description = "Model to use for processing (e.g., Model001, Model002)"
                                },
                                ["reference_number"] = new OpenApiSchema
                                {
                                    Type = "string",
                                    Description = "Custom reference number (optional, auto-generated if omitted)",
                                    Nullable = true
                                },
                                ["job_create"] = new OpenApiSchema
                                {
                                    Type = "string",
                                    Description = "Alternative: JSON string with job details {\"model_id\": \"...\", \"reference_number\": \"...\"}",
                                    Nullable = true
                                },
                                ["metadata"] = new OpenApiSchema
                                {
                                    Type = "string",
                                    Description = "Additional metadata as JSON string",
                                    Nullable = true
                                }
                            }
                        }
                    }
                }
            };
            return operation;
        });

        group.MapGet("", async (IMediator mediator, [FromQuery] string? reference_number, [FromQuery] string? model_id,
            [FromQuery] string? status, [FromQuery] int limit = 100, [FromQuery] int offset = 0) =>
        {
            var result = await mediator.Send(new ListJobsQuery(reference_number, model_id, status, limit, offset));
            return result.IsSuccess ? Results.Ok(result.Value) : Results.BadRequest(new { detail = result.Error });
        });

        group.MapGet("/{referenceNumber}", async (string referenceNumber, IMediator mediator) =>
        {
            var result = await mediator.Send(new GetJobQuery(referenceNumber));
            return result.IsSuccess ? Results.Ok(result.Value) : Results.NotFound(new { detail = result.Error });
        });

        group.MapGet("/{referenceNumber}/input", async (string referenceNumber, IMediator mediator, [FromQuery] string? sheet) =>
        {
            var result = await mediator.Send(new GetJobInputQuery(referenceNumber, sheet));
            return result.IsSuccess ? Results.Ok(result.Value) : Results.NotFound(new { detail = result.Error });
        });

        group.MapGet("/{referenceNumber}/output", async (string referenceNumber, IMediator mediator, [FromQuery] string? sheet) =>
        {
            var result = await mediator.Send(new GetJobOutputQuery(referenceNumber, sheet));
            return result.IsSuccess ? Results.Ok(result.Value) : Results.BadRequest(new { detail = result.Error });
        });

        group.MapGet("/{referenceNumber}/download", async (string referenceNumber, IMediator mediator) =>
        {
            var result = await mediator.Send(new DownloadJobOutputQuery(referenceNumber));
            if (!result.IsSuccess) return Results.BadRequest(new { detail = result.Error });
            return Results.File(result.Value!, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"{referenceNumber}_output.xlsx");
        });

        group.MapDelete("/{referenceNumber}", async (string referenceNumber, IMediator mediator) =>
        {
            var result = await mediator.Send(new DeleteJobCommand(referenceNumber));
            return result.IsSuccess ? Results.Ok(new { message = $"Job '{referenceNumber}' deleted" }) : Results.NotFound(new { detail = result.Error });
        });

        group.MapPut("/{referenceNumber}/cancel", async (string referenceNumber, IMediator mediator) =>
        {
            var result = await mediator.Send(new CancelJobCommand(referenceNumber));
            return result.IsSuccess ? Results.Ok(new { message = $"Job '{referenceNumber}' cancelled" }) : Results.BadRequest(new { detail = result.Error });
        });
    }

    private static string? TryGetJsonString(JsonElement element, string propertyName)
    {
        if (element.TryGetProperty(propertyName, out var prop) && prop.ValueKind == JsonValueKind.String)
            return prop.GetString();
        return null;
    }
}
