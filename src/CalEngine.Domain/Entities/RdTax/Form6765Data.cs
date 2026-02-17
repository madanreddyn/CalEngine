using CalEngine.Domain.Entities;

namespace CalEngine.Domain.Entities.RdTax;

/// <summary>
/// Comprehensive data structure for IRS Form 6765 fields.
/// Matches the official IRS Form 6765 (Rev. December 2024) structure.
/// </summary>
public class Form6765Data
{
    // Header Information
    public string TaxpayerName { get; set; } = string.Empty;
    public string TaxpayerEin { get; set; } = string.Empty;
    public int TaxYear { get; set; }
    public string FiscalYearEnd { get; set; } = string.Empty;
    public string ReferenceNumber { get; set; } = string.Empty;
    public string CalculationDate { get; set; } = string.Empty;

    // Question A & B
    public bool Election280C { get; set; }
    public bool ControlledGroup { get; set; }

    // Section A - Regular Credit (Lines 1-13)
    public decimal Line1 { get; set; }   // Energy consortia amounts
    public decimal Line2 { get; set; }   // Basic research payments to qualified organizations
    public decimal Line3 { get; set; }   // Qualified organization base period amount
    public decimal Line4 { get; set; }   // Line 2 minus Line 3
    public decimal Line5 { get; set; }   // Total QREs (from line 48)
    public decimal Line6 { get; set; }   // Fixed-base percentage (max 16%)
    public decimal Line7 { get; set; }   // Average annual gross receipts
    public decimal Line8 { get; set; }   // Line 7 x Line 6
    public decimal Line9 { get; set; }   // Line 5 minus Line 8
    public decimal Line10 { get; set; }  // Line 5 x 50%
    public decimal Line11 { get; set; }  // Smaller of Line 9 or Line 10
    public decimal Line12 { get; set; }  // Lines 1 + 4 + 11
    public decimal Line13 { get; set; }  // Regular credit (Line 12 x 15.8% or 20%)

    // Section B - Alternative Simplified Credit (Lines 14-26)
    public decimal Line14 { get; set; }  // Energy consortia amounts (ASC)
    public decimal Line15 { get; set; }  // Basic research payments (ASC)
    public decimal Line16 { get; set; }  // Qualified org base period amount (ASC)
    public decimal Line17 { get; set; }  // Line 15 minus Line 16
    public decimal Line18 { get; set; }  // Lines 14 + 17
    public decimal Line19 { get; set; }  // Line 18 x 20%
    public decimal Line20 { get; set; }  // Total QREs (from line 48)
    public decimal Line21 { get; set; }  // Prior 3 years total QREs
    public decimal Line22 { get; set; }  // Line 21 / 6
    public decimal Line23 { get; set; }  // Line 20 minus Line 22
    public decimal Line24 { get; set; }  // Line 23 x 14% (or Line 20 x 6%)
    public decimal Line25 { get; set; }  // Lines 19 + 24
    public decimal Line26 { get; set; }  // ASC credit (Line 25 x 79% if 280C elected)

    // Section C - Current Year Credit (Lines 27-32)
    public decimal Line27 { get; set; }  // Form 8932 credit portion
    public decimal Line28 { get; set; }  // Line 13/26 minus Line 27
    public decimal Line29 { get; set; }  // Pass-through credits
    public decimal Line30 { get; set; }  // Lines 28 + 29
    public decimal Line31 { get; set; }  // Beneficiary allocation
    public decimal Line32 { get; set; }  // Estates/trusts credit

    // Section D - Payroll Tax Election (Lines 33-36)
    public bool Line33a { get; set; }    // Qualified small business election
    public bool Line33b { get; set; }    // Payroll tax on different EIN
    public decimal Line34 { get; set; }  // Payroll tax credit portion (max $500,000)
    public decimal Line35 { get; set; }  // General business credit carryforward
    public decimal Line36 { get; set; }  // Final payroll tax credit amount

    // Section E - Other Information (Lines 37-41)
    public int Line37 { get; set; }      // Number of business components
    public decimal Line38 { get; set; }  // Officers' wages in line 42
    public bool Line39 { get; set; }     // Business acquisition/disposal
    public bool Line40 { get; set; }     // New QRE categories
    public bool Line41 { get; set; }     // ASC 730 Directive used
    public decimal Line41Amount { get; set; }  // ASC 730 amount

