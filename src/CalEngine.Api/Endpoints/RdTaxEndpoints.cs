using System.Text.RegularExpressions;
using ClosedXML.Excel;
using CalEngine.Application.Commands;
using CalEngine.Domain.Entities;
using CalEngine.Domain.Entities.Form6765;
using CalEngine.Domain.Entities.RdTax;
using CalEngine.Domain.Interfaces;
using CalEngine.Infrastructure.Pdf;
using CalEngine.Infrastructure.Services;
using CalEngine.Infrastructure.Storage;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi.Models;

namespace CalEngine.Api.Endpoints;

public static class RdTaxEndpoints
{
    public static void MapRdTaxEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/v2/rd-tax").WithTags("R&D Tax Credit");

        group.MapGet("/template/info", (IModelRegistry modelRegistry) =>
        {
            var model = modelRegistry.Get("Model002");
            if (model is null) return Results.NotFound(new { detail = "Model002 not found" });

            return Results.Ok(new
            {
                model_id = model.ModelId,
                name = model.Name,
                description = model.Description,
                version = model.Version,
                input_sheets = model.InputSheets.Select(s => new
                {
                    name = s.Name, title = s.Title, description = s.Description,
                    has_multiple_rows = s.HasMultipleRows,
                    column_count = s.Columns.Count
                }),
                output_sheets = model.OutputSheets.Select(s => new
                {
                    name = s.Name, title = s.Title, description = s.Description
                }),
                formulas = model.Formulas.Select(f => new
                {
                    name = f.Name, expression = f.Expression, level = f.Level,
                    output_column = f.OutputColumn, description = f.Description
                })
            });
        });

        group.MapGet("/formulas", (IModelRegistry modelRegistry) =>
        {
            var model = modelRegistry.Get("Model002");
            if (model is null) return Results.NotFound(new { detail = "Model002 not found" });

            return Results.Ok(new
            {
                model_id = "Model002",
                formulas = model.Formulas.Select(f => new
                {
                    name = f.Name,
                    expression = f.Expression,
                    level = f.Level,
                    output_column = f.OutputColumn,
                    description = f.Description,
                    group_by = f.GroupBy
                }),
                calculation_methods = new[]
                {
                    new { method = "Regular", description = "Section 41(a) - 20% of excess QRE over base amount", rate = "20%" },
                    new { method = "ASC", description = "Section 41(c)(4) - 14% of excess over 50% of 3-year average", rate = "14%" }
                }
            });
        });

