using System.Collections.Concurrent;
using System.Text.Json;
using CalEngine.Domain.Entities.Form6765;
using CalEngine.Domain.Enums;

namespace CalEngine.Infrastructure.Storage;

public class Form6765MappingStore
{
    private readonly ConcurrentDictionary<string, Form6765MappingConfig> _configs = new();
    private static readonly List<Form6765Field> _fieldDefinitions = InitializeFieldDefinitions();

    public Form6765MappingStore()
    {
        LoadFromDisk();
        EnsureDefaultConfig();
    }

    // Field definitions
    public static List<Form6765Field> GetFieldDefinitions() => _fieldDefinitions;

    // CRUD
    public Form6765MappingConfig Create(Form6765MappingConfig config)
    {
        if (config.IsDefault)
            foreach (var c in _configs.Values.Where(c => c.IsDefault)) c.IsDefault = false;
        _configs[config.ConfigId] = config;
        return config;
    }

    public Form6765MappingConfig? Get(string configId) =>
        _configs.TryGetValue(configId, out var config) ? config : null;

    public Form6765MappingConfig? GetDefault() =>
        _configs.Values.FirstOrDefault(c => c.IsDefault && c.IsActive);

    public List<Form6765MappingConfig> GetAll() => _configs.Values.ToList();

    public Form6765MappingConfig? Update(string configId, Action<Form6765MappingConfig> update)
    {
        if (!_configs.TryGetValue(configId, out var config)) return null;
        update(config);
        config.UpdatedAt = DateTime.UtcNow;
        return config;
    }

    public bool Delete(string configId)
    {
        if (_configs.TryGetValue(configId, out var config) && config.IsDefault) return false;
        return _configs.TryRemove(configId, out _);
    }

    public List<Form6765MappingConfig> Search(string? name = null, string? modelId = null, List<string>? tags = null, bool? isActive = null)
    {
        var results = _configs.Values.AsEnumerable();
        if (name is not null) results = results.Where(c => c.Name.Contains(name, StringComparison.OrdinalIgnoreCase));
        if (modelId is not null) results = results.Where(c => c.ModelId == modelId);
        if (tags is not null && tags.Count > 0) results = results.Where(c => tags.Any(t => c.Tags.Contains(t)));
        if (isActive is not null) results = results.Where(c => c.IsActive == isActive);
        return results.ToList();
    }

    // Field mapping ops
    public FieldMapping? AddMapping(string configId, FieldMapping mapping)
    {
        if (!_configs.TryGetValue(configId, out var config)) return null;
        var existing = config.Mappings.FindIndex(m => m.FieldId == mapping.FieldId);
        if (existing >= 0) config.Mappings[existing] = mapping;
        else config.Mappings.Add(mapping);
        config.UpdatedAt = DateTime.UtcNow;
        return mapping;
    }

    public bool DeleteMapping(string configId, string mappingId)
    {
        if (!_configs.TryGetValue(configId, out var config)) return false;
        return config.Mappings.RemoveAll(m => m.MappingId == mappingId) > 0;
    }

    public Form6765MappingConfig Clone(string configId, string newName)
    {
        if (!_configs.TryGetValue(configId, out var original)) throw new KeyNotFoundException(configId);
        var clone = new Form6765MappingConfig
        {
            Name = newName,
            Description = original.Description,
            Version = original.Version,
            ModelId = original.ModelId,
            IsDefault = false,
            IsActive = true,
            Tags = new List<string>(original.Tags),
            Mappings = original.Mappings.Select(m => new FieldMapping
            {
                FieldId = m.FieldId, SourceType = m.SourceType, SheetName = m.SheetName,
                ColumnName = m.ColumnName, RowIndex = m.RowIndex, MetadataKeyPath = m.MetadataKeyPath,
                Transformation = m.Transformation, FormatString = m.FormatString,
                DefaultValue = m.DefaultValue, Condition = m.Condition, Notes = m.Notes
            }).ToList()
        };
        _configs[clone.ConfigId] = clone;
        return clone;
    }

