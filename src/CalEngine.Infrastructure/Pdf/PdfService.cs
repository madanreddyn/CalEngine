using System;
using System.Linq;
using CalEngine.Domain.Entities;
using CalEngine.Domain.Entities.Form6765;
using CalEngine.Domain.Entities.RdTax;
using CalEngine.Domain.Enums;
using Syncfusion.Pdf;
using Syncfusion.Pdf.Graphics;
using Syncfusion.Pdf.Parsing;
using Syncfusion.Pdf.Interactive;

namespace CalEngine.Infrastructure.Pdf;

/// <summary>
/// Generates IRS Form 6765 PDF documents using a PDF template (AcroForm).
/// </summary>
public class PdfService
{
    private const string DefaultTemplatePath = @"C:\Users\E085395\source\repos\MemCal\f6765.pdf";
    private const string TemplateFileName = "f6765.pdf";

    // ── PDF Field Extraction ─────────────────────────────────────────────────

    /// <summary>
    /// Extract all fillable AcroForm fields from a PDF byte array.
    /// </summary>
    public List<PdfFormField> ExtractFormFields(byte[] pdfContent)
    {
        if (pdfContent is null || pdfContent.Length == 0)
            return new List<PdfFormField>();

        var fields = new List<PdfFormField>();
        using var document = new PdfLoadedDocument(pdfContent);

        if (document.Form?.Fields is null || document.Form.Fields.Count == 0)
            return fields;

        for (int i = 0; i < document.Form.Fields.Count; i++)
        {
            var field = document.Form.Fields[i];

            var fieldType = field switch
            {
                PdfLoadedCheckBoxField => "checkbox",
                PdfLoadedRadioButtonListField => "radio",
                PdfLoadedComboBoxField or PdfLoadedListBoxField => "dropdown",
                PdfLoadedSignatureField => "signature",
                _ => "text"
            };

            string? currentValue = field switch
            {
                PdfLoadedTextBoxField tf => tf.Text,
                PdfLoadedCheckBoxField cb => cb.Checked ? "Yes" : "Off",
                _ => null
            };

            fields.Add(new PdfFormField
            {
                PdfFieldName = field.Name,
                FieldType = fieldType,
                CurrentValue = currentValue,
                IsReadOnly = field.ReadOnly,
                IsRequired = false
            });
        }

        return fields;
    }

    /// <summary>
    /// Auto-generate a mapping between PDF fillable fields and a model's output columns.
    /// Uses naming conventions and the f6765datadefinition structure for matching.
    /// </summary>
    public List<FieldMapping> AutoGenerateMapping(
        List<PdfFormField> pdfFields,
        List<Form6765Field> fieldDefinitions)
    {
        var mappings = new List<FieldMapping>();

        foreach (var pdfField in pdfFields)
        {
            var normalizedName = NormalizeFieldName(pdfField.PdfFieldName);

            // Try exact match first (normalized name equality)
            var matchedDef = fieldDefinitions.FirstOrDefault(fd =>
                NormalizeFieldName(fd.FieldId) == normalizedName);

            // If no exact match, try matching by exact line number
            if (matchedDef is null)
            {
                var lineNum = ExtractLineNumber(normalizedName);
                if (lineNum is not null)
                {
                    matchedDef = fieldDefinitions.FirstOrDefault(fd =>
                        fd.LineNumber == lineNum);
                }
            }

            if (matchedDef is not null)
            {
                // Use the PDF field name as the FieldId so it matches the actual AcroForm field
                var mapping = new FieldMapping
                {
                    FieldId = normalizedName,
                    SourceType = InferSourceType(matchedDef),
                    Notes = $"Auto-mapped from PDF field '{pdfField.PdfFieldName}' to definition '{matchedDef.FieldId}'"
                };

                PopulateDefaultMappingSource(mapping, matchedDef);
                mappings.Add(mapping);
            }
            else
            {
                // Create an unmapped placeholder
                mappings.Add(new FieldMapping
                {
                    FieldId = normalizedName,
                    SourceType = JobDataSource.Output,
                    Notes = $"Unmapped PDF field '{pdfField.PdfFieldName}' - requires manual mapping"
                });
            }
        }

        return mappings;
    }

    /// <summary>
    /// Extract the line number from a field name like "line_42" → "42", "line_33a" → "33a".
    /// Returns null if the name does not follow the "line_X" pattern.
    /// </summary>
    private static string? ExtractLineNumber(string normalizedFieldName)
    {
        if (!normalizedFieldName.StartsWith("line_"))
            return null;
        var suffix = normalizedFieldName["line_".Length..];
        if (string.IsNullOrEmpty(suffix))
            return null;
        return suffix;
    }

    // ── Config-based PDF Generation ──────────────────────────────────────────

    /// <summary>
    /// Fill a PDF template using a mapping config to extract values from job data.
    /// Uses text stamping as the primary approach (works on any PDF).
    /// Falls back to AcroForm filling only if the PDF has matching form fields.
    /// </summary>
    public byte[] GeneratePdfFromConfig(
        byte[] pdfTemplate,
        Form6765MappingConfig config,
        ReactorJob job)
    {
        var fieldValues = ResolveMappings(config, job);

        // Primary approach: text stamping — works on any PDF (flat, XFA, hybrid)
        return StampTextOnPdf(pdfTemplate, fieldValues);
    }

    // ── Text-Stamping PDF Generation (no AcroForm dependency) ──────────────

    /// <summary>
    /// Generate a PDF by stamping text directly onto the pages at predefined
    /// coordinate positions.  This approach does NOT require the PDF to have
    /// AcroForm fields — it works on any flat or XFA PDF by drawing text
    /// directly onto the page graphics layer.
    /// </summary>
    public byte[] GeneratePdfByStamping(
        byte[] pdfTemplate,
        Form6765MappingConfig config,
        ReactorJob job)
    {
        var fieldValues = ResolveMappings(config, job);
        return StampTextOnPdf(pdfTemplate, fieldValues);
    }

    /// <summary>
    /// Stamp text directly onto a PDF at the standard Form 6765 field
    /// positions.  Each entry in <paramref name="fieldValues"/> is matched
    /// to a coordinate position by field name and drawn using PdfGraphics.
    /// </summary>
    public byte[] StampTextOnPdf(
        byte[] pdfTemplate,
        Dictionary<string, string> fieldValues)
    {
        var positions = GetForm6765FieldPositions();
        return StampTextOnPdf(pdfTemplate, fieldValues, positions);
    }