        group.MapPost("/validate", async (HttpRequest request, IModelRegistry modelRegistry, Application.Interfaces.IProcessorFactory processorFactory) =>
        {
            var model = modelRegistry.Get("Model002");
            if (model is null) return Results.NotFound(new { detail = "Model002 not found" });

            var form = await request.ReadFormAsync();
            var file = form.Files.GetFile("file");
            if (file is null) return Results.BadRequest(new { detail = "File is required" });

            using var ms = new MemoryStream();
            await file.CopyToAsync(ms);

            var processor = processorFactory.GetProcessor(model);
            var errors = processor.ValidateInput(ms.ToArray());

            return Results.Ok(new { valid = errors.Count == 0, errors });
        }).DisableAntiforgery()
        .WithOpenApi(operation =>
        {
            operation.Summary = "Validate an Excel file against Model002 schema";
            operation.RequestBody = new OpenApiRequestBody
            {
                Required = true,
                Description = "Excel file to validate",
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
                                    Description = "Excel file with input data (.xlsx)"
                                }
                            }
                        }
                    }
                }
            };
            return operation;
        });

        // Formula Reference endpoint
        group.MapGet("/formula-reference", () =>
        {
            var formulas = FormulaReferenceService.GetAll();
            var categories = FormulaReferenceService.GetCategories();
            return Results.Ok(new { formulas, total = formulas.Count, categories });
        });

        group.MapGet("/formula-reference/{name}", (string name) =>
        {
            var formula = FormulaReferenceService.GetAll()
                .FirstOrDefault(f => f.FormulaName.Contains(name, StringComparison.OrdinalIgnoreCase));
            return formula is not null
                ? Results.Ok(new { success = true, formula })
                : Results.NotFound(new { message = $"Formula '{name}' not found" });
        });

        // ── Template-to-Model Conversion ─────────────────────────────────────
        // Matches Python's POST /rd-tax/template-to-model
        group.MapPost("/template-to-model", async (
            HttpRequest request,
            [FromQuery] string model_id,
            [FromQuery] string model_name,
            [FromQuery] string? description,
            [FromQuery] string processor_type = "generic") =>
        {
            var form = await request.ReadFormAsync();
            var file = form.Files.GetFile("file");
            if (file is null)
                return Results.BadRequest(new { detail = "File is required. Upload an Excel template." });

            if (!file.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase) &&
                !file.FileName.EndsWith(".xls", StringComparison.OrdinalIgnoreCase))
                return Results.BadRequest(new { detail = "Invalid file format. Please upload an Excel file (.xlsx)" });

            try
            {
                using var ms = new MemoryStream();
                await file.CopyToAsync(ms);
                ms.Position = 0;

                using var workbook = new XLWorkbook(ms);
                var inputSheets = new List<SheetDefinition>();
                var outputSheets = new List<SheetDefinition>();
                var formulas = new List<FormulaDefinition>();

                foreach (var ws in workbook.Worksheets)
                {
                    bool isInput = ws.Name.StartsWith("I_");
                    bool isOutput = ws.Name.StartsWith("O_");
                    if (!isInput && !isOutput) continue;

                    var title = ws.Cell(1, 1).GetString();
                    if (string.IsNullOrWhiteSpace(title)) title = ws.Name;
                    var sheetDesc = ws.Cell(2, 1).GetString();

                    // Extract column headers from row 4
                    var headers = new List<string>();
                    for (int col = 1; col <= ws.ColumnCount(); col++)
                    {
                        var header = ws.Cell(4, col).GetString();
                        if (string.IsNullOrWhiteSpace(header)) break;
                        headers.Add(header);
                    }

                    var columns = new List<ColumnDefinition>();
                    for (int i = 0; i < headers.Count; i++)
                    {
                        var colName = ToSnakeCase(headers[i]);
                        if (string.IsNullOrEmpty(colName)) continue;

                        var sampleValues = new List<object?>();
                        for (int row = 5; row <= Math.Min(14, ws.RowCount()); row++)
                        {
                            var cell = ws.Cell(row, i + 1);
                            if (!cell.IsEmpty()) sampleValues.Add(GetCellValue(cell));
                        }

                        columns.Add(new ColumnDefinition
                        {
                            Name = colName,
                            DataType = InferType(sampleValues),
                            Required = i < 2 && isInput,
                            Description = headers[i]
                        });
                    }

                    int dataRows = 0;
                    for (int row = 5; row <= ws.RowCount(); row++)
                    {
                        bool hasData = false;
                        for (int col = 1; col <= headers.Count; col++)
                        {
                            if (!ws.Cell(row, col).IsEmpty()) { hasData = true; break; }
                        }
                        if (hasData) dataRows++;
                    }

                    var sheetDef = new SheetDefinition
                    {
                        Name = ws.Name,
                        Title = title,
                        Description = sheetDesc ?? "",
                        Columns = columns,
                        IsInput = isInput,
                        HasMultipleRows = dataRows > 1
                    };

                    if (isInput) inputSheets.Add(sheetDef);
                    else outputSheets.Add(sheetDef);
                }

                // Check for formula reference sheet
                var formulaSheet = workbook.Worksheets
                    .FirstOrDefault(w => w.Name is "O_FormulaReference" or "O_FormulaReference1");
                if (formulaSheet is not null)
                {
                    for (int row = 4; row <= formulaSheet.RowCount(); row++)
                    {
                        var fName = formulaSheet.Cell(row, 1).GetString();
                        var fDesc = formulaSheet.Cell(row, 2).GetString();
                        var fExpr = formulaSheet.Cell(row, 4).GetString();

                        if (!string.IsNullOrWhiteSpace(fName) && !string.IsNullOrWhiteSpace(fExpr))
                        {
                            var snakeName = ToSnakeCase(fName);
                            formulas.Add(new FormulaDefinition
                            {
                                Name = snakeName,
                                Expression = fExpr.Length > 200 ? fExpr[..200] : fExpr,
                                Level = "table",
                                Description = (fDesc?.Length > 500 ? fDesc[..500] : fDesc) ?? "",
                                OutputColumn = snakeName
                            });
                        }
                    }
                }

                var modelCommand = new CreateModelCommand(
                    ModelId: model_id,
                    Name: model_name,
                    Version: "1.0.0",
                    Description: description ?? $"Model generated from {file.FileName}",
                    ProcessorType: processor_type,
                    Tags: new List<string>(),
                    InputSheets: inputSheets,
                    Formulas: formulas,
                    OutputSheets: outputSheets,
                    MaxRows: null
                );

                return Results.Ok(new
                {
                    success = true,
                    message = $"Successfully converted template with {inputSheets.Count} input sheets and {outputSheets.Count} output sheets",
                    model = modelCommand,
                    summary = new
                    {
                        inputSheets = inputSheets.Count,
                        outputSheets = outputSheets.Count,
                        formulasFound = formulas.Count
                    }
                });
            }
            catch (Exception ex)
            {
                return Results.Problem(detail: $"Error converting template: {ex.Message}", statusCode: 500);
            }
        }).DisableAntiforgery()
        .WithOpenApi(operation =>
        {
            operation.Summary = "Convert an Excel template into a Memcal model definition";
            operation.Description =
                "Upload an Excel template file (.xlsx) to auto-generate a model definition " +
                "with input/output sheets, columns, and formulas extracted from the template.";
            operation.RequestBody = new OpenApiRequestBody
            {
                Required = true,
                Description = "Excel template file to convert",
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
                                    Description = "Excel template file (.xlsx)"
                                }
                            }
                        }
                    }
                }
            };
            return operation;
        });

        // ── Form 6765 PDF generation (supports config-based and legacy modes) ──
        group.MapGet("/form6765/{referenceNumber}/pdf", (
            IJobStore jobStore,
            PdfService pdfService,
            Form6765MappingStore mappingStore,
            PdfTemplateStore templateStore,
            ILogger<PdfService> logger,
            string referenceNumber,
            [FromQuery] string? configId,
            [FromQuery] string? templateId) =>
        {
            var job = jobStore.GetByReference(referenceNumber);
            if (job is null)
                return Results.NotFound(new { message = $"Job '{referenceNumber}' not found" });
            if (job.Status != Domain.Enums.JobStatus.Completed)
                return Results.BadRequest(new { message = $"Job not completed. Current status: {job.Status}" });
            if (job.ModelId != "Model002")
                return Results.BadRequest(new { message = $"Job is not an R&D Tax Credit calculation. Model: {job.ModelId}" });

            try
            {
                // Resolve PDF template bytes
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
                    var defaultPath = ResolveDefaultF6765Path();
                    if (defaultPath is null)
                        return Results.Problem(detail: "Default PDF template not found.", statusCode: 500);
                    pdfTemplate = File.ReadAllBytes(defaultPath);
                    templateName = Path.GetFileName(defaultPath);
                }

                if (pdfTemplate.Length == 0)
                    return Results.Problem(detail: "Resolved PDF template is empty.", statusCode: 500);

                // Resolve mapping config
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
                    // Config-based generation (preferred path)
                    logger.LogInformation(
                        "Generating Form 6765 PDF for {ReferenceNumber} using config={ConfigId}, template={Template}",
                        referenceNumber, config.ConfigId, templateName);

                    pdfBytes = pdfService.GeneratePdfFromConfig(pdfTemplate, config, job);

                    logger.LogInformation("Form 6765 PDF generated for {ReferenceNumber}, {PdfSize} bytes (config-based)",
                        referenceNumber, pdfBytes.Length);
                }
                else
                {
                    // Legacy Form6765Data-based generation (fallback)
                    logger.LogInformation("Generating Form 6765 PDF for {ReferenceNumber} (legacy mode)", referenceNumber);

                    var formData = Form6765Data.FromJobOutput(job.OutputData, job.Metadata, referenceNumber);

                    // Enrich from input data if available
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

                    pdfBytes = pdfService.GenerateForm6765PdfFromTemplate(formData);

                    logger.LogInformation("Form 6765 PDF generated for {ReferenceNumber}, {PdfSize} bytes, FinalCredit={FinalCredit}",
                        referenceNumber, pdfBytes.Length, formData.FinalCredit);
                }

                return Results.File(pdfBytes, "application/pdf", $"Form6765_{referenceNumber}.pdf");
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to generate Form 6765 PDF for {ReferenceNumber}", referenceNumber);
                return Results.Problem(detail: $"Error generating Form 6765 PDF: {ex.Message}", statusCode: 500);
            }
        });

        // ── Form 6765 preview (all sections as JSON) ─────────────────────────
        group.MapGet("/form6765/{referenceNumber}/preview", (IJobStore jobStore, string referenceNumber) =>
        {
            var job = jobStore.GetByReference(referenceNumber);
            if (job is null)
                return Results.NotFound(new { message = $"Job '{referenceNumber}' not found" });
            if (job.Status != Domain.Enums.JobStatus.Completed)
                return Results.BadRequest(new { message = $"Job not completed. Current status: {job.Status}" });
            if (job.ModelId != "Model002")
                return Results.BadRequest(new { message = $"Not an R&D Tax Credit calculation. Model: {job.ModelId}" });

            var d = Form6765Data.FromJobOutput(job.OutputData, job.Metadata, referenceNumber);

            return Results.Ok(new
            {
                reference_number = referenceNumber,
                taxpayer = new { name = d.TaxpayerName, ein = d.TaxpayerEin, tax_year = d.TaxYear },
                section_a = new { d.Line1, d.Line2, d.Line3, d.Line4, d.Line5, d.Line6, d.Line7, d.Line8, d.Line9, d.Line10, d.Line11, d.Line12, line_13_credit = d.Line13 },
                section_b = new { d.Line14, d.Line15, d.Line16, d.Line17, d.Line18, d.Line19, d.Line20, d.Line21, d.Line22, d.Line23, d.Line24, d.Line25, line_26_credit = d.Line26 },
                section_c = new { d.Line27, d.Line28, d.Line29, d.Line30, d.Line31, d.Line32 },
                section_f = new { line_42_wages = d.Line42, line_43_supplies = d.Line43, line_44_computer = d.Line44, line_45_contract = d.Line45, line_46_basic = d.Line46, line_47_total = d.Line47, line_48_total_qre = d.Line48 },
                summary = new { method_used = d.MethodUsed, final_credit = d.FinalCredit, election_280c = d.Election280C },
                generated_at = DateTime.UtcNow,
            });
        });
    }

    private static string? ResolveDefaultF6765Path()
    {
        var baseDirs = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "data", "templates"),
            Path.Combine(Directory.GetCurrentDirectory(), "data", "templates"),
            Path.Combine(Directory.GetCurrentDirectory(), "src", "Memcal.Api", "data", "templates"),
            Path.Combine(Directory.GetCurrentDirectory(), "dotnet", "src", "Memcal.Api", "data", "templates")
        };

        // Prefer the fillable version if available; fall back to the original
        foreach (var dir in baseDirs)
        {
            var fillable = Path.Combine(dir, "fillable_f6765.pdf");
            if (File.Exists(fillable) && new FileInfo(fillable).Length > 0)
                return fillable;
            var original = Path.Combine(dir, "f6765.pdf");
            if (File.Exists(original) && new FileInfo(original).Length > 0)
                return original;
        }

        return null;
    }

    private static string ToSnakeCase(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "";
        name = Regex.Replace(name, @"[^\w\s]", "");
        name = Regex.Replace(name.Trim(), @"\s+", "_");
        name = Regex.Replace(name, @"_+", "_");
        return name.ToLowerInvariant();
    }

    private static string InferType(List<object?> values)
    {
        foreach (var val in values)
        {
            if (val is null) continue;
            if (val is bool) return "BOOLEAN";
            if (val is int or long) return "INT";
            if (val is double or float or decimal) return "FLOAT";
            if (val is DateTime) return "DATETIME";
            var s = val.ToString()?.ToLowerInvariant() ?? "";
            if (s is "true" or "false" or "yes" or "no") return "BOOLEAN";
            if (Regex.IsMatch(s, @"^\d{4}-\d{2}-\d{2}")) return "DATE";
            if (Regex.IsMatch(s, @"^-?\d+$")) return "INT";
            if (Regex.IsMatch(s, @"^-?\d+\.?\d*$")) return "FLOAT";
        }
        return "STRING";
    }

    private static object GetCellValue(IXLCell cell)
    {
        if (cell.DataType == XLDataType.Number) return cell.GetDouble();
        if (cell.DataType == XLDataType.DateTime) return cell.GetDateTime();
        if (cell.DataType == XLDataType.Boolean) return cell.GetBoolean();
        return cell.GetString();
    }
}
