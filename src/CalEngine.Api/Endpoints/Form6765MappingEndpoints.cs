using System.Text.Json;
using CalEngine.Domain.Entities;
using CalEngine.Domain.Entities.Form6765;
using CalEngine.Domain.Entities.RdTax;
using CalEngine.Domain.Enums;
using CalEngine.Domain.Interfaces;
using CalEngine.Infrastructure.Pdf;
using CalEngine.Infrastructure.Storage;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi.Models;

namespace CalEngine.Api.Endpoints;

public static class Form6765MappingEndpoints
{
    public static void MapForm6765MappingEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v2/form6765").WithTags("Form 6765 PDF Mapping");

        // ────────────────────────────────────────────────────────────────────────
        // ENDPOINT 1: Upload PDF + Model Number → JSON fields + auto-mapping
        // ────────────────────────────────────────────────────────────────────────
        group.MapPost("/templates", async (
            HttpRequest request,
            PdfService pdfService,
            PdfTemplateStore templateStore,
            Form6765MappingStore mappingStore,
            ILogger<PdfService> logger) =>
        {
            var form = await request.ReadFormAsync();
            var file = form.Files.GetFile("file");
            if (file is null)
                return Results.BadRequest(new { detail = "PDF file is required. Upload a fillable PDF form." });

            if (!file.FileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
                return Results.BadRequest(new { detail = "Invalid file format. Please upload a PDF file (.pdf)." });

            var modelId = form["model_id"].FirstOrDefault();
            if (string.IsNullOrWhiteSpace(modelId))
                return Results.BadRequest(new { detail = "model_id is required." });

            try
            {
                using var ms = new MemoryStream();
                await file.CopyToAsync(ms);
                var pdfBytes = ms.ToArray();

                // Extract fillable fields from the uploaded PDF
                var extractedFields = pdfService.ExtractFormFields(pdfBytes);

                // If the PDF is flat (no AcroForm fields), create a fillable version automatically
                if (extractedFields.Count == 0)
                {
                    logger.LogInformation("No AcroForm fields in uploaded PDF. Creating fillable version with overlay fields...");

                    var fieldPositions = PdfService.GetForm6765FieldPositions();
                    var fillablePdfBytes = pdfService.CreateFillablePdf(pdfBytes, fieldPositions);

                    // Re-extract fields from the newly created fillable version
                    extractedFields = pdfService.ExtractFormFields(fillablePdfBytes);

                    if (extractedFields.Count == 0)
                    {
                        // Fallback: use the field definitions as the field catalog
                        logger.LogWarning("Fillable overlay did not produce extractable fields. Using field definitions as catalog.");
                        extractedFields = Form6765MappingStore.GetFieldDefinitions()
                            .Select(fd => new PdfFormField
                            {
                                PdfFieldName = fd.FieldId,
                                FieldType = fd.DataType == FieldDataType.Boolean ? "checkbox" : "text",
                                IsRequired = fd.Required
                            })
                            .ToList();
                    }

                    // Use the fillable version as the stored template
                    pdfBytes = fillablePdfBytes;

                    // Save the fillable PDF to disk at data/templates/
                    SaveFillablePdfToDisk(fillablePdfBytes, file.FileName, logger);
                }

                // Store the PDF template
                var template = new PdfFormTemplate
                {
                    Name = file.FileName,
                    ModelId = modelId,
                    PdfContent = pdfBytes,
                    Fields = extractedFields
                };
                templateStore.Store(template);

                // Auto-generate mapping between PDF fields and model output
                var fieldDefinitions = Form6765MappingStore.GetFieldDefinitions();
                var autoMappings = pdfService.AutoGenerateMapping(extractedFields, fieldDefinitions);

                // Create a mapping config with the auto-generated mappings
                var config = new Form6765MappingConfig
                {
                    Name = $"Auto-generated mapping for {file.FileName}",
                    Description = $"Auto-mapped {autoMappings.Count} fields from PDF template to {modelId} output",
                    ModelId = modelId,
                    IsDefault = false,
                    Tags = new List<string> { "auto-generated", modelId.ToLowerInvariant() },
                    Mappings = autoMappings
                };
                mappingStore.Create(config);

                logger.LogInformation(
                    "PDF template uploaded: TemplateId={TemplateId}, Model={ModelId}, Fields={FieldCount}, Mappings={MappingCount}",
                    template.TemplateId, modelId, extractedFields.Count, autoMappings.Count);

                // Build the response in f6765datadefinition.json style
                var fieldDefinitionOutput = extractedFields.Select((f, idx) =>
                {
                    var matchedMapping = autoMappings.FirstOrDefault(m =>
                        m.Notes?.Contains(f.PdfFieldName) == true);

                    return new
                    {
                        pdfFieldName = f.PdfFieldName,
                        fieldType = f.FieldType,
                        currentValue = f.CurrentValue,
                        mappedTo = matchedMapping?.FieldId,
                        sourceType = matchedMapping?.SourceType.ToString()?.ToLowerInvariant(),
                        sheetName = matchedMapping?.SheetName,
                        columnName = matchedMapping?.ColumnName,
                        condition = matchedMapping?.Condition,
                        status = matchedMapping?.FieldId != null
                            && !(matchedMapping.Notes?.Contains("Unmapped") == true)
                            ? "mapped" : "unmapped"
                    };
                });

                return Results.Ok(new
                {
                    template_id = template.TemplateId,
                    config_id = config.ConfigId,
                    model_id = modelId,
                    file_name = file.FileName,
                    total_fields = extractedFields.Count,
                    mapped_fields = autoMappings.Count(m => !(m.Notes?.Contains("Unmapped") == true)),
                    unmapped_fields = autoMappings.Count(m => m.Notes?.Contains("Unmapped") == true),
                    fields = fieldDefinitionOutput,
                    mappings = autoMappings.Select(m => new
                    {
                        mapping_id = m.MappingId,
                        field_id = m.FieldId,
                        source_type = m.SourceType.ToString().ToLowerInvariant(),
                        sheet_name = m.SheetName,
                        column_name = m.ColumnName,
                        row_index = m.RowIndex,
                        transformation = m.Transformation,
                        format_string = m.FormatString,
                        default_value = m.DefaultValue,
                        condition = m.Condition,
                        notes = m.Notes
                    })
                });
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to process PDF template upload");
                return Results.Problem(detail: $"Error processing PDF: {ex.Message}", statusCode: 500);
            }
        }).DisableAntiforgery()
        .WithOpenApi(operation =>
        {
            operation.Summary = "Upload a PDF form template and extract fillable fields with auto-mapping";
            operation.Description =
                "Upload a fillable PDF form along with a model_id. Returns the extracted PDF fields " +
                "in a format similar to f6765datadefinition.json, plus auto-generated mappings between " +
                "PDF fields and model output columns. Also stores the template and config for later use.";
            operation.RequestBody = new OpenApiRequestBody
            {
                Required = true,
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
                                    Description = "Fillable PDF form file (.pdf)"
                                },
                                ["model_id"] = new OpenApiSchema
                                {
                                    Type = "string",
                                    Description = "Model identifier (e.g., Model002)"
                                }
                            }
                        }
                    }
                }
            };
            return operation;
        });

        // ────────────────────────────────────────────────────────────────────────
        // ENDPOINT 2: Upload Mapping File as ConfigID
        // ────────────────────────────────────────────────────────────────────────
        group.MapPost("/configs", async (
            HttpRequest request,
            Form6765MappingStore mappingStore,
            ILogger<PdfService> logger) =>
        {
            try
            {
                var contentType = request.ContentType ?? "";

                Form6765MappingConfig? config = null;

                if (contentType.Contains("multipart/form-data"))
                {
                    // File upload mode
                    var form = await request.ReadFormAsync();
                    var file = form.Files.GetFile("file");
                    if (file is null)
                        return Results.BadRequest(new { detail = "Mapping JSON file is required." });

                    using var reader = new StreamReader(file.OpenReadStream());
                    var json = await reader.ReadToEndAsync();
                    config = DeserializeMappingConfig(json);
                }
                else if (contentType.Contains("application/json"))
                {
                    // Direct JSON body mode
                    using var reader = new StreamReader(request.Body);
                    var json = await reader.ReadToEndAsync();
                    config = DeserializeMappingConfig(json);
                }
                else
                {
                    return Results.BadRequest(new
                    {
                        detail = "Unsupported content type. Use multipart/form-data (file upload) or application/json."
                    });
                }

                if (config is null)
                    return Results.BadRequest(new { detail = "Failed to parse mapping configuration." });

                // Ensure a new ConfigId is generated if not provided
                if (string.IsNullOrEmpty(config.ConfigId) || config.ConfigId == "string")
                    config.ConfigId = Guid.NewGuid().ToString();

                config.CreatedAt = DateTime.UtcNow;
                config.UpdatedAt = DateTime.UtcNow;

                mappingStore.Create(config);

                logger.LogInformation(
                    "Mapping config uploaded: ConfigId={ConfigId}, Name={Name}, Mappings={MappingCount}",
                    config.ConfigId, config.Name, config.Mappings.Count);

                return Results.Ok(new
                {
                    config_id = config.ConfigId,
                    name = config.Name,
                    description = config.Description,
                    model_id = config.ModelId,
                    mapping_count = config.Mappings.Count,
                    is_default = config.IsDefault,
                    is_active = config.IsActive,
                    tags = config.Tags,
                    created_at = config.CreatedAt,
                    mappings = config.Mappings.Select(m => new
                    {
                        mapping_id = m.MappingId,
                        field_id = m.FieldId,
                        source_type = m.SourceType.ToString().ToLowerInvariant(),
                        sheet_name = m.SheetName,
                        column_name = m.ColumnName,
                        row_index = m.RowIndex,
                        transformation = m.Transformation,
                        condition = m.Condition,
                        notes = m.Notes
                    })
                });
            }
            catch (JsonException ex)
            {
                return Results.BadRequest(new { detail = $"Invalid JSON: {ex.Message}" });
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to upload mapping config");
                return Results.Problem(detail: $"Error uploading mapping config: {ex.Message}", statusCode: 500);
            }
        }).DisableAntiforgery()
        .WithOpenApi(operation =>
        {
            operation.Summary = "Upload a mapping configuration file";
            operation.Description =
                "Upload a JSON mapping configuration file or send JSON in the request body. " +
                "The mapping defines how PDF form fields map to model input/output data. " +
                "Returns the assigned config_id for use in PDF generation.";
            operation.RequestBody = new OpenApiRequestBody
            {
                Required = true,
                Description = "Mapping config as JSON file upload or JSON body",
                Content =
                {
                    ["multipart/form-data"] = new OpenApiMediaType
                    {
                        Schema = new OpenApiSchema
                        {
                            Type = "object",
                            Required = new HashSet<string> { "file" },
                            Properties =
                            {
                                ["file"] = new OpenApiSchema
                                {
                                    Type = "string",
                                    Format = "binary",
                                    Description = "JSON mapping configuration file (.json)"
                                }
                            }
                        }
                    },
                    ["application/json"] = new OpenApiMediaType
                    {
                        Schema = new OpenApiSchema
                        {
                            Type = "object",
                            Description = "Mapping configuration JSON object"
                        }
                    }
                }
            };
            return operation;
        });

        // Get a specific config by ID
        group.MapGet("/configs/{configId}", (string configId, Form6765MappingStore mappingStore) =>
        {
            var config = mappingStore.Get(configId);
            if (config is null)
                return Results.NotFound(new { detail = $"Config '{configId}' not found." });

            return Results.Ok(new
            {
                config_id = config.ConfigId,
                name = config.Name,
                description = config.Description,
                model_id = config.ModelId,
                version = config.Version,
                mapping_count = config.Mappings.Count,
                is_default = config.IsDefault,
                is_active = config.IsActive,
                tags = config.Tags,
                created_at = config.CreatedAt,
                updated_at = config.UpdatedAt,
                mappings = config.Mappings.Select(m => new
                {
                    mapping_id = m.MappingId,
                    field_id = m.FieldId,
                    source_type = m.SourceType.ToString().ToLowerInvariant(),
                    sheet_name = m.SheetName,
                    column_name = m.ColumnName,
                    row_index = m.RowIndex,
                    transformation = m.Transformation,
                    format_string = m.FormatString,
                    default_value = m.DefaultValue,
                    condition = m.Condition,
                    notes = m.Notes
                })
            });
        });

        // List all configs
        group.MapGet("/configs", (Form6765MappingStore mappingStore, [FromQuery] string? model_id) =>
        {
            var configs = model_id is not null
                ? mappingStore.Search(modelId: model_id)
                : mappingStore.GetAll();

            return Results.Ok(new
            {
                total = configs.Count,
                configs = configs.Select(c => new
                {
                    config_id = c.ConfigId,
                    name = c.Name,
                    model_id = c.ModelId,
                    mapping_count = c.Mappings.Count,
                    is_default = c.IsDefault,
                    is_active = c.IsActive,
                    tags = c.Tags,
                    created_at = c.CreatedAt
                })
            });
        });

        // List all templates
        group.MapGet("/templates", (PdfTemplateStore templateStore, [FromQuery] string? model_id) =>
        {
            var templates = model_id is not null
                ? templateStore.GetByModel(model_id)
                : templateStore.GetAll();

            return Results.Ok(new
            {
                total = templates.Count,
                templates = templates.Select(t => new
                {
                    template_id = t.TemplateId,
                    name = t.Name,
                    model_id = t.ModelId,
                    field_count = t.Fields.Count,
                    created_at = t.CreatedAt
                })
            });
        });

        // ────────────────────────────────────────────────────────────────────────
        // Make an existing flat PDF fillable
        // ────────────────────────────────────────────────────────────────────────
        group.MapPost("/templates/make-fillable", async (
            HttpRequest request,
            PdfService pdfService,
            ILogger<PdfService> logger) =>
        {
            var contentType = request.ContentType ?? "";
            if (!contentType.Contains("multipart/form-data"))
                return Results.BadRequest(new { detail = "Content-Type must be multipart/form-data. Upload a PDF file." });

            var form = await request.ReadFormAsync();
            var file = form.Files.GetFile("file");
            if (file is null)
                return Results.BadRequest(new { detail = "PDF file is required." });

            if (!file.FileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
                return Results.BadRequest(new { detail = "Invalid file format. Please upload a PDF file (.pdf)." });

            try
            {
                using var ms = new MemoryStream();
                await file.CopyToAsync(ms);
                var pdfBytes = ms.ToArray();

                var fieldPositions = PdfService.GetForm6765FieldPositions();
                var fillableBytes = pdfService.CreateFillablePdf(pdfBytes, fieldPositions);

                // Extract to verify
                var extractedFields = pdfService.ExtractFormFields(fillableBytes);

                // Save to disk
                SaveFillablePdfToDisk(fillableBytes, file.FileName, logger);

                logger.LogInformation("Created fillable PDF with {FieldCount} fields from flat PDF {FileName}",
                    extractedFields.Count > 0 ? extractedFields.Count : fieldPositions.Count, file.FileName);

                return Results.File(fillableBytes, "application/pdf", $"fillable_{file.FileName}");
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to create fillable PDF");
                return Results.Problem(detail: $"Error creating fillable PDF: {ex.Message}", statusCode: 500);
            }
        }).DisableAntiforgery()
        .WithOpenApi(operation =>
        {
            operation.Summary = "Convert a flat PDF into a fillable version with AcroForm fields";
            operation.Description =
                "Upload a flat (non-fillable) PDF and receive back a fillable version with " +
                "AcroForm text fields and checkboxes overlaid at the standard Form 6765 field positions. " +
                "The fillable PDF is also saved to the data/templates directory.";
            operation.RequestBody = new OpenApiRequestBody
            {
                Required = true,
                Description = "Flat PDF file to convert to fillable",
                Content =
                {
                    ["multipart/form-data"] = new OpenApiMediaType
                    {
                        Schema = new OpenApiSchema
                        {
                            Type = "object",
                            Required = new HashSet<string> { "file" },
                            Properties =
                            {
                                ["file"] = new OpenApiSchema
                                {
                                    Type = "string",
                                    Format = "binary",
                                    Description = "Flat PDF file (.pdf) to make fillable"
                                }
                            }
                        }
                    }
                }
            };
            return operation;
        });

        // Get template details
        group.MapGet("/templates/{templateId}", (string templateId, PdfTemplateStore templateStore) =>
        {
            var template = templateStore.Get(templateId);
            if (template is null)
                return Results.NotFound(new { detail = $"Template '{templateId}' not found." });

            return Results.Ok(new
            {
                template_id = template.TemplateId,
                name = template.Name,
                model_id = template.ModelId,
                field_count = template.Fields.Count,
                created_at = template.CreatedAt,
                fields = template.Fields.Select(f => new
                {
                    pdf_field_name = f.PdfFieldName,
                    field_type = f.FieldType,
                    current_value = f.CurrentValue,
                    is_read_only = f.IsReadOnly
                })
            });
        });

        // ────────────────────────────────────────────────────────────────────────
        // ENDPOINT 3: Generate PDF using uploaded template + config
        // ────────────────────────────────────────────────────────────────────────
        group.MapGet("/{referenceNumber}/pdf", (
            string referenceNumber,
            [FromQuery] string? templateId,
            [FromQuery] string? configId,
            IJobStore jobStore,
            PdfService pdfService,
            PdfTemplateStore templateStore,
            Form6765MappingStore mappingStore,
            ILogger<PdfService> logger) =>
        {
            var job = jobStore.GetByReference(referenceNumber);
            if (job is null)
                return Results.NotFound(new { message = $"Job '{referenceNumber}' not found." });
            if (job.Status != JobStatus.Completed)
                return Results.BadRequest(new { message = $"Job not completed. Current status: {job.Status}" });

            try
            {
                // Resolve the PDF template
                byte[] pdfTemplate;
                string templateName;

                if (!string.IsNullOrEmpty(templateId))
                {
                    var template = templateStore.Get(templateId);
                    if (template is null)
                        return Results.NotFound(new { message = $"Template '{templateId}' not found." });
                    if (template.PdfContent is null || template.PdfContent.Length == 0)
                        return Results.Problem(detail: "Template PDF content is empty.", statusCode: 500);
                    pdfTemplate = template.PdfContent;
                    templateName = template.Name;
                }
                else
                {
                    // Fall back to the default f6765.pdf template
                    var defaultPath = ResolveDefaultTemplatePath();
                    if (defaultPath is null)
                        return Results.Problem(detail: "No PDF template found. Upload a template or provide a templateId.", statusCode: 500);
                    pdfTemplate = File.ReadAllBytes(defaultPath);
                    templateName = "f6765.pdf";
                }

                if (pdfTemplate.Length == 0)
                    return Results.Problem(detail: "Resolved PDF template is empty.", statusCode: 500);

                // Resolve the mapping config
                Form6765MappingConfig? config = null;
                if (!string.IsNullOrEmpty(configId))
                {
                    config = mappingStore.Get(configId);
                    if (config is null)
                        return Results.NotFound(new { message = $"Config '{configId}' not found." });
                }
                else
                {
                    config = mappingStore.GetDefault();
                }

                byte[] pdfBytes;

                if (config is not null)
                {
                    // Config-based generation using text stamping (no AcroForm dependency)
                    logger.LogInformation(
                        "Generating PDF for {ReferenceNumber} using text stamping with template={Template}, config={ConfigId}",
                        referenceNumber, templateName, config.ConfigId);

                    pdfBytes = pdfService.GeneratePdfByStamping(pdfTemplate, config, job);
                }
                else
                {
                    // Legacy Form6765Data-based generation using text stamping
                    logger.LogInformation(
                        "Generating PDF for {ReferenceNumber} using text stamping with Form6765Data",
                        referenceNumber);

                    var formData = Form6765Data.FromJobOutput(job.OutputData, job.Metadata, referenceNumber);
                    EnrichFormData(formData, job);
                    pdfBytes = pdfService.GenerateForm6765PdfByStamping(formData);
                }

                return Results.File(pdfBytes, "application/pdf", $"Form6765_{referenceNumber}.pdf");
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to generate PDF for {ReferenceNumber}", referenceNumber);
                return Results.Problem(detail: $"Error generating PDF: {ex.Message}", statusCode: 500);
            }
        })
        .WithOpenApi(operation =>
        {
            operation.Summary = "Generate a filled PDF using uploaded template and mapping config";
            operation.Description =
                "Generate a PDF form filled with job data. Uses the uploaded PDF template (from step 1) " +
                "and the mapping config (from step 2) to resolve field values from job input/output data. " +
                "If templateId is omitted, uses the default f6765.pdf. If configId is omitted, uses the default mapping.";
            return operation;
        });
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private static void EnrichFormData(Domain.Entities.RdTax.Form6765Data formData, ReactorJob job)
    {
        var taxpayerRows = job.GetInputRows("I_Taxpayer");
        if (taxpayerRows.Count > 0)
        {
            var tp = taxpayerRows[0];
            if (string.IsNullOrEmpty(formData.TaxpayerName))
                formData.TaxpayerName = tp.GetValueOrDefault("legal_name")?.ToString()
                    ?? tp.GetValueOrDefault("taxpayer_name")?.ToString() ?? "Unknown";
            if (string.IsNullOrEmpty(formData.TaxpayerEin))
                formData.TaxpayerEin = tp.GetValueOrDefault("ein")?.ToString() ?? "00-0000000";
        }

        var taxYearRows = job.GetInputRows("I_TaxYear");
        if (taxYearRows.Count > 0 && formData.TaxYear == 0 &&
            int.TryParse(taxYearRows[0].GetValueOrDefault("tax_year")?.ToString(), out var year))
            formData.TaxYear = year;
    }

    private static string? ResolveDefaultTemplatePath()
    {
        var baseDirs = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "data", "templates"),
            Path.Combine(Directory.GetCurrentDirectory(), "data", "templates"),
            Path.Combine(Directory.GetCurrentDirectory(), "src", "CalEngine.Api", "data", "templates"),
            Path.Combine(Directory.GetCurrentDirectory(), "dotnet", "src", "CalEngine.Api", "data", "templates")
        };

        // Use the original f6765.pdf for text stamping (no AcroForm fields needed)
        foreach (var dir in baseDirs)
        {
            var original = Path.Combine(dir, "f6765.pdf");
            if (File.Exists(original) && new FileInfo(original).Length > 0)
                return original;
        }

        return null;
    }

    private static Form6765MappingConfig? DeserializeMappingConfig(string json)
    {
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

        // Try deserializing the detailed JSON format (like the existing mapping file)
        try
        {
            var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            var config = new Form6765MappingConfig
            {
                ConfigId = GetJsonString(root, "config_id") ?? Guid.NewGuid().ToString(),
                Name = GetJsonString(root, "name") ?? "Uploaded Mapping",
                Description = GetJsonString(root, "description"),
                Version = GetJsonString(root, "version") ?? "1.0",
                ModelId = GetJsonString(root, "model_id"),
                IsDefault = GetJsonBool(root, "is_default"),
                IsActive = GetJsonBool(root, "is_active", true),
                Tags = GetJsonStringArray(root, "tags"),
                CreatedBy = GetJsonString(root, "created_by")
            };

            // Parse mappings array
            if (root.TryGetProperty("mappings", out var mappingsElement) && mappingsElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var m in mappingsElement.EnumerateArray())
                {
                    config.Mappings.Add(new FieldMapping
                    {
                        MappingId = GetJsonString(m, "mapping_id") ?? Guid.NewGuid().ToString(),
                        FieldId = GetJsonString(m, "form_field_id") ?? GetJsonString(m, "field_id") ?? "",
                        SourceType = ParseSourceType(GetJsonString(m, "source_type")),
                        SheetName = GetJsonString(m, "sheet_name"),
                        ColumnName = GetJsonString(m, "column_name"),
                        RowIndex = GetJsonInt(m, "row_index"),
                        MetadataKeyPath = GetJsonString(m, "metadata_key") ?? GetJsonString(m, "metadata_key_path"),
                        Transformation = GetJsonString(m, "transformation"),
                        FormatString = GetJsonString(m, "format_string"),
                        DefaultValue = GetJsonString(m, "default_value"),
                        Condition = GetJsonString(m, "condition"),
                        Notes = GetJsonString(m, "notes")
                    });
                }
            }

            return config;
        }
        catch
        {
            return null;
        }
    }

    private static JobDataSource ParseSourceType(string? sourceType)
    {
        if (string.IsNullOrEmpty(sourceType)) return JobDataSource.Output;
        return sourceType.ToLowerInvariant() switch
        {
            "input" => JobDataSource.Input,
            "output" => JobDataSource.Output,
            "metadata" => JobDataSource.Metadata,
            "computed" => JobDataSource.Computed,
            _ => JobDataSource.Output
        };
    }

    private static string? GetJsonString(JsonElement el, string prop)
    {
        if (el.TryGetProperty(prop, out var val) && val.ValueKind == JsonValueKind.String)
            return val.GetString();
        return null;
    }

    private static bool GetJsonBool(JsonElement el, string prop, bool defaultVal = false)
    {
        if (el.TryGetProperty(prop, out var val))
        {
            if (val.ValueKind == JsonValueKind.True) return true;
            if (val.ValueKind == JsonValueKind.False) return false;
        }
        return defaultVal;
    }

    private static int? GetJsonInt(JsonElement el, string prop)
    {
        if (el.TryGetProperty(prop, out var val))
        {
            if (val.ValueKind == JsonValueKind.Number) return val.GetInt32();
            if (val.ValueKind == JsonValueKind.Null) return null;
        }
        return null;
    }

    private static List<string> GetJsonStringArray(JsonElement el, string prop)
    {
        var result = new List<string>();
        if (el.TryGetProperty(prop, out var val) && val.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in val.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String)
                    result.Add(item.GetString()!);
            }
        }
        return result;
    }

    private static void SaveFillablePdfToDisk(byte[] fillableBytes, string originalFileName, ILogger logger)
    {
        try
        {
            var templateDirs = new[]
            {
                Path.Combine(AppContext.BaseDirectory, "data", "templates"),
                Path.Combine(Directory.GetCurrentDirectory(), "src", "CalEngine.Api", "data", "templates"),
                Path.Combine(Directory.GetCurrentDirectory(), "dotnet", "src", "CalEngine.Api", "data", "templates")
            };

            // Prefix with "fillable_" to avoid overwriting the original PDF
            var saveFileName = originalFileName.StartsWith("fillable_", StringComparison.OrdinalIgnoreCase)
                ? originalFileName
                : "fillable_" + originalFileName;

            foreach (var dir in templateDirs)
            {
                if (Directory.Exists(dir) || Directory.Exists(Path.GetDirectoryName(dir)))
                {
                    Directory.CreateDirectory(dir);
                    var savePath = Path.Combine(dir, saveFileName);
                    File.WriteAllBytes(savePath, fillableBytes);
                    logger.LogInformation("Fillable PDF saved to {Path}", savePath);
                    return;
                }
            }

            logger.LogWarning("Could not find a suitable templates directory to save fillable PDF.");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to save fillable PDF to disk (non-fatal).");
        }
    }
}