    private void EnsureDefaultConfig()
    {
        if (_configs.Values.Any(c => c.IsDefault)) return;
        var defaultConfig = new Form6765MappingConfig
        {
            Name = "Default R&D Tax Credit Mapping",
            Description = "Standard mapping for Model002 R&D Tax Credit calculations",
            ModelId = "model002",
            IsDefault = true,
            Tags = new() { "rd-tax", "form-6765", "default" },
            Mappings = CreateDefaultMappings()
        };
        _configs[defaultConfig.ConfigId] = defaultConfig;
    }

    private void LoadFromDisk()
    {
        var searchDirs = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "data", "mappings"),
            Path.Combine(Directory.GetCurrentDirectory(), "data", "mappings"),
            Path.Combine(Directory.GetCurrentDirectory(), "src", "CalEngine.Api", "data", "mappings"),
            Path.Combine(Directory.GetCurrentDirectory(), "dotnet", "src", "CalEngine.Api", "data", "mappings")
        };

        foreach (var dir in searchDirs)
        {
            if (!Directory.Exists(dir)) continue;
            foreach (var file in Directory.GetFiles(dir, "*.json"))
            {
                try
                {
                    var json = File.ReadAllText(file);
                    var config = DeserializeMappingConfig(json);
                    if (config is not null && !string.IsNullOrEmpty(config.ConfigId))
                        _configs.TryAdd(config.ConfigId, config);
                }
                catch { /* skip malformed files */ }
            }
        }
    }

    private static Form6765MappingConfig? DeserializeMappingConfig(string json)
    {
        try
        {
            var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            var config = new Form6765MappingConfig
            {
                ConfigId = GetJsonString(root, "config_id") ?? Guid.NewGuid().ToString(),
                Name = GetJsonString(root, "name") ?? "Loaded Mapping",
                Description = GetJsonString(root, "description"),
                Version = GetJsonString(root, "version") ?? "1.0",
                ModelId = GetJsonString(root, "model_id"),
                IsDefault = GetJsonBool(root, "is_default"),
                IsActive = GetJsonBool(root, "is_active", true),
                Tags = GetJsonStringArray(root, "tags")
            };

            if (root.TryGetProperty("mappings", out var mappingsElement) && mappingsElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var m in mappingsElement.EnumerateArray())
                {
                    config.Mappings.Add(new FieldMapping
                    {
                        MappingId = GetJsonString(m, "mapping_id") ?? Guid.NewGuid().ToString(),
                        FieldId = GetJsonString(m, "form_field_id") ?? GetJsonString(m, "field_id") ?? "",
                        SourceType = ParseSourceType(GetJsonString(m, "source_type")),
                        SheetName = GetJsonString(m, "sheet_name"),
                        ColumnName = GetJsonString(m, "column_name"),
                        RowIndex = GetJsonInt(m, "row_index"),
                        MetadataKeyPath = GetJsonString(m, "metadata_key") ?? GetJsonString(m, "metadata_key_path"),
                        Transformation = GetJsonString(m, "transformation"),
                        FormatString = GetJsonString(m, "format_string"),
                        DefaultValue = GetJsonString(m, "default_value"),
                        Condition = GetJsonString(m, "condition"),
                        Notes = GetJsonString(m, "notes")
                    });
                }
            }

            return config.Mappings.Count > 0 ? config : null;
        }
        catch
        {
            return null;
        }
    }

    private static JobDataSource ParseSourceType(string? sourceType)
    {
        if (string.IsNullOrEmpty(sourceType)) return JobDataSource.Output;
        return sourceType.ToLowerInvariant() switch
        {
            "input" => JobDataSource.Input,
            "output" => JobDataSource.Output,
            "metadata" => JobDataSource.Metadata,
            "computed" => JobDataSource.Computed,
            _ => JobDataSource.Output
        };
    }

    private static string? GetJsonString(JsonElement el, string prop)
    {
        if (el.TryGetProperty(prop, out var val) && val.ValueKind == JsonValueKind.String)
            return val.GetString();
        return null;
    }

    private static bool GetJsonBool(JsonElement el, string prop, bool defaultVal = false)
    {
        if (el.TryGetProperty(prop, out var val))
        {
            if (val.ValueKind == JsonValueKind.True) return true;
            if (val.ValueKind == JsonValueKind.False) return false;
        }
        return defaultVal;
    }

    private static int? GetJsonInt(JsonElement el, string prop)
    {
        if (el.TryGetProperty(prop, out var val))
        {
            if (val.ValueKind == JsonValueKind.Number) return val.GetInt32();
        }
        return null;
    }

    private static List<string> GetJsonStringArray(JsonElement el, string prop)
    {
        var result = new List<string>();
        if (el.TryGetProperty(prop, out var val) && val.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in val.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String)
                    result.Add(item.GetString()!);
            }
        }
        return result;
    }

    private static List<FieldMapping> CreateDefaultMappings() => new()
    {
        // ── Header ──
        new() { FieldId = "taxpayer_name", SourceType = JobDataSource.Input, SheetName = "I_Taxpayer", ColumnName = "legal_name", RowIndex = 0 },
        new() { FieldId = "identifying_number", SourceType = JobDataSource.Input, SheetName = "I_Taxpayer", ColumnName = "ein", RowIndex = 0 },

        // ── Section F - QRE Summary (Lines 42-48) ──
        // These use O_QRESummary with category-based conditions
        new() { FieldId = "line_42", SourceType = JobDataSource.Output, SheetName = "O_QRESummary", ColumnName = "amount", Condition = "category == 'Wages'", FormatString = "currency" },
        new() { FieldId = "line_43", SourceType = JobDataSource.Output, SheetName = "O_QRESummary", ColumnName = "amount", Condition = "category == 'Supplies'", FormatString = "currency" },
        new() { FieldId = "line_44", SourceType = JobDataSource.Output, SheetName = "O_QRESummary", ColumnName = "amount", Condition = "category == 'Computer'", FormatString = "currency" },
        new() { FieldId = "line_45", SourceType = JobDataSource.Output, SheetName = "O_QRESummary", ColumnName = "amount", Condition = "category == 'Contract Research'", FormatString = "currency" },
        new() { FieldId = "line_48", SourceType = JobDataSource.Output, SheetName = "O_QRESummary", ColumnName = "amount", Condition = "category == 'Total'", FormatString = "currency" },

        // ── Section A - Regular Credit (Lines 1-13) ──
        // Lines 1-4 are typically zero (energy consortia / basic research)
        new() { FieldId = "line_1", SourceType = JobDataSource.Output, SheetName = "O_Form6765", ColumnName = "amount", Condition = "line_number == '1'", FormatString = "currency", DefaultValue = "0" },
        new() { FieldId = "line_2", SourceType = JobDataSource.Output, SheetName = "O_Form6765", ColumnName = "amount", Condition = "line_number == '2'", FormatString = "currency", DefaultValue = "0" },
        new() { FieldId = "line_3", SourceType = JobDataSource.Output, SheetName = "O_Form6765", ColumnName = "amount", Condition = "line_number == '3'", FormatString = "currency", DefaultValue = "0" },
        new() { FieldId = "line_4", SourceType = JobDataSource.Output, SheetName = "O_Form6765", ColumnName = "amount", Condition = "line_number == '4'", FormatString = "currency", DefaultValue = "0" },
        new() { FieldId = "line_5", SourceType = JobDataSource.Output, SheetName = "O_Form6765", ColumnName = "amount", Condition = "line_number == '5'", FormatString = "currency" },
        new() { FieldId = "line_6", SourceType = JobDataSource.Output, SheetName = "O_RegularMethod", ColumnName = "amount", Condition = "step == 'fixed_base_percentage'", FormatString = "percent" },
        new() { FieldId = "line_7", SourceType = JobDataSource.Output, SheetName = "O_RegularMethod", ColumnName = "amount", Condition = "step == 'gross_receipts_avg_4yr'", FormatString = "currency" },
        new() { FieldId = "line_8", SourceType = JobDataSource.Output, SheetName = "O_RegularMethod", ColumnName = "amount", Condition = "step == 'base_amount'", FormatString = "currency" },
        new() { FieldId = "line_9", SourceType = JobDataSource.Output, SheetName = "O_RegularMethod", ColumnName = "amount", Condition = "step == 'excess_qre'", FormatString = "currency" },
        new() { FieldId = "line_10", SourceType = JobDataSource.Output, SheetName = "O_RegularMethod", ColumnName = "amount", Condition = "step == 'fifty_pct'", FormatString = "currency" },
        new() { FieldId = "line_11", SourceType = JobDataSource.Output, SheetName = "O_RegularMethod", ColumnName = "amount", Condition = "step == 'credit_base'", FormatString = "currency" },
        new() { FieldId = "line_12", SourceType = JobDataSource.Output, SheetName = "O_RegularMethod", ColumnName = "amount", Condition = "step == 'total_base'", FormatString = "currency" },
        new() { FieldId = "line_13", SourceType = JobDataSource.Output, SheetName = "O_RegularMethod", ColumnName = "amount", Condition = "step == 'regular_credit'", FormatString = "currency" },

        // ── Section B - ASC Method (Lines 14-26) ──
        // Lines 14-19 are typically zero (energy consortia / basic research for ASC)
        new() { FieldId = "line_20", SourceType = JobDataSource.Output, SheetName = "O_QRESummary", ColumnName = "amount", Condition = "category == 'Total'", FormatString = "currency" },
        new() { FieldId = "line_21", SourceType = JobDataSource.Output, SheetName = "O_ASCMethod", ColumnName = "amount", Condition = "step == 'prior_3_year_qre'", FormatString = "currency" },
        new() { FieldId = "line_22", SourceType = JobDataSource.Output, SheetName = "O_ASCMethod", ColumnName = "amount", Condition = "step == 'avg_prior_qre'", FormatString = "currency" },
        new() { FieldId = "line_23", SourceType = JobDataSource.Output, SheetName = "O_ASCMethod", ColumnName = "amount", Condition = "step == 'excess_qre'", FormatString = "currency" },
        new() { FieldId = "line_24", SourceType = JobDataSource.Output, SheetName = "O_ASCMethod", ColumnName = "amount", Condition = "step == 'base_credit'", FormatString = "currency" },
        new() { FieldId = "line_25", SourceType = JobDataSource.Output, SheetName = "O_ASCMethod", ColumnName = "amount", Condition = "step == 'total_credit'", FormatString = "currency" },
        new() { FieldId = "line_26", SourceType = JobDataSource.Output, SheetName = "O_ASCMethod", ColumnName = "amount", Condition = "step == 'asc_credit'", FormatString = "currency" },

        // ── Section C - Current Year Credit (Lines 27-32) ──
        new() { FieldId = "line_27", SourceType = JobDataSource.Output, SheetName = "O_MethodComparison", ColumnName = "value", Condition = "metric == 'final_credit'", FormatString = "currency" },
        new() { FieldId = "line_30", SourceType = JobDataSource.Output, SheetName = "O_CreditLimitation", ColumnName = "amount", Condition = "step == 'total_current_credit'", FormatString = "currency" },

        // ── Section D - Payroll (Lines 33-36) ──
        // Populated from input/metadata when available

        // ── Section E - Other Information (Lines 37-41) ──
        // Populated from input/metadata when available
    };

    private static List<Form6765Field> InitializeFieldDefinitions() => new()
    {
        // Header
        new() { FieldId = "taxpayer_name", LineNumber = "Header", Section = Form6765Section.Header, DataType = FieldDataType.String, Required = true, Description = "Name of entity claiming credit" },
        new() { FieldId = "identifying_number", LineNumber = "Header", Section = Form6765Section.Header, DataType = FieldDataType.String, Required = true, Description = "EIN or SSN" },
        new() { FieldId = "election_280c", LineNumber = "A", Section = Form6765Section.Header, DataType = FieldDataType.Boolean, Description = "Section 280C(c)(3) reduced credit election" },
        new() { FieldId = "controlled_group", LineNumber = "B", Section = Form6765Section.Header, DataType = FieldDataType.Boolean, Description = "Member of controlled group or common control" },
        // Section A - Regular Credit
        new() { FieldId = "line_1", LineNumber = "1", Section = Form6765Section.SectionA, DataType = FieldDataType.Currency, Description = "Paid or incurred to energy research consortia" },
        new() { FieldId = "line_2", LineNumber = "2", Section = Form6765Section.SectionA, DataType = FieldDataType.Currency, Description = "Basic research payments to qualified organizations" },
        new() { FieldId = "line_3", LineNumber = "3", Section = Form6765Section.SectionA, DataType = FieldDataType.Currency, Description = "Qualified organization base period amount" },
        new() { FieldId = "line_4", LineNumber = "4", Section = Form6765Section.SectionA, DataType = FieldDataType.Currency, Description = "Subtract line 3 from line 2" },
        new() { FieldId = "line_5", LineNumber = "5", Section = Form6765Section.SectionA, DataType = FieldDataType.Currency, Required = true, Description = "Wages for qualified services" },
        new() { FieldId = "line_6", LineNumber = "6", Section = Form6765Section.SectionA, DataType = FieldDataType.Currency, Description = "Cost of supplies" },
        new() { FieldId = "line_7", LineNumber = "7", Section = Form6765Section.SectionA, DataType = FieldDataType.Currency, Description = "Rental or lease costs of computers" },
        new() { FieldId = "line_8", LineNumber = "8", Section = Form6765Section.SectionA, DataType = FieldDataType.Currency, Description = "Contract research expenses" },
        new() { FieldId = "line_9", LineNumber = "9", Section = Form6765Section.SectionA, DataType = FieldDataType.Currency, Description = "Total qualified research expenses" },
        new() { FieldId = "line_10", LineNumber = "10", Section = Form6765Section.SectionA, DataType = FieldDataType.Percentage, Description = "Fixed-base percentage" },
        new() { FieldId = "line_11", LineNumber = "11", Section = Form6765Section.SectionA, DataType = FieldDataType.Currency, Description = "Average annual gross receipts" },
        new() { FieldId = "line_12", LineNumber = "12", Section = Form6765Section.SectionA, DataType = FieldDataType.Currency, Description = "Base amount (line 10 * line 11)" },
        new() { FieldId = "line_13", LineNumber = "13", Section = Form6765Section.SectionA, DataType = FieldDataType.Currency, Description = "Regular research credit" },
        // Section B - ASC Method
        new() { FieldId = "line_14", LineNumber = "14", Section = Form6765Section.SectionB, DataType = FieldDataType.Currency, Description = "Certain amounts paid to energy consortia" },
        new() { FieldId = "line_15", LineNumber = "15", Section = Form6765Section.SectionB, DataType = FieldDataType.Currency, Description = "Basic research payments" },
        new() { FieldId = "line_16", LineNumber = "16", Section = Form6765Section.SectionB, DataType = FieldDataType.Currency, Description = "Qualified organization base period amount" },
        new() { FieldId = "line_17", LineNumber = "17", Section = Form6765Section.SectionB, DataType = FieldDataType.Currency, Description = "Subtract line 16 from line 15" },
        new() { FieldId = "line_18", LineNumber = "18", Section = Form6765Section.SectionB, DataType = FieldDataType.Currency, Description = "Add lines 14 and 17" },
        new() { FieldId = "line_19", LineNumber = "19", Section = Form6765Section.SectionB, DataType = FieldDataType.Currency, Description = "Multiply line 18 by 20%" },
        new() { FieldId = "line_20", LineNumber = "20", Section = Form6765Section.SectionB, DataType = FieldDataType.Currency, Description = "Wages for qualified services" },
        new() { FieldId = "line_21", LineNumber = "21", Section = Form6765Section.SectionB, DataType = FieldDataType.Currency, Description = "QRE for prior year 1" },
        new() { FieldId = "line_22", LineNumber = "22", Section = Form6765Section.SectionB, DataType = FieldDataType.Currency, Description = "QRE for prior year 2" },
        new() { FieldId = "line_23", LineNumber = "23", Section = Form6765Section.SectionB, DataType = FieldDataType.Currency, Description = "QRE for prior year 3" },
        new() { FieldId = "line_24", LineNumber = "24", Section = Form6765Section.SectionB, DataType = FieldDataType.Currency, Description = "Average of lines 21-23" },
        new() { FieldId = "line_25", LineNumber = "25", Section = Form6765Section.SectionB, DataType = FieldDataType.Currency, Description = "50% of line 24" },
        new() { FieldId = "line_26", LineNumber = "26", Section = Form6765Section.SectionB, DataType = FieldDataType.Currency, Description = "ASC credit" },
        // Section C - Current Year Credit
        new() { FieldId = "line_27", LineNumber = "27", Section = Form6765Section.SectionC, DataType = FieldDataType.Currency, Description = "Enter amount from line 13 or line 26" },
        new() { FieldId = "line_28", LineNumber = "28", Section = Form6765Section.SectionC, DataType = FieldDataType.Currency, Description = "Amounts from Form 8932" },
        new() { FieldId = "line_29", LineNumber = "29", Section = Form6765Section.SectionC, DataType = FieldDataType.Currency, Description = "Add lines 27 and 28" },
        new() { FieldId = "line_30", LineNumber = "30", Section = Form6765Section.SectionC, DataType = FieldDataType.Currency, Description = "Tax liability limitation" },
        new() { FieldId = "line_31", LineNumber = "31", Section = Form6765Section.SectionC, DataType = FieldDataType.Currency, Description = "Current year credit" },
        new() { FieldId = "line_32", LineNumber = "32", Section = Form6765Section.SectionC, DataType = FieldDataType.Currency, Description = "Pass-through credits" },
        // Section D - Payroll Tax
        new() { FieldId = "line_33a", LineNumber = "33a", Section = Form6765Section.SectionD, DataType = FieldDataType.Boolean, Description = "Qualified small business election" },
        new() { FieldId = "line_33b", LineNumber = "33b", Section = Form6765Section.SectionD, DataType = FieldDataType.Boolean, Description = "First election year" },
        new() { FieldId = "line_34", LineNumber = "34", Section = Form6765Section.SectionD, DataType = FieldDataType.Currency, Description = "Payroll tax credit amount" },
        new() { FieldId = "line_35", LineNumber = "35", Section = Form6765Section.SectionD, DataType = FieldDataType.Currency, Description = "Credit from partnerships" },
        new() { FieldId = "line_36", LineNumber = "36", Section = Form6765Section.SectionD, DataType = FieldDataType.Currency, Description = "Total payroll tax credit" },
        // Section E - Other Information
        new() { FieldId = "line_37", LineNumber = "37", Section = Form6765Section.SectionE, DataType = FieldDataType.Integer, Description = "Number of business components" },
        new() { FieldId = "line_38", LineNumber = "38", Section = Form6765Section.SectionE, DataType = FieldDataType.Currency, Description = "Officers wages for qualified services" },
        new() { FieldId = "line_39", LineNumber = "39", Section = Form6765Section.SectionE, DataType = FieldDataType.Boolean, Description = "Acquisition, disposition, or short year" },
        new() { FieldId = "line_40", LineNumber = "40", Section = Form6765Section.SectionE, DataType = FieldDataType.Boolean, Description = "ASC 730 applied" },
        new() { FieldId = "line_41", LineNumber = "41", Section = Form6765Section.SectionE, DataType = FieldDataType.String, Description = "Other applicable items" },
        // Section F - QRE Summary
        new() { FieldId = "line_42", LineNumber = "42", Section = Form6765Section.SectionF, DataType = FieldDataType.Currency, Required = true, Description = "Wages for qualified services" },
        new() { FieldId = "line_43", LineNumber = "43", Section = Form6765Section.SectionF, DataType = FieldDataType.Currency, Description = "Cost of supplies" },
        new() { FieldId = "line_44", LineNumber = "44", Section = Form6765Section.SectionF, DataType = FieldDataType.Currency, Description = "Rental or lease costs of computers" },
        new() { FieldId = "line_45", LineNumber = "45", Section = Form6765Section.SectionF, DataType = FieldDataType.Currency, Description = "65% of contract research expenses" },
        new() { FieldId = "line_46", LineNumber = "46", Section = Form6765Section.SectionF, DataType = FieldDataType.Currency, Description = "75% of amounts to qualified consortia" },
        new() { FieldId = "line_47", LineNumber = "47", Section = Form6765Section.SectionF, DataType = FieldDataType.Currency, Description = "Total contract research expenses" },
        new() { FieldId = "line_48", LineNumber = "48", Section = Form6765Section.SectionF, DataType = FieldDataType.Currency, Required = true, Description = "Total qualified research expenses" },
        // Final
        new() { FieldId = "final_credit", LineNumber = "Final", Section = Form6765Section.SectionC, DataType = FieldDataType.Currency, Required = true, Description = "Final credit amount" },
        new() { FieldId = "method_used", LineNumber = "Final", Section = Form6765Section.SectionC, DataType = FieldDataType.String, Description = "Calculation method used" },
    };
}
