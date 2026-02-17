using CalEngine.Application.Interfaces;
using CalEngine.Domain.Entities;
using CalEngine.Domain.Interfaces;
using CalEngine.Domain.ValueObjects;

namespace CalEngine.Infrastructure.Processors;

public class SalesCompensationProcessor : IProcessor
{
    private readonly ReactorModel _model;
    private readonly IExcelService _excelService;

    public SalesCompensationProcessor(ReactorModel model, IExcelService excelService)
    {
        _model = model;
        _excelService = excelService;
    }

    public byte[] GenerateTemplate() => _excelService.GenerateTemplate(_model);

    public List<string> ValidateInput(byte[] fileContent)
    {
        var errors = new List<string>();
        try
        {
            var sheets = _excelService.ReadExcelFile(fileContent);
            foreach (var inputSheet in _model.InputSheets)
            {
                if (!sheets.ContainsKey(inputSheet.Name))
                    errors.Add($"Missing required sheet: {inputSheet.Name}");
            }
        }
        catch (Exception ex) { errors.Add($"Failed to read Excel file: {ex.Message}"); }
        return errors;
    }

    public ProcessorResult Process(byte[] fileContent, ReactorJob job)
    {
        try
        {
            var sheets = _excelService.ReadExcelFile(fileContent);

            // Store input data
            foreach (var (name, rows) in sheets)
                job.AddInputData(name, rows);

            var reps = sheets.GetValueOrDefault("I_SalesReps") ?? new();
            var transactions = sheets.GetValueOrDefault("I_SalesTransactions") ?? new();
            var rules = sheets.GetValueOrDefault("I_CommissionRules") ?? new();

            // Calculate net sales per transaction
            foreach (var txn in transactions)
            {
                var total = GetDecimal(txn, "total_amount");
                var discount = GetDecimal(txn, "discount_pct");
                txn["net_sale_amount"] = total * (1 - discount / 100m);
            }

            // Calculate total sales per rep
            var repSales = transactions.GroupBy(t => GetStr(t, "rep_id"))
                .ToDictionary(g => g.Key, g => g.Sum(t => GetDecimal(t, "net_sale_amount")));

            // Build rep summary
            var repSummary = new List<Dictionary<string, object?>>();
            foreach (var rep in reps)
            {
                var repId = GetStr(rep, "rep_id");
                var totalSales = repSales.GetValueOrDefault(repId, 0m);
                var quota = GetDecimal(rep, "quota");
                var attainment = quota > 0 ? totalSales / quota * 100 : 0m;
                var commRate = GetDecimal(rep, "commission_rate");
                var baseComm = totalSales * commRate / 100m;
                var baseSalary = GetDecimal(rep, "base_salary");

                // Find matching tier
                var multiplier = 1m;
                var bonus = 0m;
                foreach (var rule in rules)
                {
                    var min = GetDecimal(rule, "min_attainment");
                    var max = GetDecimal(rule, "max_attainment");
                    if (attainment >= min && attainment <= max)
                    {
                        multiplier = GetDecimal(rule, "commission_multiplier");
                        bonus = GetDecimal(rule, "bonus_amount");
                        break;
                    }
                }

                var accelerated = baseComm * multiplier;
                var totalComp = baseSalary + accelerated + bonus;

                repSummary.Add(new Dictionary<string, object?>
                {
                    ["rep_id"] = repId, ["rep_name"] = rep.GetValueOrDefault("rep_name"),
                    ["region"] = rep.GetValueOrDefault("region"), ["total_sales"] = totalSales,
                    ["quota"] = quota, ["attainment_pct"] = Math.Round(attainment, 2),
                    ["base_salary"] = baseSalary, ["base_commission"] = Math.Round(baseComm, 2),
                    ["accelerated_commission"] = Math.Round(accelerated, 2), ["bonus_amount"] = bonus,
                    ["total_compensation"] = Math.Round(totalComp, 2)
                });
            }
            job.AddOutputData("O_RepSummary", repSummary);

            // Region summary
            var regionSummary = repSummary.GroupBy(r => r["region"]?.ToString() ?? "Unknown")
                .Select(g => new Dictionary<string, object?>
                {
                    ["region"] = g.Key, ["total_sales"] = g.Sum(r => GetDecimal(r, "total_sales")),
                    ["total_quota"] = g.Sum(r => GetDecimal(r, "quota")),
                    ["total_commission"] = g.Sum(r => GetDecimal(r, "accelerated_commission")),
                    ["total_compensation"] = g.Sum(r => GetDecimal(r, "total_compensation")),
                    ["rep_count"] = g.Count()
                }).ToList();
            job.AddOutputData("O_RegionSummary", regionSummary);

            // Transaction detail
            var txnDetail = transactions.Select(t => new Dictionary<string, object?>
            {
                ["transaction_id"] = t.GetValueOrDefault("transaction_id"),
                ["rep_id"] = t.GetValueOrDefault("rep_id"),
                ["transaction_date"] = t.GetValueOrDefault("transaction_date"),
                ["total_amount"] = t.GetValueOrDefault("total_amount"),
                ["net_sale_amount"] = t.GetValueOrDefault("net_sale_amount")
            }).ToList();
            job.AddOutputData("O_TransactionDetail", txnDetail);

            // Company summary
            var companySummary = new List<Dictionary<string, object?>>
            {
                new() { ["metric"] = "Total Sales", ["value"] = repSummary.Sum(r => GetDecimal(r, "total_sales")) },
                new() { ["metric"] = "Total Commissions", ["value"] = repSummary.Sum(r => GetDecimal(r, "accelerated_commission")) },
                new() { ["metric"] = "Total Compensation", ["value"] = repSummary.Sum(r => GetDecimal(r, "total_compensation")) },
                new() { ["metric"] = "Rep Count", ["value"] = reps.Count }
            };
            job.AddOutputData("O_CompanySummary", companySummary);

            return ProcessorResult.Ok();
        }
        catch (Exception ex)
        {
            return ProcessorResult.Fail($"Processing error: {ex.Message}");
        }
    }

    public byte[] GenerateOutputExcel(ReactorJob job)
    {
        var sheets = new Dictionary<string, List<Dictionary<string, object?>>>();
        foreach (var output in job.OutputData)
            sheets[output.SheetName] = output.Rows;
        return _excelService.WriteExcelFile(sheets);
    }

    private static decimal GetDecimal(Dictionary<string, object?> row, string key) =>
        row.TryGetValue(key, out var v) && v is not null ? Convert.ToDecimal(v) : 0m;

    private static string GetStr(Dictionary<string, object?> row, string key) =>
        row.TryGetValue(key, out var v) ? v?.ToString() ?? "" : "";
}
