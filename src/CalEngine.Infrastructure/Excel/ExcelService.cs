using ClosedXML.Excel;
using CalEngine.Application.Interfaces;
using CalEngine.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace CalEngine.Infrastructure.Excel;

public class ExcelService : IExcelService
{
    private readonly ILogger<ExcelService> _logger;

    public ExcelService(ILogger<ExcelService> logger)
    {
        _logger = logger;
    }

    public Dictionary<string, List<Dictionary<string, object?>>> ReadExcelFile(byte[] fileContent)
    {
        using var stream = new MemoryStream(fileContent);
        using var workbook = new XLWorkbook(stream);
        var result = new Dictionary<string, List<Dictionary<string, object?>>>();

        _logger.LogInformation("[ExcelService] Reading workbook with {SheetCount} sheets: {SheetNames}",
            workbook.Worksheets.Count, string.Join(", ", workbook.Worksheets.Select(w => w.Name)));

        foreach (var worksheet in workbook.Worksheets)
        {
            var rows = new List<Dictionary<string, object?>>();
            var usedRange = worksheet.RangeUsed();
            if (usedRange is null)
            {
                _logger.LogWarning("[ExcelService] Sheet '{SheetName}': no used range, skipping", worksheet.Name);
                continue;
            }

            var candidateRows = usedRange.RowsUsed().Take(10).ToList();
            var headerRow = candidateRows
                .Select(r => new { Row = r, Count = r.CellsUsed().Count() })
                .OrderByDescending(r => r.Count)
                .FirstOrDefault(r => r.Count > 0)?.Row
                ?? usedRange.FirstRow();

            // Collect header cells with their actual column positions
            var headerCells = headerRow.CellsUsed()
                .OrderBy(c => c.Address.ColumnNumber)
                .ToList();

            var headers = headerCells
                .Select(c => NormalizeHeader(c.GetString().Trim()))
                .ToList();

            var columnNumbers = headerCells
                .Select(c => c.Address.ColumnNumber)
                .ToList();

            _logger.LogInformation(
                "[ExcelService] Sheet '{SheetName}': header at row {HeaderRow}, {HeaderCount} columns. " +
                "Raw headers: [{RawHeaders}] → Normalized: [{NormalizedHeaders}] at columns [{ColumnNumbers}]",
                worksheet.Name, headerRow.RowNumber(), headers.Count,
                string.Join(", ", headerCells.Select(c => $"'{c.GetString().Trim()}'")),
                string.Join(", ", headers),
                string.Join(", ", columnNumbers));

            if (headers.Count == 0)
            {
                _logger.LogWarning("[ExcelService] Sheet '{SheetName}': no headers found, skipping data", worksheet.Name);
                result[worksheet.Name] = rows;
                continue;
            }

            foreach (var row in usedRange.RowsUsed().Where(r => r.RowNumber() > headerRow.RowNumber()))
            {
                var rowDict = new Dictionary<string, object?>();
                var hasValue = false;
                for (int i = 0; i < headers.Count; i++)
                {
                    // Use actual column number from header, not sequential index
                    var cell = row.Cell(columnNumbers[i]);
                    if (!cell.IsEmpty()) hasValue = true;
                    rowDict[headers[i]] = cell.IsEmpty() ? null : GetCellValue(cell);
                }
                if (hasValue) rows.Add(rowDict);
            }

            _logger.LogInformation("[ExcelService] Sheet '{SheetName}': read {RowCount} data rows", worksheet.Name, rows.Count);

            // Log first data row for debugging
            if (rows.Count > 0)
            {
                var firstRow = rows[0];
                var kvPairs = firstRow.Select(kv => $"{kv.Key}={kv.Value ?? "NULL"}({kv.Value?.GetType().Name ?? "null"})");
                _logger.LogInformation("[ExcelService] Sheet '{SheetName}' first row: {FirstRow}",
                    worksheet.Name, string.Join(" | ", kvPairs));
            }

            result[worksheet.Name] = rows;
        }

        return result;
    }

    public byte[] WriteExcelFile(Dictionary<string, List<Dictionary<string, object?>>> sheets)
    {
        using var workbook = new XLWorkbook();

        foreach (var (sheetName, rows) in sheets)
        {
            var worksheet = workbook.Worksheets.Add(sheetName);

            if (rows.Count == 0) continue;

            var headers = rows.SelectMany(r => r.Keys).Distinct().ToList();

            // Write headers
            for (int i = 0; i < headers.Count; i++)
            {
                var cell = worksheet.Cell(1, i + 1);
                cell.Value = headers[i];
                cell.Style.Font.Bold = true;
                cell.Style.Fill.BackgroundColor = XLColor.LightSteelBlue;
            }

            // Write data
            for (int r = 0; r < rows.Count; r++)
            {
                for (int c = 0; c < headers.Count; c++)
                {
                    if (rows[r].TryGetValue(headers[c], out var value) && value is not null)
                    {
                        var cell = worksheet.Cell(r + 2, c + 1);
                        SetCellValue(cell, value);
                    }
                }
            }

            worksheet.Columns().AdjustToContents();
        }

        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        return ms.ToArray();
    }

