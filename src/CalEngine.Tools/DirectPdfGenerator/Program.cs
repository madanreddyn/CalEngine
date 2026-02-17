using CalEngine.Domain.Entities;
using CalEngine.Domain.Entities.RdTax;
using System.Text.Json;
using Syncfusion.Pdf;
using Syncfusion.Pdf.Graphics;
using Syncfusion.Pdf.Interactive;
using System.Drawing;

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

        try
        {
            // Use Syncfusion PDF to generate PDF from scratch
            var doc = new PdfDocument();
            doc.DocumentInformation.Creator = "Memcal";
            doc.DocumentInformation.Title = "IRS Form 6765 - Credit for Increasing Research Activities";
            doc.PageSettings.Size = PdfPageSize.Letter;
            doc.PageSettings.Margins.All = 0;

            var page1 = doc.Pages.Add();
            var page2 = doc.Pages.Add();
            var page3 = doc.Pages.Add();

            var font = new PdfStandardFont(PdfFontFamily.Helvetica, 9f);
            var font10 = new PdfStandardFont(PdfFontFamily.Helvetica, 10f);

            // Page 1 - Header
            AddTextField(doc, page1, "taxpayer_name", 36, 78, 340, 16, formData.TaxpayerName, font10);
            AddTextField(doc, page1, "identifying_number", 420, 78, 156, 16, FormatEin(formData.TaxpayerEin), font10);
            AddTextField(doc, page1, "tax_year", 420, 96, 156, 12, formData.TaxYear.ToString(), font10);

            // Page 1 - Section A (Lines 1-13)
            const float amtX = 432f;
            const float lineSpacing = 21f;
            float sectionAStartY = 170f;

            AddNumericField(doc, page1, "line_1", amtX, sectionAStartY + 0 * lineSpacing, 143, 14, formData.Line1, font);
            AddNumericField(doc, page1, "line_2", amtX, sectionAStartY + 1 * lineSpacing, 143, 14, formData.Line2, font);
            AddNumericField(doc, page1, "line_3", amtX, sectionAStartY + 2 * lineSpacing, 143, 14, formData.Line3, font);
            AddNumericField(doc, page1, "line_4", amtX, sectionAStartY + 3 * lineSpacing, 143, 14, formData.Line4, font);
            AddNumericField(doc, page1, "line_5", amtX, sectionAStartY + 4 * lineSpacing, 143, 14, formData.Line5, font);
            AddNumericField(doc, page1, "line_6", amtX, sectionAStartY + 5 * lineSpacing, 143, 14, formData.Line6, font);
            AddNumericField(doc, page1, "line_7", amtX, sectionAStartY + 6 * lineSpacing, 143, 14, formData.Line7, font);
            AddNumericField(doc, page1, "line_8", amtX, sectionAStartY + 7 * lineSpacing, 143, 14, formData.Line8, font);
            AddNumericField(doc, page1, "line_9", amtX, sectionAStartY + 8 * lineSpacing, 143, 14, formData.Line9, font);
            AddNumericField(doc, page1, "line_10", amtX, sectionAStartY + 9 * lineSpacing, 143, 14, formData.Line10, font);
            AddNumericField(doc, page1, "line_11", amtX, sectionAStartY + 10 * lineSpacing, 143, 14, formData.Line11, font);
            AddNumericField(doc, page1, "line_12", amtX, sectionAStartY + 11 * lineSpacing, 143, 14, formData.Line12, font);
            AddNumericField(doc, page1, "line_13", amtX, sectionAStartY + 12 * lineSpacing, 143, 14, formData.Line13, font);

            // Page 1 - Section B (Lines 14-21)
            float sectionBStartY = 455f;
            AddNumericField(doc, page1, "line_14", amtX, sectionBStartY + 0 * lineSpacing, 143, 14, formData.Line14, font);
            AddNumericField(doc, page1, "line_15", amtX, sectionBStartY + 1 * lineSpacing, 143, 14, formData.Line15, font);
            AddNumericField(doc, page1, "line_16", amtX, sectionBStartY + 2 * lineSpacing, 143, 14, formData.Line16, font);
            AddNumericField(doc, page1, "line_17", amtX, sectionBStartY + 3 * lineSpacing, 143, 14, formData.Line17, font);
            AddNumericField(doc, page1, "line_18", amtX, sectionBStartY + 4 * lineSpacing, 143, 14, formData.Line18, font);
            AddNumericField(doc, page1, "line_19", amtX, sectionBStartY + 5 * lineSpacing, 143, 14, formData.Line19, font);
            AddNumericField(doc, page1, "line_20", amtX, sectionBStartY + 6 * lineSpacing, 143, 14, formData.Line20, font);
            AddNumericField(doc, page1, "line_21", amtX, sectionBStartY + 7 * lineSpacing, 143, 14, formData.Line21, font);

            // Page 2 - Section B continued (Lines 22-26)
            float page2StartY = 56f;
            AddNumericField(doc, page2, "line_22", amtX, page2StartY + 0 * lineSpacing, 143, 14, formData.Line22, font);
            AddNumericField(doc, page2, "line_23", amtX, page2StartY + 1 * lineSpacing, 143, 14, formData.Line23, font);
            AddNumericField(doc, page2, "line_24", amtX, page2StartY + 2 * lineSpacing, 143, 14, formData.Line24, font);
            AddNumericField(doc, page2, "line_25", amtX, page2StartY + 3 * lineSpacing, 143, 14, formData.Line25, font);
            AddNumericField(doc, page2, "line_26", amtX, page2StartY + 4 * lineSpacing, 143, 14, formData.Line26, font);

            // Page 2 - Section C (Lines 27-32)
            float sectionCStartY = 215f;
            AddNumericField(doc, page2, "line_27", amtX, sectionCStartY + 0 * lineSpacing, 143, 14, formData.Line27, font);
            AddNumericField(doc, page2, "line_28", amtX, sectionCStartY + 1 * lineSpacing, 143, 14, formData.Line28, font);
            AddNumericField(doc, page2, "line_29", amtX, sectionCStartY + 2 * lineSpacing, 143, 14, formData.Line29, font);
            AddNumericField(doc, page2, "line_30", amtX, sectionCStartY + 3 * lineSpacing, 143, 14, formData.Line30, font);
            AddNumericField(doc, page2, "line_31", amtX, sectionCStartY + 4 * lineSpacing, 143, 14, formData.Line31, font);
            AddNumericField(doc, page2, "line_32", amtX, sectionCStartY + 5 * lineSpacing, 143, 14, formData.Line32, font);

            // Page 2 - Section D (Lines 34-41)
            float sectionDStartY = 390f;
            AddNumericField(doc, page2, "line_34", amtX, sectionDStartY + 2 * lineSpacing, 143, 14, formData.Line34, font);
            AddNumericField(doc, page2, "line_35", amtX, sectionDStartY + 3 * lineSpacing, 143, 14, formData.Line35, font);
            AddNumericField(doc, page2, "line_36", amtX, sectionDStartY + 4 * lineSpacing, 143, 14, formData.Line36, font);
            AddNumericField(doc, page2, "line_38", amtX, sectionDStartY + 6 * lineSpacing, 143, 14, formData.Line38, font);
            AddNumericField(doc, page2, "line_41_amount", amtX, sectionDStartY + 9 * lineSpacing, 143, 14, formData.Line41Amount, font);

            // Page 3 - Section F (Lines 42-48)
            float page3Y = 56f;
            float sectionFStartY = page3Y + 30;
            AddNumericField(doc, page3, "line_42", amtX, sectionFStartY + 0 * lineSpacing, 143, 14, formData.Line42, font);
            AddNumericField(doc, page3, "line_43", amtX, sectionFStartY + 1 * lineSpacing, 143, 14, formData.Line43, font);
            AddNumericField(doc, page3, "line_44", amtX, sectionFStartY + 2 * lineSpacing, 143, 14, formData.Line44, font);
            AddNumericField(doc, page3, "line_45", amtX, sectionFStartY + 3 * lineSpacing, 143, 14, formData.Line45, font);
            AddNumericField(doc, page3, "line_46", amtX, sectionFStartY + 4 * lineSpacing, 143, 14, formData.Line46, font);
            AddNumericField(doc, page3, "line_47", amtX, sectionFStartY + 5 * lineSpacing, 143, 14, formData.Line47, font);
            AddNumericField(doc, page3, "line_48", amtX, sectionFStartY + 6 * lineSpacing, 143, 14, formData.Line48, font);

            // Output PDF
            var outputDir = Path.Combine(repoRoot, "generated-pdfs");
            Directory.CreateDirectory(outputDir);
            var outputPath = Path.Combine(outputDir, $"Form6765_{formData.TaxpayerName}_{formData.TaxYear}.pdf");

            using var stream = new FileStream(outputPath, FileMode.Create, FileAccess.Write);
            doc.Save(stream);
            doc.Close(true);

            Console.WriteLine($"Generated PDF: {outputPath}");
            Console.WriteLine($"File size: {new FileInfo(outputPath).Length:N0} bytes");
            Console.WriteLine($"\nForm 6765 Summary:");
            Console.WriteLine($"  Taxpayer: {formData.TaxpayerName}");
            Console.WriteLine($"  EIN: {FormatEin(formData.TaxpayerEin)}");
            Console.WriteLine($"  Tax Year: {formData.TaxYear}");
            Console.WriteLine($"  Total QRE (Line 5): {formData.Line5:C}");
            Console.WriteLine($"  Regular Credit (Line 13): {formData.Line13:C}");
            Console.WriteLine($"  ASC Credit (Line 26): {formData.Line26:C}");

            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Failed to generate PDF: {ex.Message}");
            Console.Error.WriteLine(ex.ToString());
            return 1;
        }
    }

    private static void AddTextField(PdfDocument doc, PdfPage page, string name, float x, float y, float width, float height, string value, PdfFont font)
    {
        var field = new PdfTextBoxField(page, name);
        field.Bounds = new RectangleF(x, y, width, height);
        field.Text = value ?? string.Empty;
        field.Font = font;
        doc.Form.Fields.Add(field);
    }

    private static void AddNumericField(PdfDocument doc, PdfPage page, string name, float x, float y, float width, float height, decimal value, PdfFont font)
    {
        var field = new PdfTextBoxField(page, name);
        field.Bounds = new RectangleF(x, y, width, height);
        field.Text = value == 0 ? "0" : value.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
        field.Font = font;
        doc.Form.Fields.Add(field);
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

    private static string FormatEin(string ein)
    {
        ein = ein.Replace("-", "").Replace(" ", "");
        return ein.Length == 9 ? $"{ein[..2]}-{ein[2..]}" : ein;
    }
}