    // Section F - QRE Summary (Lines 42-48)
    public bool SectionGRequired { get; set; }
    public decimal Line42 { get; set; }  // Total wages for qualified services
    public decimal Line43 { get; set; }  // Total cost of supplies
    public decimal Line44 { get; set; }  // Total computer rental/lease
    public decimal Line45 { get; set; }  // Contract research (excluding basic)
    public decimal Line46 { get; set; }  // Basic research payments
    public decimal Line47 { get; set; }  // Lines 45 + 46
    public decimal Line48 { get; set; }  // Total QREs (42+43+44+47)

    // Section G - Business Component Information
    public List<Dictionary<string, object>> BusinessComponents { get; set; } = new();

    // Calculation Summary
    public string MethodUsed { get; set; } = "ASC";
    public decimal FinalCredit { get; set; }

    /// <summary>
    /// Populate this Form6765Data from job output data and taxpayer information.
    /// </summary>
    public static Form6765Data FromJobOutput(
        List<JobOutputData> jobOutputs,
        Dictionary<string, object>? taxpayerInfo = null,
        string referenceNumber = "")
    {
        var data = new Form6765Data
        {
            ReferenceNumber = referenceNumber,
            CalculationDate = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss")
        };

        if (taxpayerInfo is not null)
        {
            data.TaxpayerName = GetString(taxpayerInfo, "legal_name", GetString(taxpayerInfo, "taxpayer_name"));
            data.TaxpayerEin = GetString(taxpayerInfo, "ein", GetString(taxpayerInfo, "taxpayer_ein"));
            if (taxpayerInfo.TryGetValue("tax_year", out var ty))
                data.TaxYear = Convert.ToInt32(ty);
            if (taxpayerInfo.TryGetValue("reduced_credit_election", out var rce))
                data.Election280C = Convert.ToBoolean(rce);
            if (taxpayerInfo.TryGetValue("controlled_group_member", out var cgm))
                data.ControlledGroup = Convert.ToBoolean(cgm);
        }

        var outputDict = jobOutputs.ToDictionary(o => o.SheetName, o => o.Rows);

        // Extract QRE Summary (Section F - Lines 42-48)
        if (outputDict.TryGetValue("O_QRESummary", out var qreSummary))
        {
            foreach (var item in qreSummary)
            {
                var category = GetString(item, "category").ToLowerInvariant();
                var amount = GetDecimal(item, "amount");

                if (category.Contains("wage"))
                    data.Line42 = amount;
                else if (category.Contains("supply") || category.Contains("supplies"))
                    data.Line43 = amount;
                else if (category.Contains("computer"))
                    data.Line44 = amount;
                else if (category.Contains("contract") && !category.Contains("basic"))
                    data.Line45 = amount;
                else if (category.Contains("basic"))
                    data.Line46 = amount;
                else if (category.Contains("total"))
                    data.Line48 = amount;
            }
        }

        if (data.Line47 == 0) data.Line47 = data.Line45 + data.Line46;
        if (data.Line48 == 0) data.Line48 = data.Line42 + data.Line43 + data.Line44 + data.Line47;
        data.Line5 = data.Line48;
        data.Line20 = data.Line48;

        // Extract Regular Method (Section A)
        if (outputDict.TryGetValue("O_RegularMethod", out var regularMethod))
        {
            foreach (var item in regularMethod)
            {
                var step = GetString(item, "step").ToLowerInvariant();
                var amount = GetDecimal(item, "amount");

                if (step.Contains("fixed_base") || step.Contains("line_6"))
                    data.Line6 = amount;
                else if (step.Contains("gross_receipts") || step.Contains("line_7"))
                    data.Line7 = amount;
                else if (step.Contains("base_amount") || step.Contains("line_8"))
                    data.Line8 = amount;
                else if (step.Contains("excess") || step.Contains("line_9"))
                    data.Line9 = amount;
                else if (step.Contains("fifty_pct") || step.Contains("line_10"))
                    data.Line10 = amount;
                else if (step.Contains("smaller") || step.Contains("line_11"))
                    data.Line11 = amount;
                else if (step.Contains("total_base") || step.Contains("line_12"))
                    data.Line12 = amount;
                else if (step.Contains("regular_credit") || step.Contains("line_13") || step.Contains("credit"))
                    data.Line13 = amount;
            }
        }

        // Extract ASC Method (Section B)
        if (outputDict.TryGetValue("O_ASCMethod", out var ascMethod))
        {
            foreach (var item in ascMethod)
            {
                var step = GetString(item, "step").ToLowerInvariant();
                var amount = GetDecimal(item, "amount");

                if (step.Contains("prior_3_year") || step.Contains("line_21"))
                    data.Line21 = amount;
                else if (step.Contains("divide_6") || step.Contains("avg_prior") || step.Contains("line_22"))
                    data.Line22 = amount;
                else if (step.Contains("excess") || step.Contains("line_23"))
                    data.Line23 = amount;
                else if (step.Contains("base_credit") || step.Contains("14_pct") || step.Contains("line_24"))
                    data.Line24 = amount;
                else if (step.Contains("total_credit") || step.Contains("line_25"))
                    data.Line25 = amount;
                else if (step.Contains("asc_credit") || step.Contains("line_26") || step.Contains("final"))
                    data.Line26 = amount;
            }
        }

        // Extract Method Comparison
        if (outputDict.TryGetValue("O_MethodComparison", out var comparison))
        {
            foreach (var item in comparison)
            {
                var metric = GetString(item, "method", GetString(item, "metric")).ToLowerInvariant();
                if (metric.Contains("recommended") || metric.Contains("selected"))
                    data.MethodUsed = GetString(item, "value", GetString(item, "method", "ASC"));
                if (metric.Contains("final"))
                    data.FinalCredit = GetDecimal(item, "credit_amount", GetDecimal(item, "value"));
            }
        }

        // Extract Credit Limitation (Section C)
        if (outputDict.TryGetValue("O_CreditLimitation", out var creditLimitation))
        {
            foreach (var item in creditLimitation)
            {
                var step = GetString(item, "step").ToLowerInvariant();
                var amount = GetDecimal(item, "amount");

                if (step.Contains("line_28") || step.Contains("net_credit"))
                    data.Line28 = amount;
                else if (step.Contains("line_30") || step.Contains("total_current"))
                    data.Line30 = amount;
            }
        }

        // Extract direct Form 6765 output if available
        if (outputDict.TryGetValue("O_Form6765", out var form6765))
        {
            var lineMapping = BuildLineMapping();
            foreach (var item in form6765)
            {
                var lineNum = GetString(item, "line_number").Trim();
                if (lineMapping.TryGetValue(lineNum, out var setter))
                    setter(data, item);
            }
        }

        // Calculate Section C if not set
        if (data.Line28 == 0)
        {
            var creditUsed = data.MethodUsed == "Regular" ? data.Line13 : data.Line26;
            data.Line28 = Math.Max(creditUsed - data.Line27, 0);
        }

        if (data.Line30 == 0)
            data.Line30 = data.Line28 + data.Line29;

        if (data.FinalCredit == 0)
        {
            data.FinalCredit = data.MethodUsed == "Regular" ? data.Line13 : data.Line26;
            if (data.Line30 > 0) data.FinalCredit = data.Line30;
        }

        return data;
    }

