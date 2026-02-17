using System.Linq;
using System.Text.Json;
using CalEngine.Domain.Entities;
using CalEngine.Domain.Entities.RdTax;
using CalEngine.Infrastructure.Pdf;

public static class Program
{
    public static int Main(string[] args)
    {
    var jsonPath = args.Length > 0 ? args[0] : @"c:\\Users\\E085395\\source\\repos\\MemCal\\examples\\response_1771001384493.json";
    if (!File.Exists(jsonPath))
    {
        Console.Error.WriteLine($"JSON file not found: {jsonPath}");
        return 1;
    }

    List<JobOutputData> outputs;
    try
    {
        outputs = ParseJobOutputs(jsonPath);
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"Failed to parse JSON: {ex.Message}");
        return 1;
    }

    var taxpayerInfo = new Dictionary<string, object>
    {
        ["taxpayer_name"] = "BioStart Labs Inc",
        ["legal_name"] = "BioStart Labs Inc",
        ["ein"] = "23-4567890",
        ["taxpayer_ein"] = "23-4567890",
        ["tax_year"] = 2024,
        ["controlled_group_member"] = false,
        ["reduced_credit_election"] = false
    };

    var formData = Form6765Data.FromJobOutput(outputs, taxpayerInfo, referenceNumber: "Model002");

    var repoRoot = FindRepoRoot();
    if (repoRoot is null)
    {
        Console.Error.WriteLine("Unable to locate repository root.");
        return 1;
    }

    var templatePath = Path.Combine(repoRoot, "src", "Memcal.Api", "data", "templates", "f6765.pdf");
    if (!File.Exists(templatePath))
    {
        Console.Error.WriteLine($"Template not found: {templatePath}");
        return 1;
    }

    var pdfService = new PdfService();

    // Dump template field names up front for troubleshooting and mapping work.
    try
    {
        var templateBytes = File.ReadAllBytes(templatePath);
        var templateFields = pdfService.ExtractFormFields(templateBytes);
        Console.WriteLine($"Template field count: {templateFields.Count}");
        foreach (var field in templateFields.Take(25))
        {
            Console.WriteLine($"Template field {field.PdfFieldName} ({field.FieldType})");
        }
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"Failed to inspect template fields: {ex.Message}");
    }

    try
    {
        // Generate using FillablePdf approach instead of template merging
        var flatPdfBytes = File.ReadAllBytes(templatePath);
        var fieldPositions = PdfService.GetForm6765FieldPositions();
        var fillableTemplate = pdfService.CreateFillablePdf(flatPdfBytes, fieldPositions);
        
        // Now fill the freshly-created fillable template
        var fieldValues = new Dictionary<string, string>
        {
            ["taxpayer_name"] = formData.TaxpayerName,
            ["identifying_number"] = FormatEin(formData.TaxpayerEin),
            ["tax_year"] = formData.TaxYear.ToString(),
            ["line_1"] = FormatCurrency(formData.Line1),
            ["line_2"] = FormatCurrency(formData.Line2),
            ["line_3"] = FormatCurrency(formData.Line3),
            ["line_5"] = FormatCurrency(formData.Line5),
            ["line_6"] = FormatPercentage(formData.Line6),
            ["line_7"] = FormatCurrency(formData.Line7),
            ["line_20"] = FormatCurrency(formData.Line20),
            ["line_21"] = FormatCurrency(formData.Line21),
            ["line_42"] = FormatCurrency(formData.Line42),
            ["line_43"] = FormatCurrency(formData.Line43),
            ["line_44"] = FormatCurrency(formData.Line44),
            ["line_45"] = FormatCurrency(formData.Line45),
            ["line_48"] = FormatCurrency(formData.Line48)
        };
        
        var pdfBytes = pdfService.FillPdfTemplate(fillableTemplate, fieldValues);

        var outputDir = Path.Combine(repoRoot, "generated-pdfs");
        Directory.CreateDirectory(outputDir);
        var outputPath = Path.Combine(outputDir, $"Form6765_{formData.ReferenceNumber}_{DateTime.UtcNow:yyyyMMddHHmmss}.pdf");
        File.WriteAllBytes(outputPath, pdfBytes);

        Console.WriteLine($"Generated PDF: {outputPath}");

        // Dump a quick preview of the first few field values for validation.
        var fields = pdfService.ExtractFormFields(pdfBytes);
        foreach (var field in fields.Take(25))
        {
            Console.WriteLine($"Field {field.PdfFieldName}: '{field.CurrentValue}'");
        }
        return 0;
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"Failed to generate PDF: {ex.Message}");
        Console.Error.WriteLine(ex.ToString());
        return 1;
    }
}
    private static List<JobOutputData> ParseJobOutputs(string jsonPath)
    {
        using var stream = File.OpenRead(jsonPath);
        using var document = JsonDocument.Parse(stream);
        if (!document.RootElement.TryGetProperty("sheets", out var sheetsElement) || sheetsElement.ValueKind != JsonValueKind.Array)
            throw new InvalidOperationException("JSON missing 'sheets' array.");

        var outputs = new List<JobOutputData>();
        foreach (var sheetElement in sheetsElement.EnumerateArray())
        {
            var sheetName = sheetElement.GetProperty("sheet").GetString() ?? string.Empty;
            var rows = new List<Dictionary<string, object?>>();
            foreach (var rowElement in sheetElement.GetProperty("rows").EnumerateArray())
            {
                rows.Add(ParseRow(rowElement));
            }

            var rowCount = sheetElement.TryGetProperty("row_count", out var rowCountElement) && rowCountElement.TryGetInt32(out var rc)
                ? rc
                : rows.Count;

            outputs.Add(new JobOutputData
            {
                SheetName = sheetName,
                Rows = rows,
                RowCount = rowCount
            });
        }

        return outputs;
    }

    private static Dictionary<string, object?> ParseRow(JsonElement rowElement)
    {
        var dict = new Dictionary<string, object?>();
        foreach (var property in rowElement.EnumerateObject())
        {
            dict[property.Name] = ConvertJsonValue(property.Value);
        }
        return dict;
    }

    private static object? ConvertJsonValue(JsonElement value)
    {
        return value.ValueKind switch
        {
            JsonValueKind.Undefined => null,
            JsonValueKind.Null => null,
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.TryGetDecimal(out var dec) ? dec : value.GetDouble(),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Object => JsonSerializer.Deserialize<Dictionary<string, object?>>(value.GetRawText()),
            JsonValueKind.Array => JsonSerializer.Deserialize<List<object?>>(value.GetRawText()),
            _ => value.GetRawText()
        };
    }

    private static string? FindRepoRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (Directory.Exists(Path.Combine(current.FullName, "src", "Memcal.Api")))
                return current.FullName;
            current = current.Parent;
        }
        return null;
    }

    private static string FormatCurrency(decimal amount)
    {
        return amount == 0 ? "0" : amount.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
    }

    private static string FormatPercentage(decimal amount)
    {
        return amount.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
    }

    private static string FormatEin(string ein)
    {
        ein = ein.Replace("-", "").Replace(" ", "");
        return ein.Length == 9 ? $"{ein[..2]}-{ein[2..]}" : ein;
    }
}
