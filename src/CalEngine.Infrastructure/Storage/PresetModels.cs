using CalEngine.Domain.Entities;

namespace CalEngine.Infrastructure.Storage;

public static class PresetModels
{
    public static ReactorModel CreateSalesCompensationModel() => new()
    {
        ModelId = "Model001",
        Name = "Sales Compensation Calculator",
        Version = "1.0.0",
        Description = "Calculate sales representative compensation including commissions, bonuses, and accelerators.",
        ProcessorType = "sales_compensation",
        Tags = new List<string> { "sales", "compensation", "commission", "payroll" },
        InputSheets = new List<SheetDefinition>
        {
            new() { Name = "I_SalesReps", Title = "Sales Representatives", Description = "Sales rep master data", Columns = new List<ColumnDefinition>
            {
                new() { Name = "rep_id", DataType = "string", Required = true },
                new() { Name = "rep_name", DataType = "string", Required = true },
                new() { Name = "region", DataType = "string", Required = true },
                new() { Name = "territory", DataType = "string" },
                new() { Name = "base_salary", DataType = "decimal", Required = true },
                new() { Name = "commission_rate", DataType = "decimal", Required = true },
                new() { Name = "quota", DataType = "decimal", Required = true },
            }},
            new() { Name = "I_SalesTransactions", Title = "Sales Transactions", Columns = new List<ColumnDefinition>
            {
                new() { Name = "transaction_id", DataType = "string", Required = true },
                new() { Name = "rep_id", DataType = "string", Required = true },
                new() { Name = "transaction_date", DataType = "date", Required = true },
                new() { Name = "customer_id", DataType = "string", Required = true },
                new() { Name = "product_sku", DataType = "string", Required = true },
                new() { Name = "quantity", DataType = "integer", Required = true },
                new() { Name = "unit_price", DataType = "decimal", Required = true },
                new() { Name = "total_amount", DataType = "decimal", Required = true },
                new() { Name = "discount_pct", DataType = "decimal" },
            }},
            new() { Name = "I_CommissionRules", Title = "Commission Rules", Columns = new List<ColumnDefinition>
            {
                new() { Name = "rule_id", DataType = "string", Required = true },
                new() { Name = "tier_name", DataType = "string", Required = true },
                new() { Name = "min_attainment", DataType = "decimal", Required = true },
                new() { Name = "max_attainment", DataType = "decimal", Required = true },
                new() { Name = "commission_multiplier", DataType = "decimal", Required = true },
                new() { Name = "bonus_amount", DataType = "decimal" },
            }},
            new() { Name = "I_SPIFFs", Title = "SPIFFs and Bonuses", Columns = new List<ColumnDefinition>
            {
                new() { Name = "spiff_id", DataType = "string", Required = true },
                new() { Name = "product_sku", DataType = "string" },
                new() { Name = "start_date", DataType = "date", Required = true },
                new() { Name = "end_date", DataType = "date", Required = true },
                new() { Name = "bonus_per_unit", DataType = "decimal", Required = true },
                new() { Name = "max_bonus", DataType = "decimal" },
            }},
        },
        Formulas = new List<FormulaDefinition>
        {
            new() { Name = "net_sale", Expression = "total_amount * (1 - discount_pct / 100)", Level = "row", OutputColumn = "net_sale_amount" },
            new() { Name = "total_sales_by_rep", Expression = "SUM(net_sale_amount)", Level = "group", GroupBy = new() { "rep_id" }, OutputColumn = "total_sales" },
            new() { Name = "quota_attainment", Expression = "(total_sales / quota) * 100", Level = "row", OutputColumn = "attainment_pct" },
            new() { Name = "base_commission", Expression = "total_sales * (commission_rate / 100)", Level = "row", OutputColumn = "base_commission" },
            new() { Name = "accelerator_commission", Expression = "base_commission * commission_multiplier", Level = "row", OutputColumn = "accelerated_commission" },
            new() { Name = "total_compensation", Expression = "base_salary + accelerated_commission + bonus_amount", Level = "row", OutputColumn = "total_compensation" },
            new() { Name = "grand_total", Expression = "SUM(total_compensation)", Level = "table", OutputColumn = "company_total_compensation" },
        },
        OutputSheets = new List<SheetDefinition>
        {
            new() { Name = "O_RepSummary", Title = "Rep Compensation Summary", IsInput = false },
            new() { Name = "O_RegionSummary", Title = "Region Summary", IsInput = false },
            new() { Name = "O_TransactionDetail", Title = "Transaction Detail", IsInput = false },
            new() { Name = "O_CompanySummary", Title = "Company Summary", IsInput = false, HasMultipleRows = false },
        },
        MaxRows = 10_000_000
    };