    /// <summary>
    /// Convert from the legacy Form6765Output to the comprehensive Form6765Data.
    /// </summary>
    public static Form6765Data FromLegacyOutput(Form6765Output legacy, string taxpayerName = "", string ein = "", int taxYear = 0)
    {
        return new Form6765Data
        {
            TaxpayerName = taxpayerName,
            TaxpayerEin = ein,
            TaxYear = taxYear,
            // Map legacy Regular Method fields
            Line42 = legacy.Line1Wages,
            Line43 = legacy.Line2Supplies,
            Line45 = legacy.Line3ContractResearch,
            Line44 = legacy.Line4ComputerTime,
            Line48 = legacy.Line5TotalQre,
            Line5 = legacy.Line5TotalQre,
            Line8 = legacy.Line6BaseAmount,
            Line9 = legacy.Line7Excess,
            Line13 = legacy.Line8Credit,
            // Map legacy ASC Method fields
            Line20 = legacy.Line24CurrentQre,
            Line21 = legacy.Line25PriorYearQre + legacy.Line26SecondPriorQre + legacy.Line27ThirdPriorQre,
            Line26 = legacy.Line31Credit,
            // Final
            MethodUsed = legacy.MethodUsed,
            FinalCredit = legacy.FinalCredit,
            CalculationDate = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss"),
        };
    }

