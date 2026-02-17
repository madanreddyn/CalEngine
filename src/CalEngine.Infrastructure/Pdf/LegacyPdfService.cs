using CalEngine.Domain.Entities;
using CalEngine.Domain.Entities.RdTax;
using Syncfusion.Pdf;
using Syncfusion.Pdf.Graphics;
using System.Drawing;

namespace CalEngine.Infrastructure.Pdf;

/// <summary>
/// Legacy Form 6765 PDF renderer using manual layout drawing (Syncfusion).
/// </summary>
public class LegacyPdfService
{
    private const float PageWidth = 612f; // Letter width in points
    private const float PageHeight = 792f; // Letter height in points
    private const float MarginLeft = 0f;
    private const float MarginRight = 12f;
    private const float MarginTop = 30f;
    private const float ContentWidth = PageWidth - MarginLeft - MarginRight;

    // Column widths for 4-column line tables
    private const float LineNumWidth = 28f;
    private const float MidAmountWidth = 96f;
    private const float AmountWidth = 112f;
    private const float DescWidth = ContentWidth - LineNumWidth - MidAmountWidth - AmountWidth;

    // Column widths for 3-column line tables
    private const float Amount3Width = 112f;
    private const float Desc3Width = ContentWidth - LineNumWidth - Amount3Width;

    // Font families and styles (Syncfusion requires size at creation, so we create per-use)
    private static PdfFont GetTitleFont(float size) => new PdfStandardFont(PdfFontFamily.Helvetica, size, PdfFontStyle.Bold);
    private static PdfFont GetNormalFont(float size) => new PdfStandardFont(PdfFontFamily.Helvetica, size);
    private static PdfFont GetItalicFont(float size) => new PdfStandardFont(PdfFontFamily.Helvetica, size, PdfFontStyle.Italic);

