using CalEngine.Application.Interfaces;
using CalEngine.Domain.Entities;
using CalEngine.Domain.Entities.RdTax;
using CalEngine.Domain.Enums;
using CalEngine.Domain.Interfaces;
using CalEngine.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace CalEngine.Infrastructure.Processors;

public class RDTaxProcessor : IProcessor
{
    private readonly ReactorModel _model;
    private readonly IExcelService _excelService;
    private readonly ILogger<RDTaxProcessor> _logger;

    public RDTaxProcessor(ReactorModel model, IExcelService excelService, ILogger<RDTaxProcessor> logger)
    {
        _model = model;
        _excelService = excelService;
        _logger = logger;
    }

    public byte[] GenerateTemplate() => _excelService.GenerateTemplate(_model);

    public List<string> ValidateInput(byte[] fileContent)
    {
        var errors = new List<string>();
        try
        {
            var sheets = _excelService.ReadExcelFile(fileContent);
            var required = new[] { "I_Taxpayer", "I_TaxYear" };
            foreach (var r in required)
                if (!sheets.ContainsKey(r)) errors.Add($"Missing required sheet: {r}");
        }
        catch (Exception ex) { errors.Add($"Failed to read Excel file: {ex.Message}"); }
        return errors;
    }

    public ProcessorResult Process(byte[] fileContent, ReactorJob job)
    {
        try
        {
            _logger.LogInformation("[RDTaxProcessor] ===== Starting R&D Tax processing for job {JobId} =====", job.JobId);

            var sheets = _excelService.ReadExcelFile(fileContent);
            _logger.LogInformation("[RDTaxProcessor] Sheets read: {SheetNames}", string.Join(", ", sheets.Keys));
            foreach (var (name, rows) in sheets)
            {
                _logger.LogInformation("[RDTaxProcessor] Sheet '{SheetName}': {RowCount} rows", name, rows.Count);
                if (rows.Count > 0)
                    _logger.LogInformation("[RDTaxProcessor] Sheet '{SheetName}' keys: [{Keys}]",
                        name, string.Join(", ", rows[0].Keys));
                job.AddInputData(name, rows);
            }

            // Build calculation context
            var calc = new USRDTaxCreditCalculation();

            // Parse taxpayer
            var taxpayerRows = sheets.GetValueOrDefault("I_Taxpayer") ?? new();
            _logger.LogInformation("[RDTaxProcessor] I_Taxpayer rows: {Count}", taxpayerRows.Count);
            if (taxpayerRows.Count > 0)
            {
                var tp = taxpayerRows[0];
                calc.Taxpayer = new Taxpayer
                {
                    LegalName = GetStr(tp, "legal_name"),
                    Ein = GetStr(tp, "ein"),
                    IsStartup = GetBool(tp, "is_startup")
                };
                _logger.LogInformation("[RDTaxProcessor] Taxpayer: {Name}, EIN={Ein}, IsStartup={IsStartup}",
                    calc.Taxpayer.LegalName, calc.Taxpayer.Ein, calc.Taxpayer.IsStartup);
            }

            // Parse tax year
            var tyRows = sheets.GetValueOrDefault("I_TaxYear") ?? new();
            var reducedCredit = false;
            _logger.LogInformation("[RDTaxProcessor] I_TaxYear rows: {Count}", tyRows.Count);
            if (tyRows.Count > 0)
            {
                var ty = tyRows[0];
                reducedCredit = GetBool(ty, "reduced_credit");
                calc.TaxYear = new TaxYear
                {
                    TaxYearValue = (int)GetDecimal(ty, "tax_year"),
                    FederalTaxLiability = GetDecimal(ty, "federal_tax_liability"),
                    TentativeMinimumTax = GetDecimal(ty, "tentative_min_tax")
                };
                _logger.LogInformation("[RDTaxProcessor] TaxYear={Year}, FedTaxLiability={FTL}, TMT={TMT}, ReducedCredit={RC}",
                    calc.TaxYear.TaxYearValue, calc.TaxYear.FederalTaxLiability,
                    calc.TaxYear.TentativeMinimumTax, reducedCredit);
            }

            // Parse wage QREs
            var wageRows = sheets.GetValueOrDefault("I_WageQRE") ?? new();
            _logger.LogInformation("[RDTaxProcessor] I_WageQRE rows: {Count}", wageRows.Count);
            if (wageRows.Count > 0)
                _logger.LogInformation("[RDTaxProcessor] I_WageQRE first row keys: [{Keys}]",
                    string.Join(", ", wageRows[0].Keys));
            calc.WageQres = wageRows.Select((w, idx) =>
            {
                var wages = GetDecimal(w, "w2_wages");
                var qualifiedPct = GetDecimal(w, "qualified");
                if (idx < 3)
                    _logger.LogInformation("[RDTaxProcessor] WageQRE[{Idx}]: w2_wages={Wages}, qualified={Pct}, computed_qre={Qre}",
                        idx, wages, qualifiedPct, wages * qualifiedPct / 100m);
                return new QREWageDetail
                {
                    EmployeeId = GetStr(w, "employee_id"),
                    EmployeeName = GetStr(w, "employee_name"),
                    TotalW2Wages = wages,
                    QualifiedWagePercentage = qualifiedPct,
                    QualifiedWageAmount = wages * qualifiedPct / 100m
                };
            }).ToList();
            var totalWageQre = calc.WageQres.Sum(w => w.QualifiedWageAmount);
            _logger.LogInformation("[RDTaxProcessor] Total wage QRE: {Total} from {Count} employees",
                totalWageQre, calc.WageQres.Count);

            // Parse supply QREs
            var supplyRows = sheets.GetValueOrDefault("I_SupplyQRE") ?? new();
            _logger.LogInformation("[RDTaxProcessor] I_SupplyQRE rows: {Count}", supplyRows.Count);
            calc.SupplyQres = supplyRows.Select(s => new QRESupplyDetail
            {
                VendorName = GetStr(s, "vendor_name"),
                QualifiedAmount = GetDecimal(s, "qualified_amount")
            }).ToList();
            var totalSupplyQre = calc.SupplyQres.Sum(s => s.QualifiedAmount);
            _logger.LogInformation("[RDTaxProcessor] Total supply QRE: {Total}", totalSupplyQre);

            // Parse contract QREs
            var contractRows = sheets.GetValueOrDefault("I_ContractQRE") ?? new();
            _logger.LogInformation("[RDTaxProcessor] I_ContractQRE rows: {Count}", contractRows.Count);
            calc.ContractQres = contractRows.Select(c =>
            {
                var isConsortium = GetBool(c, "qr_consortium");
                return new QREContractResearch
                {
                    ContractorName = GetStr(c, "contractor_name"),
                    QualifiedAmount = GetDecimal(c, "qualified_amount"),
                    QrcPercentage = GetDecimal(c, "qrc_percentage", isConsortium ? 75m : 65m),
                    SubstantialRightsRetained = GetBool(c, "rights_retained", true),
                    ForeignResearchFlag = GetBool(c, "foreign_research")
                };
            }).ToList();
            var totalContractQre = calc.ContractQres
                .Where(c => !c.ForeignResearchFlag && c.SubstantialRightsRetained)
                .Sum(c => c.QualifiedAmount * c.QrcPercentage / 100m);
            _logger.LogInformation("[RDTaxProcessor] Total contract QRE: {Total}", totalContractQre);

            // Parse computer QREs
            var computerRows = sheets.GetValueOrDefault("I_ComputerQRE") ?? new();
            _logger.LogInformation("[RDTaxProcessor] I_ComputerQRE rows: {Count}", computerRows.Count);
            calc.ComputerQres = computerRows.Select(c =>
            {
                var leaseAmount = GetDecimal(c, "lease_amount");
                var qualifiedPct = GetDecimal(c, "qualified");
                var qualifiedAmount = GetDecimal(c, "qualified_amount");
                if (qualifiedAmount == 0m && leaseAmount > 0m)
                    qualifiedAmount = leaseAmount * qualifiedPct / 100m;
                return new QREComputerLease
                {
                    VendorName = GetStr(c, "vendor_name"),
                    QualifiedAmount = qualifiedAmount
                };
            }).ToList();
            var totalComputerQre = calc.ComputerQres.Sum(c => c.QualifiedAmount);
            _logger.LogInformation("[RDTaxProcessor] Total computer QRE: {Total}", totalComputerQre);

            // Parse base period
            var bpRows = sheets.GetValueOrDefault("I_BasePeriod") ?? new();
            _logger.LogInformation("[RDTaxProcessor] I_BasePeriod rows: {Count}", bpRows.Count);
            calc.BasePeriodData = bpRows.Select(b => new BasePeriodData
            {
                BaseYear = (int)GetDecimal(b, "year"),
                GrossReceipts = GetDecimal(b, "gross_receipts"),
                QualifiedResearchExpenses = GetDecimal(b, "qre_amount")
            }).ToList();

            // Prior year QREs and gross receipts
            var priorQreRows = sheets.GetValueOrDefault("I_PriorYearQRE") ?? new();
            var priorQres = priorQreRows.Select(p => GetDecimal(p, "qre_amount")).ToList();
            _logger.LogInformation("[RDTaxProcessor] Prior year QREs ({Count}): [{Values}]",
                priorQres.Count, string.Join(", ", priorQres));

            var grRows = sheets.GetValueOrDefault("I_GrossReceipts") ?? new();
            var priorGr = grRows.Select(g => GetDecimal(g, "gross_receipts")).ToList();
            _logger.LogInformation("[RDTaxProcessor] Gross receipts ({Count}): [{Values}]",
                priorGr.Count, string.Join(", ", priorGr));

            // Run calculation
            _logger.LogInformation("[RDTaxProcessor] Running full calculation: totalQREs={Total}, reducedCredit={RC}",
                totalWageQre + totalSupplyQre + totalContractQre + totalComputerQre, reducedCredit);
            var engine = new RDTaxCreditEngine(calc);
            var results = engine.RunFullCalculation(priorQres, priorGr, reducedCredit);

            // Log calculation results
            var calcQres = (Dictionary<string, decimal>)results["qres"];
            _logger.LogInformation("[RDTaxProcessor] ===== Calculation Results =====");
            _logger.LogInformation("[RDTaxProcessor] QREs: wage={Wage}, supply={Supply}, contract={Contract}, computer={Computer}, total={Total}",
                calcQres["wage_qre"], calcQres["supply_qre"], calcQres["contract_qre"], calcQres["computer_qre"], calcQres["total_qre"]);

            var calcRegular = (RegularMethodCalculation)results["regular_method"];
            _logger.LogInformation("[RDTaxProcessor] Regular: FBP={FBP}, AvgGR={AvgGR}, Base={Base}, Excess={Excess}, Credit={Credit}",
                calcRegular.FixedBasePercentage, calcRegular.AverageAnnualGr4yr, calcRegular.BaseAmount,
                calcRegular.ExcessQre, calcRegular.FinalRegularCredit);

            var calcAsc = (ASCMethodCalculation)results["asc_method"];
            _logger.LogInformation("[RDTaxProcessor] ASC: AvgQRE={Avg}, 50%={FiftyPct}, Excess={Excess}, Credit={Credit}",
                calcAsc.AverageQre3yr, calcAsc.FiftyPercentAvg, calcAsc.ExcessOverFiftyPct, calcAsc.FinalAscCredit);

            var calcComparison = (MethodComparison)results["method_comparison"];
            _logger.LogInformation("[RDTaxProcessor] Method comparison: elected={Method}, finalCredit={Credit}",
                calcComparison.ElectedMethod, calcComparison.FinalCreditClaimed);

            if (engine.Warnings.Count > 0)
                _logger.LogWarning("[RDTaxProcessor] Warnings: {Warnings}", string.Join("; ", engine.Warnings));

            // Build output sheets
            var qres = (Dictionary<string, decimal>)results["qres"];
            job.AddOutputData("O_QRESummary", new List<Dictionary<string, object?>>
            {
                new() { ["category"] = "Wages", ["amount"] = qres["wage_qre"], ["qre_category"] = "Wages", ["total_amount"] = qres["wage_qre"] },
                new() { ["category"] = "Supplies", ["amount"] = qres["supply_qre"], ["qre_category"] = "Supplies", ["total_amount"] = qres["supply_qre"] },
                new() { ["category"] = "Contract Research", ["amount"] = qres["contract_qre"], ["qre_category"] = "Contract Research", ["total_amount"] = qres["contract_qre"] },
                new() { ["category"] = "Computer", ["amount"] = qres["computer_qre"], ["qre_category"] = "Computer", ["total_amount"] = qres["computer_qre"] },
                new() { ["category"] = "Total", ["amount"] = qres["total_qre"], ["qre_category"] = "Total", ["total_amount"] = qres["total_qre"] }
            });

            var regular = (RegularMethodCalculation)results["regular_method"];
            var line10 = qres["total_qre"] * 0.50m;
            var line11 = Math.Min(regular.ExcessQre, line10);
            var line12 = qres["wage_qre"] + qres["computer_qre"] + line11;
            job.AddOutputData("O_RegularMethod", new List<Dictionary<string, object?>>
            {
                new() { ["step"] = "fixed_base_percentage", ["amount"] = regular.FixedBasePercentage, ["description"] = "Fixed base percentage" },
                new() { ["step"] = "gross_receipts_avg_4yr", ["amount"] = regular.AverageAnnualGr4yr, ["description"] = "Average annual gross receipts (4yr)" },
                new() { ["step"] = "base_amount", ["amount"] = regular.BaseAmount, ["description"] = "Base amount" },
                new() { ["step"] = "excess_qre", ["amount"] = regular.ExcessQre, ["description"] = "Excess QRE" },
                new() { ["step"] = "fifty_pct", ["amount"] = line10, ["description"] = "50% of current year QREs" },
                new() { ["step"] = "credit_base", ["amount"] = line11, ["description"] = "Smaller of excess QRE or 50% of QREs" },
                new() { ["step"] = "total_base", ["amount"] = line12, ["description"] = "Sum of wages, computer, and credit base" },
                new() { ["step"] = "regular_credit", ["amount"] = regular.FinalRegularCredit, ["description"] = "Regular method credit" }
            });

            var asc = (ASCMethodCalculation)results["asc_method"];
            var prior3Total = priorQres.Sum();
            var ascBaseCredit = asc.ExcessOverFiftyPct * asc.AscCreditRate / 100m;
            job.AddOutputData("O_ASCMethod", new List<Dictionary<string, object?>>
            {
                new() { ["step"] = "prior_3_year_qre", ["amount"] = prior3Total, ["description"] = "Prior 3 years total QREs" },
                new() { ["step"] = "avg_prior_qre", ["amount"] = asc.AverageQre3yr, ["description"] = "Average prior QRE (3yr)" },
                new() { ["step"] = "excess_qre", ["amount"] = asc.ExcessOverFiftyPct, ["description"] = "Excess over 50% average" },
                new() { ["step"] = "base_credit", ["amount"] = ascBaseCredit, ["description"] = "ASC base credit" },
                new() { ["step"] = "total_credit", ["amount"] = asc.FinalAscCredit, ["description"] = "Total ASC credit" },
                new() { ["step"] = "asc_credit", ["amount"] = asc.FinalAscCredit, ["description"] = "Final ASC credit" }
            });

            var comparison = (MethodComparison)results["method_comparison"];
            job.AddOutputData("O_MethodComparison", new List<Dictionary<string, object?>>
            {
                new()
                {
                    ["metric"] = "recommended_method",
                    ["method"] = comparison.ElectedMethod.ToString(),
                    ["value"] = comparison.ElectedMethod.ToString(),
                    ["recommended_method"] = comparison.ElectedMethod.ToString()
                },
                new()
                {
                    ["metric"] = "final_credit",
                    ["credit_amount"] = comparison.FinalCreditClaimed,
                    ["value"] = comparison.FinalCreditClaimed
                },
                new() { ["metric"] = "regular_credit", ["value"] = comparison.RegularCreditAmount },
                new() { ["metric"] = "asc_credit", ["value"] = comparison.AscCreditAmount }
            });

            var limitation = (CreditLimitation)results["credit_limitation"];
            job.AddOutputData("O_CreditLimitation", new List<Dictionary<string, object?>>
            {
                new() { ["step"] = "net_credit", ["amount"] = limitation.CreditUtilizedCurrent, ["description"] = "Credit after Form 8932" },
                new() { ["step"] = "total_current_credit", ["amount"] = limitation.CurrentYearCredit, ["description"] = "Total current year credit" },
                new() { ["step"] = "regular_tax", ["amount"] = limitation.RegularTaxLiability, ["description"] = "Regular tax liability" },
                new() { ["step"] = "carryforward", ["amount"] = limitation.CreditCarryforward, ["description"] = "Credit carryforward" }
            });

            var form = (Form6765Output)results["form_6765"];
            job.AddOutputData("O_Form6765", new List<Dictionary<string, object?>>
            {
                new() { ["line_number"] = "1", ["description"] = "Wages", ["amount"] = form.Line1Wages },
                new() { ["line_number"] = "2", ["description"] = "Supplies", ["amount"] = form.Line2Supplies },
                new() { ["line_number"] = "3", ["description"] = "Contract research", ["amount"] = form.Line3ContractResearch },
                new() { ["line_number"] = "4", ["description"] = "Computer time", ["amount"] = form.Line4ComputerTime },
                new() { ["line_number"] = "5", ["description"] = "Total QRE", ["amount"] = form.Line5TotalQre },
                new() { ["line_number"] = "8", ["description"] = "Regular credit", ["amount"] = form.Line8Credit },
                new() { ["line_number"] = "31", ["description"] = "ASC credit", ["amount"] = form.Line31Credit },
                new() { ["line_number"] = "final", ["description"] = "Final credit", ["amount"] = form.FinalCredit },
                new() { ["line_number"] = "method", ["description"] = "Method used", ["amount"] = form.MethodUsed }
            });

            return ProcessorResult.Ok(warnings: engine.Warnings.ToList());
        }
        catch (Exception ex)
        {
            return ProcessorResult.Fail($"R&D Tax processing error: {ex.Message}");
        }
    }

    public byte[] GenerateOutputExcel(ReactorJob job)
    {
        var sheets = new Dictionary<string, List<Dictionary<string, object?>>>();
        foreach (var output in job.OutputData) sheets[output.SheetName] = output.Rows;
        return _excelService.WriteExcelFile(sheets);
    }

    private static decimal GetDecimal(Dictionary<string, object?> row, string key, decimal defaultVal = 0m) =>
        row.TryGetValue(key, out var v) && v is not null ? Convert.ToDecimal(v) : defaultVal;

    private static string GetStr(Dictionary<string, object?> row, string key) =>
        row.TryGetValue(key, out var v) ? v?.ToString() ?? "" : "";

    private static bool GetBool(Dictionary<string, object?> row, string key, bool defaultVal = false) =>
        row.TryGetValue(key, out var v) && v is not null ? Convert.ToBoolean(v) : defaultVal;
}