    private static Dictionary<string, Action<Form6765Data, Dictionary<string, object?>>> BuildLineMapping()
    {
        return new Dictionary<string, Action<Form6765Data, Dictionary<string, object?>>>
        {
            ["1"] = (d, i) => d.Line1 = GetDecimal(i, "amount"),
            ["2"] = (d, i) => d.Line2 = GetDecimal(i, "amount"),
            ["3"] = (d, i) => d.Line3 = GetDecimal(i, "amount"),
            ["4"] = (d, i) => d.Line4 = GetDecimal(i, "amount"),
            ["5"] = (d, i) => d.Line5 = GetDecimal(i, "amount"),
            ["6"] = (d, i) => d.Line6 = GetDecimal(i, "amount"),
            ["7"] = (d, i) => d.Line7 = GetDecimal(i, "amount"),
            ["8"] = (d, i) => d.Line8 = GetDecimal(i, "amount"),
            ["9"] = (d, i) => d.Line9 = GetDecimal(i, "amount"),
            ["10"] = (d, i) => d.Line10 = GetDecimal(i, "amount"),
            ["11"] = (d, i) => d.Line11 = GetDecimal(i, "amount"),
            ["12"] = (d, i) => d.Line12 = GetDecimal(i, "amount"),
            ["13"] = (d, i) => d.Line13 = GetDecimal(i, "amount"),
            ["14"] = (d, i) => d.Line14 = GetDecimal(i, "amount"),
            ["15"] = (d, i) => d.Line15 = GetDecimal(i, "amount"),
            ["16"] = (d, i) => d.Line16 = GetDecimal(i, "amount"),
            ["17"] = (d, i) => d.Line17 = GetDecimal(i, "amount"),
            ["18"] = (d, i) => d.Line18 = GetDecimal(i, "amount"),
            ["19"] = (d, i) => d.Line19 = GetDecimal(i, "amount"),
            ["20"] = (d, i) => d.Line20 = GetDecimal(i, "amount"),
            ["21"] = (d, i) => d.Line21 = GetDecimal(i, "amount"),
            ["22"] = (d, i) => d.Line22 = GetDecimal(i, "amount"),
            ["23"] = (d, i) => d.Line23 = GetDecimal(i, "amount"),
            ["24"] = (d, i) => d.Line24 = GetDecimal(i, "amount"),
            ["25"] = (d, i) => d.Line25 = GetDecimal(i, "amount"),
            ["26"] = (d, i) => d.Line26 = GetDecimal(i, "amount"),
            ["27"] = (d, i) => d.Line27 = GetDecimal(i, "amount"),
            ["28"] = (d, i) => d.Line28 = GetDecimal(i, "amount"),
            ["29"] = (d, i) => d.Line29 = GetDecimal(i, "amount"),
            ["30"] = (d, i) => d.Line30 = GetDecimal(i, "amount"),
            ["31"] = (d, i) => d.Line31 = GetDecimal(i, "amount"),
            ["32"] = (d, i) => d.Line32 = GetDecimal(i, "amount"),
            ["34"] = (d, i) => d.Line34 = GetDecimal(i, "amount"),
            ["35"] = (d, i) => d.Line35 = GetDecimal(i, "amount"),
            ["36"] = (d, i) => d.Line36 = GetDecimal(i, "amount"),
            ["37"] = (d, i) => d.Line37 = (int)GetDecimal(i, "amount"),
            ["38"] = (d, i) => d.Line38 = GetDecimal(i, "amount"),
            ["42"] = (d, i) => d.Line42 = GetDecimal(i, "amount"),
            ["43"] = (d, i) => d.Line43 = GetDecimal(i, "amount"),
            ["44"] = (d, i) => d.Line44 = GetDecimal(i, "amount"),
            ["45"] = (d, i) => d.Line45 = GetDecimal(i, "amount"),
            ["46"] = (d, i) => d.Line46 = GetDecimal(i, "amount"),
            ["47"] = (d, i) => d.Line47 = GetDecimal(i, "amount"),
            ["48"] = (d, i) => d.Line48 = GetDecimal(i, "amount"),
        };
    }

    private static string GetString(Dictionary<string, object?>? dict, string key, string fallback = "")
    {
        if (dict is null) return fallback;
        return dict.TryGetValue(key, out var val) ? val?.ToString() ?? fallback : fallback;
    }

    private static decimal GetDecimal(Dictionary<string, object?>? dict, string key, decimal fallback = 0)
    {
        if (dict is null) return fallback;
        if (!dict.TryGetValue(key, out var val) || val is null) return fallback;
        try { return Convert.ToDecimal(val); }
        catch { return fallback; }
    }

}