    /// <summary>
    /// Stamp text directly onto a PDF using explicit field positions.
    /// </summary>
    public byte[] StampTextOnPdf(
        byte[] pdfTemplate,
        Dictionary<string, string> fieldValues,
        List<FormFieldPosition> positions)
    {
        if (pdfTemplate is null || pdfTemplate.Length == 0)
            throw new InvalidOperationException("PDF template content is empty.");

        // Build a position lookup by field name (case-insensitive)
        var positionIndex = new Dictionary<string, FormFieldPosition>(StringComparer.OrdinalIgnoreCase);
        foreach (var pos in positions)
        {
            positionIndex.TryAdd(pos.FieldName, pos);
            // Also index without underscores for flexible matching
            var stripped = pos.FieldName.Replace("_", string.Empty);
            if (stripped != pos.FieldName)
                positionIndex.TryAdd(stripped, pos);
        }

        using var document = new PdfLoadedDocument(pdfTemplate);

        // Standard font for form values — 9pt Helvetica matches IRS form style
        var font = new PdfStandardFont(PdfFontFamily.Helvetica, 9f);
        var smallFont = new PdfStandardFont(PdfFontFamily.Helvetica, 7.5f);
        var brush = new PdfSolidBrush(new PdfColor(0, 0, 0)); // black

        // Checkmark: use ZapfDingbats "4" which renders as ✔
        var checkFont = new PdfStandardFont(PdfFontFamily.ZapfDingbats, 10f);

        foreach (var (fieldName, value) in fieldValues)
        {
            if (string.IsNullOrEmpty(value)) continue;

            var pos = FindPosition(positionIndex, fieldName);
            if (pos is null) continue;

            if (pos.PageIndex >= document.Pages.Count) continue;
            var page = document.Pages[pos.PageIndex];
            var graphics = page.Graphics;

            if (pos.FieldType == "checkbox")
            {
                // Draw checkmark for truthy values
                if (IsTruthy(value))
                {
                    graphics.DrawString("4", checkFont, brush,
                        new Syncfusion.Drawing.RectangleF(pos.X, pos.Y, pos.Width, pos.Height),
                        new PdfStringFormat(PdfTextAlignment.Center, PdfVerticalAlignment.Middle));
                }
            }
            else
            {
                var sanitized = SanitizePdfValue(value);
                if (sanitized.Length == 0) continue;

                // Use smaller font if text is long to fit within the field
                var drawFont = sanitized.Length > 20 ? smallFont : font;

                // Right-align currency/numeric values, left-align text
                var alignment = LooksNumeric(sanitized)
                    ? PdfTextAlignment.Right
                    : PdfTextAlignment.Left;

                var format = new PdfStringFormat(alignment, PdfVerticalAlignment.Middle);

                graphics.DrawString(sanitized, drawFont, brush,
                    new Syncfusion.Drawing.RectangleF(pos.X + 2, pos.Y, pos.Width - 4, pos.Height),
                    format);
            }
        }

        using var ms = new MemoryStream();
        document.Save(ms);
        document.Close(true);
        return ms.ToArray();
    }

    /// <summary>
    /// Generate Form 6765 PDF from Form6765Data using text stamping (no AcroForm).
    /// </summary>
    public byte[] GenerateForm6765PdfByStamping(
        Form6765Data data,
        string templatePath = "")
    {
        var resolvedTemplatePath = ResolveTemplatePath(templatePath);
        if (string.IsNullOrWhiteSpace(resolvedTemplatePath) || !File.Exists(resolvedTemplatePath))
            throw new FileNotFoundException($"Form 6765 template not found at '{resolvedTemplatePath}'.");

        var templateBytes = File.ReadAllBytes(resolvedTemplatePath);
        var fieldValues = BuildFieldValuesFromData(data);
        return StampTextOnPdf(templateBytes, fieldValues);
    }

    /// <summary>
    /// Convert Form6765Data into a flat field name → string value dictionary
    /// suitable for both AcroForm filling and text stamping.
    /// </summary>
    private static Dictionary<string, string> BuildFieldValuesFromData(Form6765Data data)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        // Header
        if (!string.IsNullOrEmpty(data.TaxpayerName)) values["taxpayer_name"] = data.TaxpayerName;
        if (!string.IsNullOrEmpty(data.TaxpayerEin)) values["identifying_number"] = FormatEin(data.TaxpayerEin);
        if (data.TaxYear != 0) values["tax_year"] = data.TaxYear.ToString();
        if (data.Election280C) values["election_280c"] = "Yes";
        if (data.ControlledGroup) values["controlled_group"] = "Yes";

        // Section A (Lines 1-13)
        if (data.Line1 != 0) values["line_1"] = FormatCurrency(data.Line1);
        if (data.Line2 != 0) values["line_2"] = FormatCurrency(data.Line2);
        if (data.Line3 != 0) values["line_3"] = FormatCurrency(data.Line3);
        if (data.Line4 != 0) values["line_4"] = FormatCurrency(data.Line4);
        if (data.Line5 != 0) values["line_5"] = FormatCurrency(data.Line5);
        if (data.Line6 != 0) values["line_6"] = FormatPercentage(data.Line6);
        if (data.Line7 != 0) values["line_7"] = FormatCurrency(data.Line7);
        if (data.Line8 != 0) values["line_8"] = FormatCurrency(data.Line8);
        if (data.Line9 != 0) values["line_9"] = FormatCurrency(data.Line9);
        if (data.Line10 != 0) values["line_10"] = FormatCurrency(data.Line10);
        if (data.Line11 != 0) values["line_11"] = FormatCurrency(data.Line11);
        if (data.Line12 != 0) values["line_12"] = FormatCurrency(data.Line12);
        if (data.Line13 != 0) values["line_13"] = FormatCurrency(data.Line13);

        // Section B (Lines 14-26)
        if (data.Line14 != 0) values["line_14"] = FormatCurrency(data.Line14);
        if (data.Line15 != 0) values["line_15"] = FormatCurrency(data.Line15);
        if (data.Line16 != 0) values["line_16"] = FormatCurrency(data.Line16);
        if (data.Line17 != 0) values["line_17"] = FormatCurrency(data.Line17);
        if (data.Line18 != 0) values["line_18"] = FormatCurrency(data.Line18);
        if (data.Line19 != 0) values["line_19"] = FormatCurrency(data.Line19);
        if (data.Line20 != 0) values["line_20"] = FormatCurrency(data.Line20);
        if (data.Line21 != 0) values["line_21"] = FormatCurrency(data.Line21);
        if (data.Line22 != 0) values["line_22"] = FormatCurrency(data.Line22);
        if (data.Line23 != 0) values["line_23"] = FormatCurrency(data.Line23);
        if (data.Line24 != 0) values["line_24"] = FormatCurrency(data.Line24);
        if (data.Line25 != 0) values["line_25"] = FormatCurrency(data.Line25);
        if (data.Line26 != 0) values["line_26"] = FormatCurrency(data.Line26);