    public byte[] GenerateTemplate(ReactorModel model)
    {
        using var workbook = new XLWorkbook();

        // ── Style Constants (matching Python) ────────────────────────────
        var headerFillColor = XLColor.FromHtml("#1F4E79");   // Dark blue
        var inputFillColor = XLColor.FromHtml("#E2EFDA");    // Light green
        var outputFillColor = XLColor.FromHtml("#FFF2CC");   // Light yellow
        var formulaFillColor = XLColor.FromHtml("#DDEBF7");  // Light blue
        var sectionFillColor = XLColor.FromHtml("#BDD7EE");  // Section blue

        // ── Input Sheets ─────────────────────────────────────────────────
        foreach (var sheet in model.InputSheets)
        {
            CreateFormattedSheet(workbook, sheet, headerFillColor, inputFillColor, isPlaceholder: false);
        }

        // ── Output Sheet Placeholders ────────────────────────────────────
        foreach (var sheet in model.OutputSheets)
        {
            CreateFormattedSheet(workbook, sheet, headerFillColor, outputFillColor, isPlaceholder: true);
        }

        // ── Formula Reference Sheet ──────────────────────────────────────
        if (model.Formulas.Count > 0)
        {
            const string formulaSheetName = "O_FormulaReference";
            if (WorksheetExists(workbook, formulaSheetName))
                goto SkipFormulaReference;

            var fws = workbook.Worksheets.Add(formulaSheetName);

            // Title
            fws.Range(1, 1, 1, 5).Merge();
            var titleCell = fws.Cell(1, 1);
            titleCell.Value = $"{model.Name} Formula Reference Guide";
            titleCell.Style.Font.Bold = true;
            titleCell.Style.Font.FontSize = 14;
            titleCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

            // Description
            fws.Range(2, 1, 2, 5).Merge();
            fws.Cell(2, 1).Value = "Complete formula explanations with references and examples";
            fws.Cell(2, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;

            // Headers
            var fHeaders = new[] { "Formula Name", "Expression", "Level", "Output Column", "Description" };
            var fWidths = new[] { 30, 50, 12, 25, 50 };
            for (int i = 0; i < fHeaders.Length; i++)
            {
                var cell = fws.Cell(4, i + 1);
                cell.Value = fHeaders[i];
                cell.Style.Font.Bold = true;
                cell.Style.Font.FontColor = XLColor.White;
                cell.Style.Fill.BackgroundColor = headerFillColor;
                cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                cell.Style.Border.SetOutsideBorder(XLBorderStyleValues.Thin);
                fws.Column(i + 1).Width = fWidths[i];
            }

            // Formula data
            for (int f = 0; f < model.Formulas.Count; f++)
            {
                var formula = model.Formulas[f];
                int row = 5 + f;
                fws.Cell(row, 1).Value = formula.Name;
                fws.Cell(row, 1).Style.Fill.BackgroundColor = formulaFillColor;
                fws.Cell(row, 2).Value = formula.Expression;
                fws.Cell(row, 2).Style.Font.Italic = true;
                fws.Cell(row, 2).Style.Font.FontColor = XLColor.FromHtml("#0070C0");
                fws.Cell(row, 3).Value = formula.Level;
                fws.Cell(row, 4).Value = formula.OutputColumn;
                fws.Cell(row, 5).Value = formula.Description ?? "";
                fws.Cell(row, 5).Style.Alignment.WrapText = true;

                for (int c = 1; c <= 5; c++)
                    fws.Cell(row, c).Style.Border.SetOutsideBorder(XLBorderStyleValues.Thin);

                fws.Row(row).Height = 30;
            }

            fws.SheetView.FreezeRows(4);
        }

    SkipFormulaReference:

        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        return ms.ToArray();
    }

    private static bool WorksheetExists(XLWorkbook workbook, string sheetName)
        => workbook.Worksheets.Any(ws => ws.Name.Equals(sheetName, StringComparison.OrdinalIgnoreCase));

    private static void CreateFormattedSheet(
        XLWorkbook workbook,
        SheetDefinition sheet,
        XLColor headerFill,
        XLColor dataFill,
        bool isPlaceholder)
    {
        var ws = workbook.Worksheets.Add(sheet.Name);
        var colCount = Math.Max(sheet.Columns.Count, 1);

        // Title row (merged)
        ws.Range(1, 1, 1, colCount).Merge();
        var titleCell = ws.Cell(1, 1);
        titleCell.Value = sheet.Title;
        titleCell.Style.Font.Bold = true;
        titleCell.Style.Font.FontSize = 14;
        titleCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

        // Description row (merged)
        if (!string.IsNullOrEmpty(sheet.Description))
        {
            ws.Range(2, 1, 2, colCount).Merge();
            ws.Cell(2, 1).Value = sheet.Description;
            ws.Cell(2, 1).Style.Font.FontSize = 10;
            ws.Cell(2, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Left;
        }

        // Column headers at row 4
        const int headerRow = 4;
        for (int i = 0; i < sheet.Columns.Count; i++)
        {
            var col = sheet.Columns[i];
            var cell = ws.Cell(headerRow, i + 1);
            cell.Value = col.Name;
            cell.Style.Font.Bold = true;
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Fill.BackgroundColor = headerFill;
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            cell.Style.Border.SetOutsideBorder(XLBorderStyleValues.Thin);

            // Column width: estimate from data type or name length
            var width = col.DataType switch
            {
                "decimal" or "integer" or "date" => 15,
                "boolean" => 12,
                _ => Math.Max(col.Name.Length + 4, 15)
            };
            ws.Column(i + 1).Width = width;

            // Add comment with description
            if (!string.IsNullOrEmpty(col.Description))
                cell.GetComment().AddText(col.Description);

            // Data validation for enum columns
            if (col.EnumValues.Count > 0)
            {
                int numDataRows = sheet.HasMultipleRows ? 20 : 1;
                var dataRange = ws.Range(headerRow + 1, i + 1, headerRow + numDataRows, i + 1);
                dataRange.CreateDataValidation().List($"\"{string.Join(",", col.EnumValues)}\"");
            }
        }

        // Data rows formatting
        int startDataRow = headerRow + 1;
        int numRows = isPlaceholder ? 1 : (sheet.HasMultipleRows ? 20 : 1);

        for (int r = startDataRow; r < startDataRow + numRows; r++)
        {
            for (int c = 0; c < sheet.Columns.Count; c++)
            {
                var cell = ws.Cell(r, c + 1);
                cell.Style.Fill.BackgroundColor = dataFill;
                cell.Style.Border.SetOutsideBorder(XLBorderStyleValues.Thin);

                // Right-align numeric columns
                if (sheet.Columns[c].DataType is "decimal" or "integer")
                    cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
            }
        }

        // Freeze header row so it stays visible while scrolling
        ws.SheetView.FreezeRows(headerRow);
    }

    private static object GetCellValue(IXLCell cell)
    {
        if (cell.DataType == XLDataType.Number) return cell.GetDouble();
        if (cell.DataType == XLDataType.DateTime) return cell.GetDateTime();
        if (cell.DataType == XLDataType.Boolean) return cell.GetBoolean();
        return cell.GetString();
    }

    private static void SetCellValue(IXLCell cell, object value)
    {
        switch (value)
        {
            case double d: cell.Value = d; break;
            case decimal d: cell.Value = (double)d; break;
            case int i: cell.Value = i; break;
            case long l: cell.Value = l; break;
            case DateTime dt: cell.Value = dt; break;
            case bool b: cell.Value = b; break;
            default: cell.Value = value.ToString(); break;
        }
    }

    private static string NormalizeHeader(string header)
    {
        if (string.IsNullOrWhiteSpace(header)) return header;

        var chars = header.Trim().ToLowerInvariant().ToCharArray();
        var buffer = new List<char>(chars.Length);
        bool lastUnderscore = false;

        for (int i = 0; i < chars.Length; i++)
        {
            var ch = chars[i];
            if (char.IsLetterOrDigit(ch))
            {
                buffer.Add(ch);
                lastUnderscore = false;
            }
            else if (ch == '-')
            {
                // Hyphens between alphanumeric chars are stripped (e.g., "W-2" → "w2")
                // Hyphens at boundaries or between non-alphanumeric are treated as separators
                bool prevAlphaNum = i > 0 && char.IsLetterOrDigit(chars[i - 1]);
                bool nextAlphaNum = i < chars.Length - 1 && char.IsLetterOrDigit(chars[i + 1]);
                if (prevAlphaNum && nextAlphaNum)
                {
                    // Skip hyphen entirely: "W-2 Wages" → "w2_wages"
                }
                else if (!lastUnderscore)
                {
                    buffer.Add('_');
                    lastUnderscore = true;
                }
            }
            else
            {
                if (!lastUnderscore)
                {
                    buffer.Add('_');
                    lastUnderscore = true;
                }
            }
        }

        var normalized = new string(buffer.ToArray()).Trim('_');
        return string.IsNullOrWhiteSpace(normalized) ? header : normalized;
    }
}