    /// <summary>
    /// Generate a complete IRS Form 6765 PDF with all sections A-G.
    /// </summary>
    public byte[] GenerateForm6765Pdf(Form6765Data data)
    {
        using var ms = new MemoryStream();
        var document = new PdfDocument();
        document.PageSettings.Size = PdfPageSize.Letter;
        document.PageSettings.Margins.All = 0;

        // Page 1: Header, Section A (Regular Credit), Section B (ASC)
        var page1 = document.Pages.Add();
        float y = MarginTop;
        y = AddHeader(page1, y, data);
        y = AddSectionA(page1, y, data);
        y = AddSectionB(page1, y, data);

        // Page 2: Section C, D, E, F
        var page2 = document.Pages.Add();
        y = MarginTop;
        y = AddPageHeader(page2, y, "Form 6765 (Rev. 12-2024) Page 2");
        y = AddSectionC(page2, y, data);
        y = AddSectionD(page2, y, data);
        y = AddSectionE(page2, y, data);
        y = AddSectionF(page2, y, data);

        // Page 3: Section G (Business Components) + Summary
        var page3 = document.Pages.Add();
        y = MarginTop;
        y = AddPageHeader(page3, y, "Form 6765 (Rev. 12-2024) Page 3");
        y = AddSectionG(page3, y, data);
        y = AddCalculationSummary(page3, y, data);
        AddFooter(page3, y, data);

        document.Save(ms);
        document.Close(true);
        return ms.ToArray();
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

    // ── Drawing Helpers ──────────────────────────────────────────────────────

    private static void DrawLabel(PdfPage page, string text, float x, float y, float width, float height,
        PdfFont font, PdfTextAlignment align = PdfTextAlignment.Left, PdfBrush? brush = null)
    {
        var format = new PdfStringFormat(align) { LineAlignment = PdfVerticalAlignment.Top };
        page.Graphics.DrawString(text, font, brush ?? PdfBrushes.Black,
            new Syncfusion.Drawing.RectangleF(x, y, width, height), format);
    }

    private static void DrawRect(PdfPage page, float x, float y, float width, float height,
        PdfBrush? fill = null, PdfPen? border = null)
    {
        if (fill is not null && border is not null)
            page.Graphics.DrawRectangle(border, fill, x, y, width, height);
        else if (fill is not null)
            page.Graphics.DrawRectangle(fill, x, y, width, height);
        else if (border is not null)
            page.Graphics.DrawRectangle(border, x, y, width, height);
    }

    private static void DrawLine(PdfPage page, float x1, float y1, float x2, float y2,
        float width = 0.5f, PdfColor? color = null)
    {
        var penColor = color ?? new PdfColor(0, 0, 0);
        var pen = new PdfPen(penColor, width);
        page.Graphics.DrawLine(pen, new Syncfusion.Drawing.PointF(x1, y1), new Syncfusion.Drawing.PointF(x2, y2));
    }

    // ── Header ───────────────────────────────────────────────────────────────

    private float AddHeader(PdfPage page, float y, Form6765Data data)
    {
        // Top border box for form header
        float boxHeight = 52f;
        DrawRect(page, MarginLeft, y, ContentWidth, boxHeight,
            border: new PdfPen(PdfColor.Empty, 1f));
        page.Graphics.DrawRectangle(new PdfPen(new PdfColor(0, 0, 0), 1f), MarginLeft, y, ContentWidth, boxHeight);

        // Left column: Form number
        DrawLabel(page, "Form 6765", MarginLeft + 4, y + 4, 100, 16, GetTitleFont(14));
        DrawLabel(page, "(Rev. December 2024)", MarginLeft + 4, y + 20, 120, 12, GetNormalFont(7));
        DrawLabel(page, "Department of the Treasury", MarginLeft + 4, y + 30, 140, 10, GetNormalFont(6));
        DrawLabel(page, "Internal Revenue Service", MarginLeft + 4, y + 38, 140, 10, GetNormalFont(6));

        // Center column: Title
        float centerX = MarginLeft + 140;
        float centerW = ContentWidth - 280;
        DrawLabel(page, "Credit for Increasing Research Activities",
            centerX, y + 4, centerW, 16, GetTitleFont(12), PdfTextAlignment.Center);
        DrawLabel(page, "Attach to your tax return.",
            centerX, y + 22, centerW, 10, GetNormalFont(8), PdfTextAlignment.Center);
        DrawLabel(page, "Go to www.irs.gov/Form6765 for instructions.",
            centerX, y + 32, centerW, 10, GetItalicFont(7), PdfTextAlignment.Center);

        // Right column: OMB number
        float rightX = PageWidth - MarginRight - 140;
        DrawLabel(page, "OMB No. 1545-0619", rightX, y + 4, 136, 10, GetNormalFont(7), PdfTextAlignment.Right);
        DrawLabel(page, "Attachment", rightX, y + 22, 136, 10, GetNormalFont(7), PdfTextAlignment.Right);
        DrawLabel(page, "Sequence No. 676", rightX, y + 32, 136, 10, GetTitleFont(7), PdfTextAlignment.Right);

        y += boxHeight + 2;

        // Taxpayer info row
        float infoHeight = 22f;
        page.Graphics.DrawRectangle(new PdfPen(new PdfColor(0, 0, 0), 0.5f), MarginLeft, y, ContentWidth, infoHeight);

        DrawLabel(page, $"Name(s) shown on return: {data.TaxpayerName}",
            MarginLeft + 4, y + 4, 360, 14, GetNormalFont(9));

        float einX = MarginLeft + 370;
        DrawLine(page, einX, y, einX, y + infoHeight, 0.5f);
        DrawLabel(page, $"Identifying number: {FormatEin(data.TaxpayerEin)}",
            einX + 4, y + 4, 166, 14, GetNormalFont(9));

        y += infoHeight + 4;

        // Questions A and B
        y = AddQuestionRow(page, y, "A",
            "Are you electing the reduced credit under section 280C? See instructions.",
            data.Election280C);
        y = AddQuestionRow(page, y, "B",
            "Are you a member of a controlled group or business under common control?",
            data.ControlledGroup);

        y += 6;
        return y;
    }

    private float AddQuestionRow(PdfPage page, float y, string label, string text, bool value)
    {
        DrawLabel(page, label, MarginLeft + 4, y, 14, 12, GetTitleFont(8));
        DrawLabel(page, text, MarginLeft + 18, y, 420, 12, GetNormalFont(8));

        string checkboxText = $"{Checkbox(value)} Yes   {Checkbox(!value)} No";
        DrawLabel(page, checkboxText, PageWidth - MarginRight - 110, y, 110, 12, GetNormalFont(8));

        return y + 14;
    }

    // ── Section A: Regular Credit ────────────────────────────────────────────

    private float AddSectionA(PdfPage page, float y, Form6765Data data)
    {
        y = AddSectionHeader(page, y,
            "Section A—Regular Credit. Skip this section and go to Section B if you are " +
            "electing or previously elected (and are not revoking) the alternative simplified credit.");

        y = AddFormLine4Col(page, y, "1", "Certain amounts paid or incurred to energy consortia (see instructions)", "", FormatCurrency(data.Line1));
        y = AddFormLine4Col(page, y, "2", "Basic research payments to qualified organizations", FormatCurrency(data.Line2), "");
        y = AddFormLine4Col(page, y, "3", "Qualified organization base period amount", FormatCurrency(data.Line3), "");
        y = AddFormLine4Col(page, y, "4", "Subtract line 3 from line 2. If zero or less, enter -0-", "", FormatCurrency(data.Line4));
        y = AddNoteRow(page, y, "Note: Complete Section F before going to line 5.");
        y = AddFormLine4Col(page, y, "5", "Total qualified research expenses (QREs). Enter amount from line 48", FormatCurrency(data.Line5), "");
        y = AddFormLine4Col(page, y, "6", "Enter fixed-base percentage, but not more than 16% (0.16)", FormatPercentage(data.Line6), "");
        y = AddFormLine4Col(page, y, "7", "Enter average annual gross receipts", FormatCurrency(data.Line7), "");
        y = AddFormLine4Col(page, y, "8", "Multiply line 7 by the percentage on line 6", FormatCurrency(data.Line8), "");
        y = AddFormLine4Col(page, y, "9", "Subtract line 8 from line 5. If zero or less, enter -0-", FormatCurrency(data.Line9), "");
        y = AddFormLine4Col(page, y, "10", "Multiply line 5 by 50% (0.50)", FormatCurrency(data.Line10), "");
        y = AddFormLine4Col(page, y, "11", "Enter the smaller of line 9 or line 10", "", FormatCurrency(data.Line11));
        y = AddFormLine4Col(page, y, "12", "Add lines 1, 4, and 11", "", FormatCurrency(data.Line12));
        y = AddFormLineHighlight(page, y, "13",
            "Regular credit: multiply line 12 by 15.8% (0.158) if 280C elected, otherwise 20% (0.20)",
            FormatCurrency(data.Line13));

        y += 6;
        return y;
    }

    // ── Section B: Alternative Simplified Credit ─────────────────────────────

    private float AddSectionB(PdfPage page, float y, Form6765Data data)
    {
        y = AddSectionHeader(page, y,
            "Section B—Alternative Simplified Credit. Skip this section if you are completing Section A.");

        y = AddFormLine4Col(page, y, "14", "Certain amounts paid or incurred to energy consortia", "", FormatCurrency(data.Line14));
        y = AddFormLine4Col(page, y, "15", "Basic research payments to qualified organizations", FormatCurrency(data.Line15), "");
        y = AddFormLine4Col(page, y, "16", "Qualified organization base period amount", FormatCurrency(data.Line16), "");
        y = AddFormLine4Col(page, y, "17", "Subtract line 16 from line 15. If zero or less, enter -0-", "", FormatCurrency(data.Line17));
        y = AddFormLine4Col(page, y, "18", "Add lines 14 and 17", "", FormatCurrency(data.Line18));
        y = AddFormLine4Col(page, y, "19", "Multiply line 18 by 20% (0.20)", "", FormatCurrency(data.Line19));
        y = AddNoteRow(page, y, "Note: Complete Section F before going to line 20.");
        y = AddFormLine4Col(page, y, "20", "Total qualified research expenses (QREs). Enter amount from line 48", FormatCurrency(data.Line20), "");
        y = AddFormLine4Col(page, y, "21", "Enter your total QREs for the prior 3 tax years", FormatCurrency(data.Line21), "");
        y = AddFormLine4Col(page, y, "22", "Divide line 21 by 6.0", FormatCurrency(data.Line22), "");
        y = AddFormLine4Col(page, y, "23", "Subtract line 22 from line 20. If zero or less, enter -0-", FormatCurrency(data.Line23), "");
        y = AddFormLine4Col(page, y, "24", "Multiply line 23 by 14% (0.14). If skipped lines 22-23, multiply line 20 by 6%", "", FormatCurrency(data.Line24));
        y = AddFormLine4Col(page, y, "25", "Add lines 19 and 24", "", FormatCurrency(data.Line25));
        y = AddFormLineHighlight(page, y, "26",
            "ASC credit: multiply line 25 by 79% (0.79) if 280C elected, otherwise enter line 25",
            FormatCurrency(data.Line26));

        return y;
    }

    // ── Section C: Current Year Credit ───────────────────────────────────────

    private float AddSectionC(PdfPage page, float y, Form6765Data data)
    {
        y = AddSectionHeader(page, y, "Section C—Current Year Credit");

        y = AddFormLine3Col(page, y, "27", "Enter portion of credit from Form 8932, line 2, attributable to wages used on line 13 or 26", FormatCurrency(data.Line27));
        y = AddFormLine3Col(page, y, "28", "Subtract line 27 from line 13 or line 26 (whichever applies). If zero or less, enter -0-", FormatCurrency(data.Line28));
        y = AddFormLine3Col(page, y, "29", "Credit from partnerships, S corporations, estates, and trusts", FormatCurrency(data.Line29));
        y = AddFormLine3Col(page, y, "30", "Add lines 28 and 29", FormatCurrency(data.Line30));
        y = AddFormLine3Col(page, y, "31", "Amount allocated to beneficiaries of the estate or trust", FormatCurrency(data.Line31));
        y = AddFormLine3Col(page, y, "32", "Estates and trusts: subtract line 31 from line 30", FormatCurrency(data.Line32));

        y += 6;
        return y;
    }

    // ── Section D: Payroll Tax Election ──────────────────────────────────────

    private float AddSectionD(PdfPage page, float y, Form6765Data data)
    {
        y = AddSectionHeader(page, y,
            "Section D—Qualified Small Business Payroll Tax Election and Payroll Tax Credit. " +
            "Skip this section if the payroll tax election does not apply.");

        // Line 33a - checkbox
        DrawLabel(page, "33a", MarginLeft + 2, y, LineNumWidth, 12, GetNormalFont(8));
        DrawLabel(page, $"Check if you are a qualified small business electing the payroll tax credit: {Checkbox(data.Line33a)}",
            MarginLeft + LineNumWidth + 2, y, Desc3Width, 12, GetNormalFont(8));
        y += 14;

        // Line 33b - checkbox
        DrawLabel(page, "33b", MarginLeft + 2, y, LineNumWidth, 12, GetNormalFont(8));
        DrawLabel(page, $"Check if payroll tax is reported on a different EIN: {Checkbox(data.Line33b)}",
            MarginLeft + LineNumWidth + 2, y, Desc3Width, 12, GetNormalFont(8));
        y += 14;

        y = AddFormLine3Col(page, y, "34", "Enter portion of line 28 elected as payroll tax credit (max $500,000)", FormatCurrency(data.Line34));
        y = AddFormLine3Col(page, y, "35", "General business credit carryforward from the current year", FormatCurrency(data.Line35));
        y = AddFormLine3Col(page, y, "36", "Enter smallest of line 28, line 34, or line 35", FormatCurrency(data.Line36));

        y += 6;
        return y;
    }

    // ── Section E: Other Information ─────────────────────────────────────────

    private float AddSectionE(PdfPage page, float y, Form6765Data data)
    {
        y = AddSectionHeader(page, y, "Section E—Other Information. See instructions.");

        y = AddFormLine3Col(page, y, "37", "Enter the number of business components generating the QREs on line 5 or line 20", data.Line37.ToString());
        y = AddFormLine3Col(page, y, "38", "Enter the amount of officers' wages included on line 42", FormatCurrency(data.Line38));

        // Line 39 - Yes/No
        DrawLabel(page, "39", MarginLeft + 2, y, LineNumWidth, 12, GetNormalFont(8));
        DrawLabel(page, $"Did you acquire or dispose of any major portion of a trade or business? {Checkbox(data.Line39)} Yes  {Checkbox(!data.Line39)} No",
            MarginLeft + LineNumWidth + 2, y, Desc3Width + Amount3Width, 12, GetNormalFont(8));
        y += 14;

        // Line 40 - Yes/No
        DrawLabel(page, "40", MarginLeft + 2, y, LineNumWidth, 12, GetNormalFont(8));
        DrawLabel(page, $"Did you include any new categories of expenses as current year QREs? {Checkbox(data.Line40)} Yes  {Checkbox(!data.Line40)} No",
            MarginLeft + LineNumWidth + 2, y, Desc3Width + Amount3Width, 12, GetNormalFont(8));
        y += 14;

        // Line 41 - Yes/No with amount
        DrawLabel(page, "41", MarginLeft + 2, y, LineNumWidth, 12, GetNormalFont(8));
        DrawLabel(page, $"Did you determine QREs following the ASC 730 Directive? {Checkbox(data.Line41)} Yes  {Checkbox(!data.Line41)} No",
            MarginLeft + LineNumWidth + 2, y, Desc3Width, 12, GetNormalFont(8));
        if (data.Line41)
        {
            DrawLabel(page, FormatCurrency(data.Line41Amount),
                MarginLeft + LineNumWidth + Desc3Width, y, Amount3Width, 12, GetNormalFont(8), PdfTextAlignment.Right);
        }
        y += 14;

        y += 6;
        return y;
    }

    // ── Section F: QRE Summary ───────────────────────────────────────────────

    private float AddSectionF(PdfPage page, float y, Form6765Data data)
    {
        y = AddSectionHeader(page, y, "Section F—Qualified Research Expenses Summary. See instructions.");

        // Section G question
        DrawLabel(page, $"A  Are you required to complete Section G?  {Checkbox(data.SectionGRequired)} Yes  {Checkbox(!data.SectionGRequired)} No",
            MarginLeft + 4, y, ContentWidth, 12, GetNormalFont(8));
        y += 16;

        y = AddFormLine3Col(page, y, "42", "Total wages for qualified services for all business components", FormatCurrency(data.Line42));
        y = AddFormLine3Col(page, y, "43", "Total costs of supplies for all business components", FormatCurrency(data.Line43));
        y = AddFormLine3Col(page, y, "44", "Total rental or lease cost of computers for all business components", FormatCurrency(data.Line44));
        y = AddFormLine3Col(page, y, "45", "Total applicable amount of contract research (excluding basic research)", FormatCurrency(data.Line45));
        y = AddFormLine3Col(page, y, "46", "Enter the applicable amount of all basic research payments", FormatCurrency(data.Line46));
        y = AddFormLine3Col(page, y, "47", "Add line 45 and line 46", FormatCurrency(data.Line47));

        // Line 48 with highlight
        y = AddFormLineHighlightGreen(page, y, "48",
            "Add lines 42, 43, 44, and 47. Enter on line 5 or line 20 as appropriate",
            FormatCurrency(data.Line48));

        return y;
    }

    // ── Section G: Business Component Information ────────────────────────────

    private float AddSectionG(PdfPage page, float y, Form6765Data data)
    {
        y = AddSectionHeader(page, y,
            "Section G—Business Component Information. Complete if Section F, question A is \"Yes\".");

        if (data.BusinessComponents.Count == 0)
        {
            DrawLabel(page, "No business component information reported.",
                MarginLeft + 4, y, ContentWidth, 14, GetItalicFont(9));
            y += 20;
            return y;
        }

        // Table header
        float[] colWidths = { 30f, 140f, 80f, 80f, 80f, 80f };
        string[] headers = { "#", "Business Component", "Wages", "Supplies", "Contract", "Total QRE" };

        float x = MarginLeft;
        // Header background
        DrawRect(page, x, y, ContentWidth, 14f,
            fill: new PdfSolidBrush(new PdfColor(230, 230, 230)));

        for (int i = 0; i < headers.Length; i++)
        {
            var align = i <= 1 ? PdfTextAlignment.Left : PdfTextAlignment.Right;
            DrawLabel(page, headers[i], x + 2, y + 1, colWidths[i] - 4, 12, GetTitleFont(7), align);
            x += colWidths[i];
        }
        y += 15;

        DrawLine(page, MarginLeft, y, PageWidth - MarginRight, y, 0.5f);
        y += 2;

        // Data rows
        int rowNum = 1;
        foreach (var component in data.BusinessComponents)
        {
            if (y > PageHeight - 60) break; // Prevent overflow

            x = MarginLeft;
            var name = component.GetValueOrDefault("name")?.ToString() ?? $"Component {rowNum}";
            var wages = GetDecimalFromDict(component, "wages");
            var supplies = GetDecimalFromDict(component, "supplies");
            var contract = GetDecimalFromDict(component, "contract_research");
            var total = GetDecimalFromDict(component, "total_qre");

            string[] values = { rowNum.ToString(), name, FormatCurrency(wages), FormatCurrency(supplies), FormatCurrency(contract), FormatCurrency(total) };
            for (int i = 0; i < values.Length; i++)
            {
                var align = i <= 1 ? PdfTextAlignment.Left : PdfTextAlignment.Right;
                DrawLabel(page, values[i], x + 2, y, colWidths[i] - 4, 12, GetNormalFont(7), align);
                x += colWidths[i];
            }
            y += 13;

            // Subtle row divider
            DrawLine(page, MarginLeft, y, PageWidth - MarginRight, y, 0.25f, new PdfColor(204, 204, 204));
            y += 1;
            rowNum++;
        }

        y += 8;
        return y;
    }

    // ── Calculation Summary ──────────────────────────────────────────────────

    private float AddCalculationSummary(PdfPage page, float y, Form6765Data data)
    {
        y = AddSectionHeader(page, y, "Calculation Summary");

        float labelWidth = 300f;
        float valWidth = 160f;
        float valX = MarginLeft + labelWidth + 20;

        // Summary rows
        var summaryItems = new[]
        {
            ("Method Used", data.MethodUsed),
            ("Regular Credit (Line 13)", FormatCurrency(data.Line13)),
            ("ASC Credit (Line 26)", FormatCurrency(data.Line26)),
            ("Current Year Credit (Line 30)", FormatCurrency(data.Line30)),
        };

        foreach (var (label, value) in summaryItems)
        {
            DrawLabel(page, label, MarginLeft + 4, y, labelWidth, 14, GetNormalFont(10));
            DrawLabel(page, value, valX, y, valWidth, 14, GetNormalFont(10), PdfTextAlignment.Right);
            y += 16;
        }

        // Divider
        y += 4;
        DrawLine(page, MarginLeft, y, PageWidth - MarginRight, y, 1.5f);
        y += 6;

        // Final credit (highlighted)
        DrawRect(page, MarginLeft, y - 2, ContentWidth, 22f,
            fill: new PdfSolidBrush(new PdfColor(217, 235, 217)));
        DrawLabel(page, "FINAL RESEARCH CREDIT", MarginLeft + 4, y + 2, labelWidth, 16, GetTitleFont(12));
        DrawLabel(page, FormatCurrency(data.FinalCredit), valX, y + 2, valWidth, 16, GetTitleFont(12), PdfTextAlignment.Right);

        y += 30;
        return y;
    }

    // ── Footer ───────────────────────────────────────────────────────────────

    private void AddFooter(PdfPage page, float y, Form6765Data data)
    {
        if (y > PageHeight - 80) y = PageHeight - 80;

        DrawLine(page, MarginLeft, y, PageWidth - MarginRight, y, 0.5f, new PdfColor(153, 153, 153));
        y += 6;

        var gray = new PdfSolidBrush(new PdfColor(128, 128, 128));
        var calcDate = string.IsNullOrEmpty(data.CalculationDate)
            ? DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss")
            : data.CalculationDate;

        DrawLabel(page, "This document is a calculation summary based on IRS Form 6765 (Rev. December 2024).",
            MarginLeft, y, ContentWidth, 10, GetNormalFont(7), PdfTextAlignment.Center, gray);
        y += 10;

        DrawLabel(page, $"Generated by CalEngine Formula Engine on {calcDate}",
            MarginLeft, y, ContentWidth, 10, GetNormalFont(7), PdfTextAlignment.Center, gray);
        y += 10;

        var refNum = string.IsNullOrEmpty(data.ReferenceNumber) ? "N/A" : data.ReferenceNumber;
        DrawLabel(page, $"Reference Number: {refNum} | Tax Year: {data.TaxYear}",
            MarginLeft, y, ContentWidth, 10, GetNormalFont(7), PdfTextAlignment.Center, gray);
        y += 14;

        DrawLabel(page, "This is not an official IRS form. Consult with a tax professional before filing.",
            MarginLeft, y, ContentWidth, 10, GetTitleFont(7), PdfTextAlignment.Center, gray);
    }

    // ── Shared Layout Helpers ────────────────────────────────────────────────

    private float AddPageHeader(PdfPage page, float y, string text)
    {
        DrawLabel(page, text, MarginLeft, y, ContentWidth, 12, GetNormalFont(8), PdfTextAlignment.Right);
        y += 16;
        return y;
    }

    private float AddSectionHeader(PdfPage page, float y, string text)
    {
        float height = text.Length > 80 ? 26f : 16f;

        // Background bar
        DrawRect(page, MarginLeft, y, ContentWidth, height,
            fill: new PdfSolidBrush(new PdfColor(230, 230, 230)));

        DrawLabel(page, text, MarginLeft + 4, y + 2, ContentWidth - 8, height - 2, GetTitleFont(8));

        return y + height + 4;
    }

    /// <summary>
    /// 4-column form line: LineNum | Description | MidAmount | Amount
    /// </summary>
    private float AddFormLine4Col(PdfPage page, float y,
        string lineNum, string description, string midAmount, string amount)
    {
        float x = MarginLeft;
        var amountFill = new PdfSolidBrush(new PdfColor(230, 237, 255));
        var thinBorder = new PdfPen(new PdfColor(0, 0, 0), 0.25f);

        // Line number
        DrawLabel(page, lineNum, x + 2, y, LineNumWidth - 4, 12, GetNormalFont(8), PdfTextAlignment.Center);
        x += LineNumWidth;

        // Description
        DrawLabel(page, description, x + 2, y, DescWidth - 4, 12, GetNormalFont(8));
        x += DescWidth;

        // Mid amount column
        DrawRect(page, x, y - 1, MidAmountWidth, 12, fill: amountFill, border: thinBorder);
        if (!string.IsNullOrEmpty(midAmount))
        {
            DrawLabel(page, midAmount, x, y, MidAmountWidth - 4, 12, GetNormalFont(8), PdfTextAlignment.Right);
        }
        x += MidAmountWidth;

        // Right amount column
        DrawRect(page, x, y - 1, AmountWidth, 12, fill: amountFill, border: thinBorder);
        if (!string.IsNullOrEmpty(amount))
        {
            DrawLabel(page, amount, x, y, AmountWidth - 4, 12, GetNormalFont(8), PdfTextAlignment.Right);
        }

        // Bottom line
        y += 13;
        DrawLine(page, MarginLeft, y, PageWidth - MarginRight, y, 0.25f, new PdfColor(191, 191, 191));
        return y + 1;
    }

    /// <summary>
    /// 3-column form line: LineNum | Description | Amount
    /// </summary>
    private float AddFormLine3Col(PdfPage page, float y,
        string lineNum, string description, string amount)
    {
        float x = MarginLeft;
        var amountFill = new PdfSolidBrush(new PdfColor(230, 237, 255));
        var thinBorder = new PdfPen(new PdfColor(0, 0, 0), 0.25f);

        DrawLabel(page, lineNum, x + 2, y, LineNumWidth - 4, 12, GetNormalFont(8), PdfTextAlignment.Center);
        x += LineNumWidth;

        DrawLabel(page, description, x + 2, y, Desc3Width - 4, 12, GetNormalFont(8));
        x += Desc3Width;

        DrawRect(page, x, y - 1, Amount3Width, 12, fill: amountFill, border: thinBorder);
        DrawLabel(page, amount, x, y, Amount3Width - 4, 12, GetNormalFont(8), PdfTextAlignment.Right);

        y += 13;
        DrawLine(page, MarginLeft, y, PageWidth - MarginRight, y, 0.25f, new PdfColor(191, 191, 191));
        return y + 1;
    }

    /// <summary>
    /// Highlighted form line (gray background) for totals.
    /// </summary>
    private float AddFormLineHighlight(PdfPage page, float y,
        string lineNum, string description, string amount)
    {
        var amountFill = new PdfSolidBrush(new PdfColor(230, 237, 255));
        var thinBorder = new PdfPen(new PdfColor(0, 0, 0), 0.25f);

        // Background
        DrawRect(page, MarginLeft, y - 1, ContentWidth, 15f,
            fill: new PdfSolidBrush(new PdfColor(242, 242, 242)));

        DrawLabel(page, lineNum, MarginLeft + 2, y, LineNumWidth - 4, 12, GetTitleFont(8), PdfTextAlignment.Center);
        DrawLabel(page, description, MarginLeft + LineNumWidth + 2, y, DescWidth + MidAmountWidth - 4, 12, GetTitleFont(8));
        DrawRect(page,
            MarginLeft + LineNumWidth + DescWidth + MidAmountWidth, y - 1, AmountWidth, 12,
            fill: amountFill, border: thinBorder);
        DrawLabel(page, amount, MarginLeft + LineNumWidth + DescWidth + MidAmountWidth, y, AmountWidth - 4, 12,
            GetTitleFont(9), PdfTextAlignment.Right);

        y += 15;
        DrawLine(page, MarginLeft, y, PageWidth - MarginRight, y, 0.5f);
        return y + 2;
    }

    /// <summary>
    /// Highlighted form line with green background for QRE total.
    /// </summary>
    private float AddFormLineHighlightGreen(PdfPage page, float y,
        string lineNum, string description, string amount)
    {
        var amountFill = new PdfSolidBrush(new PdfColor(230, 237, 255));
        var thinBorder = new PdfPen(new PdfColor(0, 0, 0), 0.25f);

        DrawRect(page, MarginLeft, y - 1, ContentWidth, 15f,
            fill: new PdfSolidBrush(new PdfColor(230, 242, 230)));

        DrawLabel(page, lineNum, MarginLeft + 2, y, LineNumWidth - 4, 12, GetTitleFont(8), PdfTextAlignment.Center);
        DrawLabel(page, description, MarginLeft + LineNumWidth + 2, y, Desc3Width - 4, 12, GetTitleFont(8));
        DrawRect(page,
            MarginLeft + LineNumWidth + Desc3Width, y - 1, Amount3Width, 12,
            fill: amountFill, border: thinBorder);
        DrawLabel(page, amount, MarginLeft + LineNumWidth + Desc3Width, y, Amount3Width - 4, 12,
            GetTitleFont(9), PdfTextAlignment.Right);

        y += 15;
        DrawLine(page, MarginLeft, y, PageWidth - MarginRight, y, 0.5f);
        return y + 2;
    }

    private float AddNoteRow(PdfPage page, float y, string note)
    {
        DrawLabel(page, note, MarginLeft + LineNumWidth + 2, y, DescWidth + MidAmountWidth + AmountWidth, 12,
            GetItalicFont(7));
        return y + 13;
    }

    // ── Formatting Helpers ───────────────────────────────────────────────────

    private static string FormatCurrency(decimal amount) => $"${amount:N2}";

    private static string FormatPercentage(decimal amount) => $"{amount:N2}%";

    private static string FormatEin(string ein)
    {
        ein = ein.Replace("-", "").Replace(" ", "");
        return ein.Length == 9 ? $"{ein[..2]}-{ein[2..]}" : ein;
    }

    private static string Checkbox(bool value) => value ? "[X]" : "[ ]";

    private static decimal GetDecimalFromDict(Dictionary<string, object> dict, string key)
    {
        if (!dict.TryGetValue(key, out var val)) return 0;
        try { return Convert.ToDecimal(val); }
        catch { return 0; }
    }
}