        // Section C (Lines 27-32)
        if (data.Line27 != 0) values["line_27"] = FormatCurrency(data.Line27);
        if (data.Line28 != 0) values["line_28"] = FormatCurrency(data.Line28);
        if (data.Line29 != 0) values["line_29"] = FormatCurrency(data.Line29);
        if (data.Line30 != 0) values["line_30"] = FormatCurrency(data.Line30);
        if (data.Line31 != 0) values["line_31"] = FormatCurrency(data.Line31);
        if (data.Line32 != 0) values["line_32"] = FormatCurrency(data.Line32);

        // Section D
        if (data.Line33a) values["line_33a"] = "Yes";
        if (data.Line33b) values["line_33b"] = "Yes";
        if (data.Line34 != 0) values["line_34"] = FormatCurrency(data.Line34);
        if (data.Line35 != 0) values["line_35"] = FormatCurrency(data.Line35);
        if (data.Line36 != 0) values["line_36"] = FormatCurrency(data.Line36);

        // Section E
        if (data.Line37 != 0) values["line_37"] = data.Line37.ToString();
        if (data.Line38 != 0) values["line_38"] = FormatCurrency(data.Line38);
        if (data.Line39) values["line_39"] = "Yes";
        if (data.Line40) values["line_40"] = "Yes";
        if (data.Line41) values["line_41"] = "Yes";
        if (data.Line41Amount != 0) values["line_41_amount"] = FormatCurrency(data.Line41Amount);

        // Section F
        if (data.SectionGRequired) values["section_g_required"] = "Yes";
        if (data.Line42 != 0) values["line_42"] = FormatCurrency(data.Line42);
        if (data.Line43 != 0) values["line_43"] = FormatCurrency(data.Line43);
        if (data.Line44 != 0) values["line_44"] = FormatCurrency(data.Line44);
        if (data.Line45 != 0) values["line_45"] = FormatCurrency(data.Line45);
        if (data.Line46 != 0) values["line_46"] = FormatCurrency(data.Line46);
        if (data.Line47 != 0) values["line_47"] = FormatCurrency(data.Line47);
        if (data.Line48 != 0) values["line_48"] = FormatCurrency(data.Line48);