    public static ReactorModel CreateRDTaxModel() => new()
    {
        ModelId = "Model002",
        Name = "US R&D Tax Credit Calculator",
        Version = "1.0.0",
        Description = "Calculate US R&D Tax Credits under IRC Section 41, supporting Regular and ASC methods, state credits, and Form 6765.",
        ProcessorType = "rd_tax",
        Tags = new List<string> { "tax", "rd", "credit", "form6765", "federal", "state" },
        InputSheets = new List<SheetDefinition>
        {
            new() { Name = "I_Taxpayer", Title = "Taxpayer Information", HasMultipleRows = false },
            new() { Name = "I_TaxYear", Title = "Tax Year Configuration", HasMultipleRows = false },
            new() { Name = "I_WageQRE", Title = "Wage QRE Details" },
            new() { Name = "I_SupplyQRE", Title = "Supply QRE Details" },
            new() { Name = "I_ContractQRE", Title = "Contract Research QRE" },
            new() { Name = "I_ComputerQRE", Title = "Computer Lease QRE" },
            new() { Name = "I_BasePeriod", Title = "Base Period Data" },
            new() { Name = "I_PriorYearQRE", Title = "Prior Year QRE" },
            new() { Name = "I_GrossReceipts", Title = "Gross Receipts History" },
            new() { Name = "I_StateConfig", Title = "State Credit Configuration" },
            new() { Name = "I_Projects", Title = "Research Projects" },
        },
        Formulas = new List<FormulaDefinition>
        {
            new() { Name = "wage_qre", Expression = "w2_wages * qualified_pct / 100", Level = "row", OutputColumn = "wage_qre" },
            new() { Name = "total_wage_qre", Expression = "SUM(wage_qre)", Level = "table", OutputColumn = "total_wage_qre" },
            new() { Name = "contract_qre", Expression = "qualified_amount * 0.65", Level = "row", OutputColumn = "contract_qre" },
            new() { Name = "regular_credit", Expression = "0.20 * max(total_qre - base_amount, 0)", Level = "table", OutputColumn = "regular_credit" },
            new() { Name = "asc_credit", Expression = "0.14 * max(total_qre - 0.50 * avg_3yr_qre, 0)", Level = "table", OutputColumn = "asc_credit" },
        },
        OutputSheets = new List<SheetDefinition>
        {
            new() { Name = "O_QRESummary", Title = "QRE Summary", IsInput = false },
            new() { Name = "O_RegularMethod", Title = "Regular Method Calculation", IsInput = false },
            new() { Name = "O_ASCMethod", Title = "ASC Method Calculation", IsInput = false },
            new() { Name = "O_MethodComparison", Title = "Method Comparison", IsInput = false },
            new() { Name = "O_CreditLimitation", Title = "Credit Limitation", IsInput = false },
            new() { Name = "O_StateCredits", Title = "State Credits", IsInput = false },
            new() { Name = "O_Form6765", Title = "Form 6765 Output", IsInput = false },
        },
        Metadata = new Dictionary<string, object>
        {
            ["irc_section"] = "41",
            ["form"] = "6765",
            ["supports_asc"] = true,
            ["supports_regular"] = true,
            ["supports_state_credits"] = true
        }
    };
}