        return values;
    }

    private static FormFieldPosition? FindPosition(
        Dictionary<string, FormFieldPosition> positionIndex,
        string fieldName)
    {
        if (positionIndex.TryGetValue(fieldName, out var pos))
            return pos;
        if (positionIndex.TryGetValue(fieldName.Replace("_", string.Empty), out pos))
            return pos;
        return null;
    }

    private static bool IsTruthy(string value)
    {
        return value.Equals("Yes", StringComparison.OrdinalIgnoreCase)
            || value.Equals("true", StringComparison.OrdinalIgnoreCase)
            || value == "1";
    }

    private static bool LooksNumeric(string value)
    {
        if (string.IsNullOrEmpty(value)) return false;
        // Check if value starts with $, digit, or minus sign — typical of currency/numbers
        var first = value.TrimStart()[0];
        return first == '$' || first == '-' || char.IsDigit(first);
    }

    // ── AcroForm-based PDF Filling (legacy, for PDFs with proper fields) ────

    /// <summary>
    /// Fill a PDF template with a flat dictionary of field name → string value.
    /// </summary>
    public byte[] FillPdfTemplate(byte[] pdfTemplate, Dictionary<string, string> fieldValues)
    {
        if (pdfTemplate is null || pdfTemplate.Length == 0)
            throw new InvalidOperationException("PDF template content is empty.");

        // Strip XFA stream references before loading.
        // XFA hybrid forms (like the official IRS Form 6765) can cause issues
        // when the library tries to synchronise the XFA XML.
        var processedTemplate = StripXfaArray(pdfTemplate);

        using var document = new PdfLoadedDocument(processedTemplate);

        if (document.Form?.Fields is null || document.Form.Fields.Count == 0)
            throw new InvalidOperationException("No AcroForm fields found in the PDF template.");

        var fieldIndex = BuildFieldIndex(document.Form.Fields);
        foreach (var (fieldName, value) in fieldValues)
        {
            SetFieldIfExists(fieldIndex, fieldName, value);
        }

        using var outputMs = new MemoryStream();
        document.Save(outputMs);
        document.Close(true);
        return outputMs.ToArray();
    }

    /// <summary>
    /// Resolve a mapping config against job data, returning field name → formatted value pairs.
    /// </summary>
    public Dictionary<string, string> ResolveMappings(Form6765MappingConfig config, ReactorJob job)
    {
        var result = new Dictionary<string, string>();
        var computedValues = new Dictionary<string, decimal>();

        foreach (var mapping in config.Mappings)
        {
            var value = ResolveMapping(mapping, job, computedValues);
            if (value is not null)
            {
                result[mapping.FieldId] = value;

                // Track decimal values for computed fields
                if (decimal.TryParse(value.Replace("$", "").Replace("%", "").Replace(",", ""), out var numVal))
                    computedValues[mapping.FieldId] = numVal;
            }
        }

        return result;
    }

    private string? ResolveMapping(
        FieldMapping mapping,
        ReactorJob job,
        Dictionary<string, decimal> computedValues)
    {
        switch (mapping.SourceType)
        {
            case JobDataSource.Input:
                return ResolveFromJobData(mapping, job.InputData.Select(d => (d.SheetName, d.Rows)).ToList());

            case JobDataSource.Output:
                return ResolveFromJobData(mapping, job.OutputData.Select(d => (d.SheetName, d.Rows)).ToList());

            case JobDataSource.Metadata:
                if (mapping.MetadataKeyPath is not null && job.Metadata.TryGetValue(mapping.MetadataKeyPath, out var metaVal))
                    return FormatValue(metaVal?.ToString(), mapping.FormatString);
                return mapping.DefaultValue?.ToString();

            case JobDataSource.Computed:
                return ResolveComputed(mapping, computedValues);

            default:
                return mapping.DefaultValue?.ToString();
        }
    }

    private string? ResolveFromJobData(
        FieldMapping mapping,
        List<(string SheetName, List<Dictionary<string, object?>> Rows)> data)
    {
        if (mapping.SheetName is null || mapping.ColumnName is null)
            return mapping.DefaultValue?.ToString();

        var sheet = data.FirstOrDefault(d =>
            string.Equals(d.SheetName, mapping.SheetName, StringComparison.OrdinalIgnoreCase));

        if (sheet.Rows is null || sheet.Rows.Count == 0)
            return mapping.DefaultValue?.ToString();

        var rows = sheet.Rows;

        // Apply condition filter if specified
        if (!string.IsNullOrEmpty(mapping.Condition))
            rows = FilterRows(rows, mapping.Condition);

        if (rows.Count == 0)
            return mapping.DefaultValue?.ToString();

        // Apply transformation
        if (!string.IsNullOrEmpty(mapping.Transformation))
            return ApplyTransformation(rows, mapping.ColumnName, mapping.Transformation, mapping.FormatString);

        // Use row index or first row
        var rowIndex = mapping.RowIndex ?? 0;
        if (rowIndex >= rows.Count)
            return mapping.DefaultValue?.ToString();

        var row = rows[rowIndex];
        if (!row.TryGetValue(mapping.ColumnName, out var val) || val is null)
            return mapping.DefaultValue?.ToString();

        return FormatValue(val.ToString(), mapping.FormatString);
    }

    private string? ResolveComputed(FieldMapping mapping, Dictionary<string, decimal> computedValues)
    {
        if (string.IsNullOrEmpty(mapping.Transformation))
            return mapping.DefaultValue?.ToString();

        // Simple expression evaluation for computed fields (e.g. "line_45 + line_46")
        var expr = mapping.Transformation;
        foreach (var (key, val) in computedValues)
        {
            expr = expr.Replace(key, val.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        // Try simple arithmetic
        try
        {
            var parts = expr.Split('+').Select(p => p.Trim()).ToArray();
            if (parts.Length > 1 && parts.All(p => decimal.TryParse(p, out _)))
            {
                var sum = parts.Sum(p => decimal.Parse(p));
                return FormatValue(sum.ToString(), mapping.FormatString);
            }

            parts = expr.Split('*').Select(p => p.Trim()).ToArray();
            if (parts.Length == 2 && parts.All(p => decimal.TryParse(p, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out _)))
            {
                var product = decimal.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture)
                    * decimal.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture);
                return FormatValue(product.ToString(), mapping.FormatString);
            }
        }
        catch { /* fall through */ }

        return mapping.DefaultValue?.ToString();
    }

    private static List<Dictionary<string, object?>> FilterRows(
        List<Dictionary<string, object?>> rows,
        string condition)
    {
        // Parse simple conditions like "column == 'value'" or "column == value"
        var parts = condition.Split("==", 2, StringSplitOptions.TrimEntries);
        if (parts.Length != 2) return rows;

        var column = parts[0].Trim();
        var expected = parts[1].Trim().Trim('\'', '"');

        return rows.Where(r =>
        {
            if (!r.TryGetValue(column, out var val) || val is null) return false;
            return string.Equals(val.ToString(), expected, StringComparison.OrdinalIgnoreCase);
        }).ToList();
    }

    private static string? ApplyTransformation(
        List<Dictionary<string, object?>> rows,
        string columnName,
        string transformation,
        string? formatString)
    {
        var values = rows
            .Where(r => r.ContainsKey(columnName) && r[columnName] is not null)
            .Select(r =>
            {
                try { return Convert.ToDecimal(r[columnName]); }
                catch { return (decimal?)null; }
            })
            .Where(v => v.HasValue)
            .Select(v => v!.Value)
            .ToList();

        if (values.Count == 0) return null;

        decimal result = transformation.ToLowerInvariant() switch
        {
            "sum" => values.Sum(),
            "avg" or "average" => values.Average(),
            "min" => values.Min(),
            "max" => values.Max(),
            "count" => values.Count,
            "first" => values.First(),
            "last" => values.Last(),
            _ => values.First()
        };

        return FormatValue(result.ToString(), formatString);
    }

    private static string? FormatValue(string? value, string? formatString)
    {
        if (value is null) return null;
        if (string.IsNullOrEmpty(formatString)) return value;

        if (decimal.TryParse(value, out var numVal))
        {
            if (formatString.Contains('%') || formatString.Contains("percent", StringComparison.OrdinalIgnoreCase))
                return $"{numVal:N2}%";
            if (formatString.Contains('$') || formatString.Contains("currency", StringComparison.OrdinalIgnoreCase))
                return $"${numVal:N2}";
        }

        return value;
    }

    private static JobDataSource InferSourceType(Form6765Field fieldDef)
    {
        if (fieldDef.Section == Form6765Section.Header)
            return JobDataSource.Input;
        if (fieldDef.FieldId.StartsWith("line_"))
        {
            var lineStr = fieldDef.FieldId.Replace("line_", "");
            if (int.TryParse(lineStr.TrimEnd('a', 'b'), out var lineNum))
            {
                // Lines 42-48 are QRE summary (output), lines 1-13 regular (output), etc.
                return JobDataSource.Output;
            }
        }
        return JobDataSource.Output;
    }

    private static void PopulateDefaultMappingSource(FieldMapping mapping, Form6765Field fieldDef)
    {
        switch (fieldDef.FieldId)
        {
            case "taxpayer_name":
                mapping.SheetName = "I_Taxpayer";
                mapping.ColumnName = "legal_name";
                mapping.RowIndex = 0;
                break;
            case "identifying_number":
                mapping.SheetName = "I_Taxpayer";
                mapping.ColumnName = "ein";
                mapping.RowIndex = 0;
                break;
            default:
                if (fieldDef.LineNumber is null) break;
                if (!int.TryParse(fieldDef.LineNumber.TrimEnd('a', 'b'), out var lineNum)) break;

                mapping.ColumnName = "amount";
                mapping.FormatString = fieldDef.DataType == FieldDataType.Percentage ? "percent" : "currency";

                if (lineNum >= 42 && lineNum <= 48)
                {
                    // Section F — QRE Summary
                    mapping.SheetName = "O_QRESummary";
                    mapping.Condition = lineNum switch
                    {
                        42 => "category == 'Wages'",
                        43 => "category == 'Supplies'",
                        44 => "category == 'Computer'",
                        45 => "category == 'Contract Research'",
                        48 => "category == 'Total'",
                        _ => null
                    };
                }
                else if (lineNum >= 6 && lineNum <= 13)
                {
                    // Section A — Regular Credit calculation steps
                    mapping.SheetName = "O_RegularMethod";
                    mapping.Condition = lineNum switch
                    {
                        6 => "step == 'fixed_base_percentage'",
                        7 => "step == 'gross_receipts_avg_4yr'",
                        8 => "step == 'base_amount'",
                        9 => "step == 'excess_qre'",
                        10 => "step == 'fifty_pct'",
                        11 => "step == 'credit_base'",
                        12 => "step == 'total_base'",
                        13 => "step == 'regular_credit'",
                        _ => null
                    };
                }
                else if (lineNum >= 20 && lineNum <= 26)
                {
                    // Section B — ASC Method
                    mapping.SheetName = lineNum == 20 ? "O_QRESummary" : "O_ASCMethod";
                    mapping.Condition = lineNum switch
                    {
                        20 => "category == 'Total'",
                        21 => "step == 'prior_3_year_qre'",
                        22 => "step == 'avg_prior_qre'",
                        23 => "step == 'excess_qre'",
                        24 => "step == 'base_credit'",
                        25 => "step == 'total_credit'",
                        26 => "step == 'asc_credit'",
                        _ => null
                    };
                }
                else if (lineNum == 27)
                {
                    mapping.SheetName = "O_MethodComparison";
                    mapping.ColumnName = "value";
                    mapping.Condition = "metric == 'final_credit'";
                }
                else if (lineNum == 30)
                {
                    mapping.SheetName = "O_CreditLimitation";
                    mapping.Condition = "step == 'total_current_credit'";
                }
                else
                {
                    // Lines available directly in O_Form6765 (1-5, 8, 31, etc.)
                    mapping.SheetName = "O_Form6765";
                    mapping.Condition = $"line_number == '{fieldDef.LineNumber}'";
                }
                break;
        }
    }

    /// <summary>
    /// Strip the XFA array from a PDF's AcroForm dictionary so it is treated as a
    /// plain AcroForm rather than an XFA hybrid.  Replaces the content of /XFA [...] with
    /// spaces (same byte length) so that the existing cross-reference table offsets remain
    /// valid.  The actual XFA data streams become unreferenced objects but do not cause errors.
    /// </summary>
    private static byte[] StripXfaArray(byte[] pdfBytes)
    {
        // Search for the ASCII byte sequence "/XFA" followed by optional whitespace and "["
        // IRS PDFs store it as either "/XFA [" or "/XFA\n[" etc.
        int pos = 0;
        while (pos < pdfBytes.Length - 5)
        {
            // Find "/XFA"
            if (pdfBytes[pos] != (byte)'/' || pdfBytes[pos + 1] != (byte)'X' ||
                pdfBytes[pos + 2] != (byte)'F' || pdfBytes[pos + 3] != (byte)'A')
            {
                pos++;
                continue;
            }

            // Skip whitespace after "/XFA"
            int scan = pos + 4;
            while (scan < pdfBytes.Length && (pdfBytes[scan] == (byte)' ' || pdfBytes[scan] == (byte)'\r' || pdfBytes[scan] == (byte)'\n' || pdfBytes[scan] == (byte)'\t'))
                scan++;

            if (scan >= pdfBytes.Length || pdfBytes[scan] != (byte)'[')
            {
                pos++;
                continue;
            }

            // Found "/XFA [" — find the matching "]"
            int arrayStart = scan;     // index of '['
            int depth = 1;
            int arrayEnd = arrayStart + 1;
            while (arrayEnd < pdfBytes.Length && depth > 0)
            {
                if (pdfBytes[arrayEnd] == (byte)'[') depth++;
                else if (pdfBytes[arrayEnd] == (byte)']') depth--;
                if (depth > 0) arrayEnd++;
            }

            // Replace the interior with spaces to preserve byte offsets
            var result = (byte[])pdfBytes.Clone();
            for (int i = arrayStart + 1; i < arrayEnd; i++)
                result[i] = (byte)' ';

            return result;
        }

        return pdfBytes; // No /XFA array found — return unchanged
    }

    private static string NormalizeFieldName(string name)
    {
        return name
            .Replace(" ", "_")
            .Replace("-", "_")
            .Replace(".", "_")
            .ToLowerInvariant()
            .Trim('_');
    }

    // ── Create Fillable PDF from Flat PDF ────────────────────────────────────

    /// <summary>
    /// Create a fillable version of a flat PDF by adding AcroForm fields at defined positions.
    /// </summary>
    public byte[] CreateFillablePdf(byte[] flatPdfContent, List<FormFieldPosition> fieldPositions)
    {
        if (flatPdfContent is null || flatPdfContent.Length == 0)
            throw new InvalidOperationException("Source PDF content is empty.");

        using var document = new PdfLoadedDocument(flatPdfContent);

        foreach (var pos in fieldPositions)
        {
            if (pos.PageIndex >= document.Pages.Count)
                continue;

            var page = document.Pages[pos.PageIndex];

            if (pos.FieldType == "checkbox")
            {
                var checkBox = new PdfCheckBoxField(page, pos.FieldName);
                checkBox.Bounds = new Syncfusion.Drawing.RectangleF(pos.X, pos.Y, pos.Width, pos.Height);
                document.Form.Fields.Add(checkBox);
            }
            else
            {
                var textField = new PdfTextBoxField(page, pos.FieldName);
                textField.Bounds = new Syncfusion.Drawing.RectangleF(pos.X, pos.Y, pos.Width, pos.Height);
                document.Form.Fields.Add(textField);
            }
        }

        using var ms = new MemoryStream();
        document.Save(ms);
        document.Close(true);
        return ms.ToArray();
    }

    /// <summary>
    /// Get the default AcroForm field positions for IRS Form 6765 (Rev. 12-2024).
    /// Field names match the FieldId values used in FillForm6765Template and field definitions.
    /// Positions are in PDF points (72pt = 1 inch) on US Letter (612 x 792pt).
    /// </summary>
    public static List<FormFieldPosition> GetForm6765FieldPositions()
    {
        var positions = new List<FormFieldPosition>();

        // ── Page 1: Header + Section A (Lines 1-13) + Section B start (Lines 14-19) ──
        const float amtX = 432f;
        const float amtW = 143f;
        const float amtH = 14f;

        // Header fields
        positions.Add(new FormFieldPosition { FieldName = "taxpayer_name", FieldType = "text", PageIndex = 0, X = 36, Y = 78, Width = 340, Height = 16 });
        positions.Add(new FormFieldPosition { FieldName = "identifying_number", FieldType = "text", PageIndex = 0, X = 420, Y = 78, Width = 156, Height = 16 });
        positions.Add(new FormFieldPosition { FieldName = "tax_year", FieldType = "text", PageIndex = 0, X = 420, Y = 96, Width = 156, Height = 12 });
        positions.Add(new FormFieldPosition { FieldName = "election_280c", FieldType = "checkbox", PageIndex = 0, X = 538, Y = 108, Width = 10, Height = 10 });
        positions.Add(new FormFieldPosition { FieldName = "controlled_group", FieldType = "checkbox", PageIndex = 0, X = 538, Y = 126, Width = 10, Height = 10 });

        // Section A - Regular Credit (Lines 1-13)
        float sectionAStartY = 170f;
        const float lineSpacing = 21f;
        for (int i = 1; i <= 13; i++)
        {
            positions.Add(new FormFieldPosition
            {
                FieldName = $"line_{i}",
                FieldType = "text",
                PageIndex = 0,
                X = amtX,
                Y = sectionAStartY + (i - 1) * lineSpacing,
                Width = amtW,
                Height = amtH
            });
        }

        // Section B start - ASC (Lines 14-19) on page 1
        float sectionBStartY = sectionAStartY + 13 * lineSpacing + 30; // gap for section header
        for (int i = 14; i <= 19; i++)
        {
            positions.Add(new FormFieldPosition
            {
                FieldName = $"line_{i}",
                FieldType = "text",
                PageIndex = 0,
                X = amtX,
                Y = sectionBStartY + (i - 14) * lineSpacing,
                Width = amtW,
                Height = amtH
            });
        }

        // ── Page 2: Section B cont (Lines 20-26) + Section C (Lines 27-32) + Section D + Section E ──
        float page2Y = 52f;

        // Section B continued (Lines 20-26)
        for (int i = 20; i <= 26; i++)
        {
            positions.Add(new FormFieldPosition
            {
                FieldName = $"line_{i}",
                FieldType = "text",
                PageIndex = 1,
                X = amtX,
                Y = page2Y + (i - 20) * lineSpacing,
                Width = amtW,
                Height = amtH
            });
        }

        // Section C (Lines 27-32)
        float sectionCStartY = page2Y + 7 * lineSpacing + 28;
        for (int i = 27; i <= 32; i++)
        {
            positions.Add(new FormFieldPosition
            {
                FieldName = $"line_{i}",
                FieldType = "text",
                PageIndex = 1,
                X = amtX,
                Y = sectionCStartY + (i - 27) * lineSpacing,
                Width = amtW,
                Height = amtH
            });
        }

        // Section D (Lines 33a, 33b, 34, 35, 36)
        float sectionDStartY = sectionCStartY + 6 * lineSpacing + 28;
        positions.Add(new FormFieldPosition { FieldName = "line_33a", FieldType = "checkbox", PageIndex = 1, X = 538, Y = sectionDStartY, Width = 10, Height = 10 });
        positions.Add(new FormFieldPosition { FieldName = "line_33b", FieldType = "checkbox", PageIndex = 1, X = 538, Y = sectionDStartY + lineSpacing, Width = 10, Height = 10 });
        positions.Add(new FormFieldPosition { FieldName = "line_34", FieldType = "text", PageIndex = 1, X = amtX, Y = sectionDStartY + 2 * lineSpacing, Width = amtW, Height = amtH });
        positions.Add(new FormFieldPosition { FieldName = "line_35", FieldType = "text", PageIndex = 1, X = amtX, Y = sectionDStartY + 3 * lineSpacing, Width = amtW, Height = amtH });
        positions.Add(new FormFieldPosition { FieldName = "line_36", FieldType = "text", PageIndex = 1, X = amtX, Y = sectionDStartY + 4 * lineSpacing, Width = amtW, Height = amtH });

        // Section E (Lines 37, 38, 39, 40, 41, 41_amount)
        float sectionEStartY = sectionDStartY + 5 * lineSpacing + 28;
        positions.Add(new FormFieldPosition { FieldName = "line_37", FieldType = "text", PageIndex = 1, X = amtX, Y = sectionEStartY, Width = amtW, Height = amtH });
        positions.Add(new FormFieldPosition { FieldName = "line_38", FieldType = "text", PageIndex = 1, X = amtX, Y = sectionEStartY + lineSpacing, Width = amtW, Height = amtH });
        positions.Add(new FormFieldPosition { FieldName = "line_39", FieldType = "checkbox", PageIndex = 1, X = 538, Y = sectionEStartY + 2 * lineSpacing, Width = 10, Height = 10 });
        positions.Add(new FormFieldPosition { FieldName = "line_40", FieldType = "checkbox", PageIndex = 1, X = 538, Y = sectionEStartY + 3 * lineSpacing, Width = 10, Height = 10 });
        positions.Add(new FormFieldPosition { FieldName = "line_41", FieldType = "checkbox", PageIndex = 1, X = 538, Y = sectionEStartY + 4 * lineSpacing, Width = 10, Height = 10 });
        positions.Add(new FormFieldPosition { FieldName = "line_41_amount", FieldType = "text", PageIndex = 1, X = amtX, Y = sectionEStartY + 5 * lineSpacing, Width = amtW, Height = amtH });

        // ── Page 3: Section F (Lines 42-48) + Section G ──
        float page3Y = 56f;

        // Section G checkbox
        positions.Add(new FormFieldPosition { FieldName = "section_g_required", FieldType = "checkbox", PageIndex = 2, X = 538, Y = page3Y, Width = 10, Height = 10 });

        // Section F (Lines 42-48)
        float sectionFStartY = page3Y + 30;
        for (int i = 42; i <= 48; i++)
        {
            positions.Add(new FormFieldPosition
            {
                FieldName = $"line_{i}",
                FieldType = "text",
                PageIndex = 2,
                X = amtX,
                Y = sectionFStartY + (i - 42) * lineSpacing,
                Width = amtW,
                Height = amtH
            });
        }

        return positions;
    }

    /// <summary>
    /// Generate a complete IRS Form 6765 PDF with all sections A-G.
    /// </summary>
    public byte[] GenerateForm6765Pdf(Form6765Data data)
    {
        return GenerateForm6765PdfFromTemplate(data);
    }

    /// <summary>
    /// Generate Form 6765 PDF from legacy Form6765Output model.
    /// </summary>
    public byte[] GenerateForm6765Pdf(Form6765Output formData, string taxpayerName, string ein, int taxYear)
    {
        var data = Form6765Data.FromLegacyOutput(formData, taxpayerName, ein, taxYear);
        return GenerateForm6765Pdf(data);
    }

    /// <summary>
    /// Generate Form 6765 PDF from a ReactorJob.
    /// </summary>
    public byte[] GenerateForm6765Pdf(ReactorJob job)
    {
        var taxpayerInfo = job.Metadata;
        var data = Form6765Data.FromJobOutput(
            job.OutputData,
            taxpayerInfo,
            job.ReferenceNumber);

        if (string.IsNullOrEmpty(data.TaxpayerName))
            data.TaxpayerName = taxpayerInfo.GetValueOrDefault("taxpayer_name")?.ToString() ?? "Unknown";
        if (string.IsNullOrEmpty(data.TaxpayerEin))
            data.TaxpayerEin = taxpayerInfo.GetValueOrDefault("ein")?.ToString() ?? "00-0000000";
        if (data.TaxYear == 0 && int.TryParse(taxpayerInfo.GetValueOrDefault("tax_year")?.ToString() ?? "2024", out var ty))
            data.TaxYear = ty;

        return GenerateForm6765Pdf(data);
    }

    /// <summary>
    /// Fill an IRS Form 6765 PDF template using text stamping (primary) or
    /// AcroForm filling (fallback for PDFs with matching fields).
    /// </summary>
    public byte[] GenerateForm6765PdfFromTemplate(
        Form6765Data data,
        string templatePath = "")
    {
        var resolvedTemplatePath = ResolveTemplatePath(templatePath);

        if (string.IsNullOrWhiteSpace(resolvedTemplatePath) || !File.Exists(resolvedTemplatePath))
            throw new FileNotFoundException($"Form 6765 template not found at '{resolvedTemplatePath}'.");

        if (new FileInfo(resolvedTemplatePath).Length == 0)
            throw new InvalidOperationException($"Form 6765 template is empty at '{resolvedTemplatePath}'.");

        var templateBytes = File.ReadAllBytes(resolvedTemplatePath);

        // Primary approach: text stamping — works on any PDF
        return GenerateForm6765PdfByStamping(data, resolvedTemplatePath);
    }

    private static void FillForm6765Template(
        PdfLoadedDocument document,
        Form6765Data data)
    {
        var fieldIndex = BuildFieldIndex(document.Form.Fields);

        // Header
        SetFieldIfExists(fieldIndex, "taxpayer_name", data.TaxpayerName);
        SetFieldIfExists(fieldIndex, "identifying_number", FormatEin(data.TaxpayerEin));
        SetFieldIfExists(fieldIndex, "tax_year", data.TaxYear == 0 ? string.Empty : data.TaxYear.ToString());
        SetCheckboxIfExists(fieldIndex, "election_280c", data.Election280C);
        SetCheckboxIfExists(fieldIndex, "controlled_group", data.ControlledGroup);

        // Section A
        SetFieldIfExists(fieldIndex, "line_1", FormatCurrency(data.Line1));
        SetFieldIfExists(fieldIndex, "line_2", FormatCurrency(data.Line2));
        SetFieldIfExists(fieldIndex, "line_3", FormatCurrency(data.Line3));
        SetFieldIfExists(fieldIndex, "line_4", FormatCurrency(data.Line4));
        SetFieldIfExists(fieldIndex, "line_5", FormatCurrency(data.Line5));
        SetFieldIfExists(fieldIndex, "line_6", FormatPercentage(data.Line6));
        SetFieldIfExists(fieldIndex, "line_7", FormatCurrency(data.Line7));
        SetFieldIfExists(fieldIndex, "line_8", FormatCurrency(data.Line8));
        SetFieldIfExists(fieldIndex, "line_9", FormatCurrency(data.Line9));
        SetFieldIfExists(fieldIndex, "line_10", FormatCurrency(data.Line10));
        SetFieldIfExists(fieldIndex, "line_11", FormatCurrency(data.Line11));
        SetFieldIfExists(fieldIndex, "line_12", FormatCurrency(data.Line12));
        SetFieldIfExists(fieldIndex, "line_13", FormatCurrency(data.Line13));

        // Section B
        SetFieldIfExists(fieldIndex, "line_14", FormatCurrency(data.Line14));
        SetFieldIfExists(fieldIndex, "line_15", FormatCurrency(data.Line15));
        SetFieldIfExists(fieldIndex, "line_16", FormatCurrency(data.Line16));
        SetFieldIfExists(fieldIndex, "line_17", FormatCurrency(data.Line17));
        SetFieldIfExists(fieldIndex, "line_18", FormatCurrency(data.Line18));
        SetFieldIfExists(fieldIndex, "line_19", FormatCurrency(data.Line19));
        SetFieldIfExists(fieldIndex, "line_20", FormatCurrency(data.Line20));
        SetFieldIfExists(fieldIndex, "line_21", FormatCurrency(data.Line21));
        SetFieldIfExists(fieldIndex, "line_22", FormatCurrency(data.Line22));
        SetFieldIfExists(fieldIndex, "line_23", FormatCurrency(data.Line23));
        SetFieldIfExists(fieldIndex, "line_24", FormatCurrency(data.Line24));
        SetFieldIfExists(fieldIndex, "line_25", FormatCurrency(data.Line25));
        SetFieldIfExists(fieldIndex, "line_26", FormatCurrency(data.Line26));

        // Section C
        SetFieldIfExists(fieldIndex, "line_27", FormatCurrency(data.Line27));
        SetFieldIfExists(fieldIndex, "line_28", FormatCurrency(data.Line28));
        SetFieldIfExists(fieldIndex, "line_29", FormatCurrency(data.Line29));
        SetFieldIfExists(fieldIndex, "line_30", FormatCurrency(data.Line30));
        SetFieldIfExists(fieldIndex, "line_31", FormatCurrency(data.Line31));
        SetFieldIfExists(fieldIndex, "line_32", FormatCurrency(data.Line32));

        // Section D
        SetCheckboxIfExists(fieldIndex, "line_33a", data.Line33a);
        SetCheckboxIfExists(fieldIndex, "line_33b", data.Line33b);
        SetFieldIfExists(fieldIndex, "line_34", FormatCurrency(data.Line34));
        SetFieldIfExists(fieldIndex, "line_35", FormatCurrency(data.Line35));
        SetFieldIfExists(fieldIndex, "line_36", FormatCurrency(data.Line36));

        // Section E
        SetFieldIfExists(fieldIndex, "line_37", data.Line37 == 0 ? string.Empty : data.Line37.ToString());
        SetFieldIfExists(fieldIndex, "line_38", FormatCurrency(data.Line38));
        SetCheckboxIfExists(fieldIndex, "line_39", data.Line39);
        SetCheckboxIfExists(fieldIndex, "line_40", data.Line40);
        SetCheckboxIfExists(fieldIndex, "line_41", data.Line41);
        SetFieldIfExists(fieldIndex, "line_41_amount", FormatCurrency(data.Line41Amount));

        // Section F
        SetCheckboxIfExists(fieldIndex, "section_g_required", data.SectionGRequired);
        SetFieldIfExists(fieldIndex, "line_42", FormatCurrency(data.Line42));
        SetFieldIfExists(fieldIndex, "line_43", FormatCurrency(data.Line43));
        SetFieldIfExists(fieldIndex, "line_44", FormatCurrency(data.Line44));
        SetFieldIfExists(fieldIndex, "line_45", FormatCurrency(data.Line45));
        SetFieldIfExists(fieldIndex, "line_46", FormatCurrency(data.Line46));
        SetFieldIfExists(fieldIndex, "line_47", FormatCurrency(data.Line47));
        SetFieldIfExists(fieldIndex, "line_48", FormatCurrency(data.Line48));
    }

    // ── Syncfusion Field Helpers ─────────────────────────────────────────────

    /// <summary>
    /// Build a case-insensitive name-to-field lookup from loaded form fields.
    /// Also indexes names with underscores removed for flexible matching.
    /// </summary>
    private static Dictionary<string, PdfField> BuildFieldIndex(PdfLoadedFormFieldCollection fields)
    {
        var index = new Dictionary<string, PdfField>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < fields.Count; i++)
        {
            var field = fields[i];
            if (string.IsNullOrEmpty(field.Name)) continue;
            index.TryAdd(field.Name, field);
            // Also index the underscore-stripped variant
            var stripped = field.Name.Replace("_", string.Empty);
            if (stripped != field.Name)
                index.TryAdd(stripped, field);
        }
        return index;
    }

    private static PdfField? FindField(Dictionary<string, PdfField> fieldIndex, string fieldName)
    {
        if (fieldIndex.TryGetValue(fieldName, out var field))
            return field;
        if (fieldIndex.TryGetValue(fieldName.Replace("_", string.Empty), out field))
            return field;
        return null;
    }

    private static void SetFieldIfExists(
        Dictionary<string, PdfField> fieldIndex,
        string fieldName,
        string value)
    {
        if (string.IsNullOrEmpty(value)) return;

        var field = FindField(fieldIndex, fieldName);
        if (field is null) return;

        var sanitized = SanitizePdfValue(value);
        if (sanitized.Length == 0) return;

        if (field is PdfTextBoxField textField)
        {
            textField.Text = sanitized;
        }
        else if (field is PdfComboBoxField comboField)
        {
            comboField.SelectedValue = sanitized;
        }
    }

    private static string SanitizePdfValue(string rawValue)
    {
        if (string.IsNullOrWhiteSpace(rawValue))
            return string.Empty;

        var cleaned = rawValue
            .Replace("\r", " ")
            .Replace("\n", " ")
            .Replace("\t", " ")
            .Trim();

        if (cleaned.Length == 0)
            return string.Empty;

        const int hardLimit = 512;
        if (cleaned.Length > hardLimit)
            cleaned = cleaned[..hardLimit];

        Span<char> buffer = stackalloc char[cleaned.Length];
        var idx = 0;
        foreach (var ch in cleaned)
        {
            if (ch is >= ' ' and <= '~')
            {
                buffer[idx++] = ch;
                continue;
            }

            if (char.IsLetterOrDigit(ch))
            {
                buffer[idx++] = ch;
            }
            else if (char.IsWhiteSpace(ch))
            {
                buffer[idx++] = ' ';
            }
        }

        if (idx == 0)
            return string.Empty;

        return new string(buffer[..idx]).Trim();
    }

    private static string DumpPdfFieldSnapshot(PdfLoadedFormFieldCollection fields, string prefix)
    {
        try
        {
            var dumpDirectory = Path.Combine(AppContext.BaseDirectory, "pdf-dumps");
            Directory.CreateDirectory(dumpDirectory);
            var path = Path.Combine(dumpDirectory, $"calengine_pdf_{prefix}_{DateTime.UtcNow:yyyyMMddHHmmssfff}.log");
            using var writer = new StreamWriter(path, append: false, encoding: System.Text.Encoding.UTF8);

            for (int i = 0; i < fields.Count; i++)
            {
                var field = fields[i];
                string value = field switch
                {
                    PdfLoadedTextBoxField tf => tf.Text ?? string.Empty,
                    PdfLoadedCheckBoxField cb => cb.Checked ? "Yes" : "Off",
                    _ => string.Empty
                };
                var truncated = value.Length > 200 ? value[..200] + "…" : value;
                var typeName = field.GetType().FullName ?? field.GetType().Name;
                writer.WriteLine($"{field.Name}|{typeName}|len={value.Length}|value={truncated.Replace('\n', ' ').Replace('\r', ' ')}");
            }

            return path;
        }
        catch
        {
            return "(failed to write field dump)";
        }
    }

    private static void SetCheckboxIfExists(
        Dictionary<string, PdfField> fieldIndex,
        string fieldName,
        bool value)
    {
        var field = FindField(fieldIndex, fieldName);
        if (field is null) return;

        if (field is PdfCheckBoxField checkBox)
        {
            checkBox.Checked = value;
        }
        else if (field is PdfTextBoxField textField)
        {
            textField.Text = value ? "Yes" : "Off";
        }
    }

    // ── Formatting Helpers ───────────────────────────────────────────────────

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

    private static string ResolveTemplatePath(string templatePath)
    {
        if (!string.IsNullOrWhiteSpace(templatePath))
        {
            if (File.Exists(templatePath) && new FileInfo(templatePath).Length > 0)
                return templatePath;
        }

        // Search directories in priority order
        var baseDirs = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "data", "templates"),
            Path.Combine(Directory.GetCurrentDirectory(), "data", "templates"),
            Path.Combine(Directory.GetCurrentDirectory(), "src", "CalEngine.Api", "data", "templates"),
            Path.Combine(Directory.GetCurrentDirectory(), "dotnet", "src", "CalEngine.Api", "data", "templates")
        };

        // Prefer the original f6765.pdf for text stamping — it's the clean IRS
        // form without AcroForm overlay fields.  The fillable version was only
        // needed for the old AcroForm field-fill approach.
        foreach (var dir in baseDirs)
        {
            var original = Path.Combine(dir, TemplateFileName);
            if (File.Exists(original) && new FileInfo(original).Length > 0)
                return original;
        }

        if (File.Exists(DefaultTemplatePath) && new FileInfo(DefaultTemplatePath).Length > 0)
            return DefaultTemplatePath;

        return string.Empty;
    }
}
