# Memcal .NET API Documentation

> **Architecture**: ASP.NET Core 8.0 Minimal APIs | CQRS via MediatR | Clean Architecture
>
> **Projects**: `CalEngine.Api` | `CalEngine.Application` | `CalEngine.Domain` | `CalEngine.Infrastructure`

---

## 1. Create Model from Excel Template

**Endpoint:** `POST /api/v2/rd-tax/template-to-model`

Converts an uploaded Excel template into a Memcal model definition by extracting sheet structures, column types, and formula references.

| Functional Description | Technical Implementation |
|---|---|
| Upload an Excel (.xlsx) file to auto-generate a model definition. The system reads sheets, columns, data types, and formulas from the workbook. | Endpoint defined in `RdTaxEndpoints.cs` (lines 143-325). Reads the workbook using **ClosedXML**, iterates worksheets, and builds `SheetDefinition` / `ColumnDefinition` / `FormulaDefinition` objects. |
| Sheets prefixed with **`I_`** are classified as **Input** sheets; sheets prefixed with **`O_`** are classified as **Output** sheets. | Sheet detection: `worksheet.Name.StartsWith("I_")` or `"O_"`. Title is read from cell `(1,1)`, description from cell `(2,1)`, and column headers from **row 4**. |
| Column data types are **auto-inferred** from sample values (rows 5-14): BOOLEAN, INT, FLOAT, DATE, DATETIME, STRING. | Helper method `InferType()` examines sample cell values and returns the matching `ColumnType` enum. Column names are normalized to **snake_case** via `ToSnakeCase()`. |
| Multi-row sheets are detected automatically if more than one data row exists below the header. | `HasMultipleRows` flag is set to `true` when `dataRowCount > 1`. |
| **Formulas** are extracted from a dedicated sheet named **`O_FormulaReference`**. Column 1 = formula name, Column 2 = description, Column 4 = expression. | Each formula row creates a `FormulaDefinition` with `Name`, `Description`, and `Expression`. The `Level` (row/group/table) and `GroupBy` keys are parsed from the expression. |
| The resulting model is passed to `CreateModelCommand` and persisted via `ModelRegistry`. | `CreateModelHandler` validates uniqueness, then `ModelRegistry.Create()` saves to in-memory store and disk at `data/models/{ModelId}.json`. |
| **Form data params:** `file` (Excel), `model_id`, `model_name`, `description`, `processor_type`. | Returns a JSON response with the full model definition and a summary of sheets/columns/formulas extracted. |

**Key Classes:**

| Class | Location | Responsibility |
|---|---|---|
| `RdTaxEndpoints` | `CalEngine.Api/Endpoints/RdTaxEndpoints.cs` | Endpoint handler; parses Excel, builds model definition |
| `CreateModelCommand` | `CalEngine.Application/Commands/CreateModelCommand.cs` | CQRS command to create a model |
| `CreateModelHandler` | `CalEngine.Application/Handlers/CreateModelHandler.cs` | Validates and persists model via registry |
| `ModelRegistry` | `CalEngine.Infrastructure/Storage/ModelRegistry.cs` | In-memory + disk persistence for models |
| `SheetDefinition` | `CalEngine.Domain/Entities/SheetDefinition.cs` | Defines a sheet with columns and metadata |
| `ColumnDefinition` | `CalEngine.Domain/Entities/ColumnDefinition.cs` | Defines a column with name, type, constraints |
| `FormulaDefinition` | `CalEngine.Domain/Entities/FormulaDefinition.cs` | Defines a formula with name, expression, level |

**Future Enhancements:**

- Support additional formula sheet formats (e.g., inline cell formulas instead of a dedicated reference sheet).
- Auto-detect processor type based on sheet naming conventions.
- Validate formula expressions at upload time and report parsing errors.
- Support `.xls` (legacy Excel) and `.csv` template imports.

---

## 2. Update Model - Row, Group, and Sheet Level Calculations

**Endpoint:** `PUT /api/v2/models/{modelId}`

A **Model** (`ReactorModel`) is the central configuration that defines input/output sheet schemas and the formulas applied during job execution. This endpoint updates an existing model definition.

| Functional Description | Technical Implementation |
|---|---|
| A model defines **InputSheets** (data entry), **OutputSheets** (computed results), and **Formulas** (calculation rules). | `ReactorModel` entity holds `List<SheetDefinition>` for inputs/outputs and `List<FormulaDefinition>` for formulas. Stored as JSON in `data/models/{ModelId}.json`. |
| **Row-level formulas** execute per row. Example: `net_sale = total_amount * (1 - discount_pct / 100)`. Each input row produces a corresponding output value. | `FormulaDefinition.Level = "row"`. Executed by `RowExecutor` in the formula engine. The expression references column names directly. |
| **Group-level formulas** aggregate rows by one or more grouping keys. Example: `total_sales_by_rep = SUM(net_sale_amount)` grouped by `rep_id`. | `FormulaDefinition.Level = "group"`, `GroupBy = ["rep_id"]`. Executed by `GroupExecutor`. Supports SUM, COUNT, AVG, MIN, MAX aggregation functions. |
| **Table-level formulas** produce a single aggregate across all rows. Example: `grand_total = SUM(total_compensation)`. | `FormulaDefinition.Level = "table"`. Executed by `TableExecutor`. Produces one output row for the entire dataset. |
| The formula engine resolves **dependencies** between formulas and executes them in correct order, with parallelism for independent formulas. | `DependencyTracker` analyzes formula dependencies. `ParallelFormulaExecutor` runs independent formulas concurrently. |
| `ProcessorType` determines which processor handles the model: `"rd_tax"` or `"sales_compensation"`. | `ProcessorFactory.GetProcessor(model)` returns `RDTaxProcessor` or `SalesCompensationProcessor` based on `model.ProcessorType`. |
| Preset models are built-in: **Model001** (Sales Compensation) and **Model002** (R&D Tax Credit). | `PresetModels.cs` factory class creates these with full sheet/formula definitions. Auto-loaded by `ModelRegistry` on startup. |
| `PUT` request replaces the model definition entirely. Requires full model JSON body. | `UpdateModelCommand` handled by `UpdateModelHandler`. `ModelRegistry.Update()` persists changes to memory and disk. |

**Key Classes:**

| Class | Location | Responsibility |
|---|---|---|
| `ReactorModel` | `CalEngine.Domain/Entities/ReactorModel.cs` | Core model entity with sheets, formulas, metadata |
| `FormulaDefinition` | `CalEngine.Domain/Entities/FormulaDefinition.cs` | Formula name, expression, level (row/group/table), groupBy |
| `FormulaEngineService` | `CalEngine.Infrastructure/FormulaEngine/FormulaEngineService.cs` | Orchestrates formula execution across all levels |
| `RowExecutor` | `CalEngine.Infrastructure/FormulaEngine/RowExecutor.cs` | Evaluates row-level formulas per row |
| `GroupExecutor` | `CalEngine.Infrastructure/FormulaEngine/GroupExecutor.cs` | Evaluates group-level aggregations |
| `TableExecutor` | `CalEngine.Infrastructure/FormulaEngine/TableExecutor.cs` | Evaluates table-level aggregations |
| `FormulaParser` | `CalEngine.Infrastructure/FormulaEngine/FormulaParser.cs` | Parses expressions into `ParsedFormula` objects |
| `DependencyTracker` | `CalEngine.Infrastructure/FormulaEngine/DependencyTracker.cs` | Resolves formula execution order |
| `ProcessorFactory` | `CalEngine.Infrastructure/Processors/ProcessorFactory.cs` | Selects processor by model type |
| `PresetModels` | `CalEngine.Infrastructure/Storage/PresetModels.cs` | Built-in Model001 and Model002 definitions |
| `ModelEndpoints` | `CalEngine.Api/Endpoints/ModelEndpoints.cs` | CRUD endpoints for models |

**Future Enhancements:**

- Support conditional formulas (IF/ELSE logic within expressions).
- Add cross-sheet formula references (e.g., referencing a column from a different sheet).
- Version history for models with rollback capability.
- Model validation endpoint to check formula consistency before saving.
- Support user-defined custom aggregate functions beyond SUM/COUNT/AVG/MIN/MAX.

---

## 3. Create and Execute a Job

**Endpoint:** `POST /api/v2/jobs`

Creates a new calculation job, uploads input data (Excel file), runs the model's processor and formulas, and returns results.

| Functional Description | Technical Implementation |
|---|---|
| Submit an Excel file along with a `model_id` to create and execute a calculation job. Optionally provide a custom `reference_number` and `metadata`. | Endpoint in `JobEndpoints.cs`. Accepts **multipart/form-data** (file + model_id) or **JSON body** with a `job_create` string (Python SDK compatible). |
| The system validates the input file against the model's expected sheet structure and column definitions. | `CreateJobHandler` retrieves the model from `ModelRegistry`, then calls `processor.ValidateInput(bytes)` which checks for required sheets (e.g., `I_Taxpayer`, `I_TaxYear` for R&D Tax). |
| A `ReactorJob` is created with status **Pending**, then transitions to **Processing** during execution. | `JobStore.Create()` generates a `JobId` (GUID) and optional `ReferenceNumber`. Status tracked via `JobStatus` enum: Pending, Processing, Completed, Failed, Cancelled. |
| The appropriate processor (based on `ProcessorType`) reads input sheets, parses rows, executes formulas, and generates output sheets. | `ProcessorFactory.GetProcessor(model)` returns the processor. For R&D Tax: `RDTaxProcessor.Process()` reads all `I_*` sheets, builds `USRDTaxCreditCalculation`, computes Regular/ASC methods, and generates `O_*` output sheets. |
| On success, the job transitions to **Completed** with output data populated. On failure, it transitions to **Failed** with error details. | `JobStore.SetJobCompleted(job)` or `JobStore.SetJobFailed(job, errors)`. `ProcessingTimeMs` and `CompletedAt` are recorded. |
| Response includes the job status, reference number, output summary, and a `Location` header pointing to the job resource. | Returns `JobResultDto` with status, reference_number, total input/output rows, warnings, and output data. |

**Key Classes:**

| Class | Location | Responsibility |
|---|---|---|
| `JobEndpoints` | `CalEngine.Api/Endpoints/JobEndpoints.cs` | Parses request, dispatches `CreateJobCommand` |
| `CreateJobCommand` | `CalEngine.Application/Commands/CreateJobCommand.cs` | CQRS command carrying file bytes, model ID, metadata |
| `CreateJobHandler` | `CalEngine.Application/Handlers/CreateJobHandler.cs` | Orchestrates job lifecycle: validate, process, store |
| `ReactorJob` | `CalEngine.Domain/Entities/ReactorJob.cs` | Job entity with status, input/output data, timestamps |
| `JobStore` | `CalEngine.Infrastructure/Storage/JobStore.cs` | In-memory job storage with TTL cleanup |
| `RDTaxProcessor` | `CalEngine.Infrastructure/Processors/RDTaxProcessor.cs` | R&D Tax Credit calculation processor |
| `SalesCompensationProcessor` | `CalEngine.Infrastructure/Processors/SalesCompensationProcessor.cs` | Sales compensation calculation processor |
| `ExcelService` | `CalEngine.Infrastructure/Excel/ExcelService.cs` | Reads Excel input, writes Excel output |
| `JobResultDto` | `CalEngine.Application/DTOs/JobResultDto.cs` | Serializable job result for API response |

**Future Enhancements:**

- Async/background job execution for large datasets with webhook callbacks.
- Job queueing with priority levels and concurrency limits.
- Partial result streaming for long-running calculations.
- Input data validation with detailed per-cell error reporting.
- Job retry mechanism with configurable retry policies.

---

## 4. Retrieve Job Output and Download Results

**Endpoints:**
- `GET /api/v2/jobs/{referenceNumber}/output` - Get computed output data as JSON
- `GET /api/v2/jobs/{referenceNumber}/download` - Download output as Excel file

| Functional Description | Technical Implementation |
|---|---|
| Retrieve the computed output data for a completed job by its `referenceNumber`. Optionally filter by a specific `sheet` name. | `GetJobOutputQuery` dispatched by `JobEndpoints.cs`. `GetJobOutputHandler` retrieves the job from `JobStore.GetByReference()` and returns `job.OutputData`. Query param `sheet` filters to a specific output sheet. |
| Output data is organized by sheet name, with each sheet containing rows of key-value pairs (column name to computed value). | `JobOutputData` contains `SheetName`, `Rows` (List of Dictionary), `RowCount`, and `CalculatedAt` timestamp. |
| Download the complete output as an Excel (.xlsx) file, formatted with one worksheet per output sheet. | `DownloadJobOutputQuery` handled by `DownloadJobOutputHandler`. Calls `ExcelService.WriteOutputExcel(job)` which creates a workbook using ClosedXML with headers and data rows. |
| The download response returns a binary stream with content type `application/vnd.openxmlformats-officedocument.spreadsheetml.sheet`. | Returns `Results.File(bytes, contentType, fileName)` where filename is `{ModelId}_{ReferenceNumber}_output.xlsx`. |
| Job must be in **Completed** status; returns an error if Pending, Processing, or Failed. | Handler checks `job.Status == JobStatus.Completed`. Returns 404 if job not found, 400 if not completed. |

**Key Classes:**

| Class | Location | Responsibility |
|---|---|---|
| `JobEndpoints` | `CalEngine.Api/Endpoints/JobEndpoints.cs` | Routes GET output and download requests |
| `GetJobOutputQuery` | `CalEngine.Application/Queries/GetJobOutputQuery.cs` | Query for job output by reference number |
| `GetJobOutputHandler` | `CalEngine.Application/Handlers/GetJobOutputHandler.cs` | Retrieves and filters output data |
| `DownloadJobOutputQuery` | `CalEngine.Application/Queries/DownloadJobOutputQuery.cs` | Query for Excel download |
| `DownloadJobOutputHandler` | `CalEngine.Application/Handlers/DownloadJobOutputHandler.cs` | Generates Excel file from output |
| `JobOutputData` | `CalEngine.Domain/Entities/JobOutputData.cs` | Output sheet data container |
| `ExcelService` | `CalEngine.Infrastructure/Excel/ExcelService.cs` | `WriteOutputExcel()` creates the .xlsx file |

**Future Enhancements:**

- Support CSV and JSON download formats in addition to Excel.
- Paginated output retrieval for large datasets.
- Output data caching to avoid recomputation on repeated requests.
- Streaming download for very large output files.
- Output diff endpoint to compare results between two job runs.

---

## 5. Upload a PDF Template

**Endpoint:** `POST /api/v2/form6765/templates`

Uploads a PDF file (Form 6765 or similar) and extracts its fillable fields. If the PDF is flat (non-fillable), a fillable version is auto-generated.

| Functional Description | Technical Implementation |
|---|---|
| Upload a PDF file along with a `model_id`. The system extracts all fillable AcroForm fields from the PDF (field name, type, value). | Endpoint in `Form6765MappingEndpoints.cs` (lines 23-204). Uses `PdfService.ExtractFormFields(bytes)` with Syncfusion PDF library to enumerate `PdfLoadedForm.Fields`. |
| If the uploaded PDF is **flat** (no AcroForm fields), the system automatically creates a **fillable version** by overlaying form fields at standard Form 6765 positions. | `PdfService.CreateFillablePdf(bytes, positions)` adds `PdfTextBoxField` elements at coordinates defined by `GetForm6765FieldPositions()`. Returns the new fillable PDF bytes. |
| After extraction, the system **auto-generates a mapping** between PDF field names and the model's output columns. | `PdfService.AutoGenerateMapping(fields, modelId)` matches PDF field names to `Form6765Field` definitions by normalizing names and matching line numbers. |
| A `PdfFormTemplate` is stored with the PDF content and extracted fields. A `Form6765MappingConfig` is created with the auto-generated mappings. | `PdfTemplateStore.Store(template)` saves in memory. `Form6765MappingStore.Create(config)` persists to `data/mappings/{ConfigId}.json`. |
| Response includes `template_id`, `config_id`, list of fields with mapping status, and a summary of mapped vs. unmapped fields. | Returns JSON with template metadata, field list (each with `pdfFieldName`, `mappedTo`, `status`), and counts. |

**Key Classes:**

| Class | Location | Responsibility |
|---|---|---|
| `Form6765MappingEndpoints` | `CalEngine.Api/Endpoints/Form6765MappingEndpoints.cs` | Template upload and config endpoints |
| `PdfService` | `CalEngine.Infrastructure/Pdf/PdfService.cs` | Extract fields, create fillable PDFs, auto-map |
| `PdfFormTemplate` | `CalEngine.Domain/Entities/Form6765/PdfFormTemplate.cs` | Template entity with PDF bytes and field list |
| `PdfFormField` | `CalEngine.Domain/Entities/Form6765/PdfFormTemplate.cs` | Individual PDF field (name, type, value, flags) |
| `PdfTemplateStore` | `CalEngine.Infrastructure/Storage/PdfTemplateStore.cs` | In-memory storage for PDF templates |
| `Form6765MappingStore` | `CalEngine.Infrastructure/Storage/Form6765MappingStore.cs` | Mapping config persistence (memory + disk) |

**Future Enhancements:**

- Support additional PDF form types beyond Form 6765.
- OCR-based field detection for scanned/image PDFs.
- Template versioning with diff comparison.
- Bulk template upload for multi-form packages.
- Preview endpoint to render a template with sample data.

---

## 6. Create Mapping Between PDF and Job Output

**Endpoint:** `POST /api/v2/form6765/configs`

Defines or uploads a mapping configuration that links PDF form fields to specific job output columns, input columns, or metadata keys.

| Functional Description | Technical Implementation |
|---|---|
| Upload a JSON mapping configuration that defines how each PDF field maps to job data. Supports multipart file upload or direct JSON body. | Endpoint in `Form6765MappingEndpoints.cs` (lines 209-297). Accepts `multipart/form-data` with a JSON file or `application/json` body. Deserializes to `Form6765MappingConfig`. |
| Each `FieldMapping` specifies: the PDF `FieldId`, the `SourceType` (Output, Input, or Metadata), `SheetName`, `ColumnName`, `RowIndex`, and optional transformation/formatting. | `FieldMapping` entity: `SourceType` is a `JobDataSource` enum. For **Output**: maps to `job.OutputData[SheetName].Rows[RowIndex][ColumnName]`. For **Input**: maps to `job.InputData`. For **Metadata**: uses `MetadataKeyPath`. |
| Transformations can be applied during PDF generation (e.g., number formatting, conditional display, default values). | `FieldMapping.Transformation` (string), `FormatString` (e.g., `"C2"` for currency), `DefaultValue`, and `Condition` (conditional inclusion). |
| A config can be marked as `IsDefault` so it is automatically used when no config ID is specified during PDF generation. | `Form6765MappingConfig.IsDefault` flag. `Form6765MappingStore.GetDefault(modelId)` returns the default config for a model. |
| Configs are persisted to disk and loaded on application startup. | Stored at `data/mappings/{ConfigId}.json`. `Form6765MappingStore` loads all JSON files from this directory on initialization. |

**Key Classes:**

| Class | Location | Responsibility |
|---|---|---|
| `Form6765MappingEndpoints` | `CalEngine.Api/Endpoints/Form6765MappingEndpoints.cs` | Config upload and CRUD endpoints |
| `Form6765MappingConfig` | `CalEngine.Domain/Entities/Form6765/Form6765MappingConfig.cs` | Config entity with name, model ID, mappings list, flags |
| `FieldMapping` | `CalEngine.Domain/Entities/Form6765/FieldMapping.cs` | Individual field mapping (source, target, transform) |
| `Form6765MappingStore` | `CalEngine.Infrastructure/Storage/Form6765MappingStore.cs` | CRUD + disk persistence for mapping configs |
| `PdfService` | `CalEngine.Infrastructure/Pdf/PdfService.cs` | Uses mappings during PDF generation |

**Future Enhancements:**

- Visual mapping editor (UI) that shows PDF preview alongside output columns.
- Mapping validation endpoint to verify all required fields are mapped before PDF generation.
- Mapping templates/presets for common form configurations.
- Support expression-based transformations (e.g., `SUM(line_1, line_2)`).
- Import/export mapping configs across environments.

---

## 7. Generate and Download PDF

**Endpoint:** `GET /api/v2/form6765/{referenceNumber}/pdf`

Generates a filled Form 6765 PDF from a completed job's output data, using either a config-based mapping or legacy text-stamping approach.

| Functional Description | Technical Implementation |
|---|---|
| Provide a `referenceNumber` for a completed job. Optionally specify `templateId` and `configId` query parameters. | Endpoint in `RdTaxEndpoints.cs` (lines 328-438). Looks up job via `JobStore.GetByReference()`. Validates `Status == Completed` and `ModelId == "Model002"`. |
| **Config-based generation** (preferred): Uses a `Form6765MappingConfig` to map job output columns to PDF fields. Each field is filled according to its mapping. | `PdfService.GeneratePdfFromConfig(templateBytes, config, jobOutputData)`. Iterates `config.Mappings`, resolves source values from job data, applies transformations/formatting, and fills PDF AcroForm fields. |
| **Legacy generation** (fallback): Extracts Form 6765 data from job output into a `Form6765Data` object and text-stamps values onto the PDF at fixed coordinates. | `Form6765Data.FromJobOutput(job)` populates all form lines. `PdfService.GenerateForm6765PdfFromTemplate(templateBytes, formData)` stamps text at predefined positions. |
| The PDF template is resolved automatically: checks for `fillable_f6765.pdf` first, falls back to `f6765.pdf` from `data/templates/`. | Template resolution scans `data/templates/` directory. `PdfTemplateStore.Get(templateId)` for explicit template ID. |
| Response is a binary PDF file with filename `Form6765_{ReferenceNumber}.pdf`. | Returns `Results.File(pdfBytes, "application/pdf", filename)`. |

**Key Classes:**

| Class | Location | Responsibility |
|---|---|---|
| `RdTaxEndpoints` | `CalEngine.Api/Endpoints/RdTaxEndpoints.cs` | PDF generation endpoint, template/config resolution |
| `PdfService` | `CalEngine.Infrastructure/Pdf/PdfService.cs` | `GeneratePdfFromConfig()` and `GenerateForm6765PdfFromTemplate()` |
| `Form6765Data` | `CalEngine.Domain/Entities/RdTax/Form6765Data.cs` | IRS Form 6765 field mapping (Lines 1-48, all sections) |
| `Form6765MappingConfig` | `CalEngine.Domain/Entities/Form6765/Form6765MappingConfig.cs` | Mapping config used for config-based generation |
| `LegacyPdfService` | `CalEngine.Infrastructure/Pdf/LegacyPdfService.cs` | Deprecated text-stamping approach |
| `PdfTemplateStore` | `CalEngine.Infrastructure/Storage/PdfTemplateStore.cs` | Resolves PDF template by ID |
| `Form6765MappingStore` | `CalEngine.Infrastructure/Storage/Form6765MappingStore.cs` | Resolves mapping config (by ID or default) |

**Future Enhancements:**

- Batch PDF generation for multiple jobs in a single request.
- PDF preview endpoint returning rendered images instead of PDF binary.
- Digital signature support for generated PDFs.
- Watermark/draft mode for preview copies.
- Audit trail recording who generated each PDF and when.

---

## 8. Configuration, Model, and Template File Storage

All persistent files are stored under the `data/` directory within the API project root (`CalEngine.Api/data/`).

| Functional Description | Technical Implementation |
|---|---|
| **Model definitions** are stored as JSON files, one per model. They contain the full `ReactorModel` including sheets, columns, and formulas. | Path: `data/models/{ModelId}.json`. Managed by `ModelRegistry`. Loaded into `ConcurrentDictionary` on startup. Thread-safe via `ReaderWriterLockSlim`. |
| **PDF templates** (Form 6765) are stored as static files. Includes both flat and fillable versions plus a data definition file. | Path: `data/templates/`. Files: `f6765.pdf` (flat), `fillable_f6765.pdf` (fillable AcroForm), `f6765datadefinition.json` (field definitions). |
| **Mapping configurations** link PDF fields to model output columns. Stored as individual JSON files per config. | Path: `data/mappings/{ConfigId}.json`. Managed by `Form6765MappingStore`. Auto-loaded from disk on startup. |
| **Job data** is stored in-memory only (not persisted to disk). Jobs have a configurable TTL (default 24 hours) after which they are cleaned up. | `JobStore` uses `ConcurrentDictionary` with `MaxJobs` limit (default 10,000). Background cleanup removes expired jobs. |
| **Application configuration** is in standard ASP.NET Core config files. Controls storage paths, caching, logging, and service settings. | `appsettings.json` and `appsettings.Development.json` in `CalEngine.Api/`. Serilog configured for console + JSON file + Application Insights. |
| **Log files** are written as structured JSON using Serilog with daily rolling. | Path: `logs/memcal-{date}.json`. Configured in `Program.cs` via Serilog. |
| **Preset models** (Model001, Model002) are auto-created on startup if they do not exist on disk. | `ModelRegistry` constructor checks for preset models and creates them via `PresetModels.CreateModel001()` and `CreateModel002()`. |

**Storage Directory Structure:**

```
CalEngine.Api/
  data/
    models/
      Model001.json          # Sales Compensation Calculator
      Model002.json          # R&D Tax Credit Calculator
      {CustomModelId}.json   # User-created models
    templates/
      f6765.pdf              # Original flat Form 6765
      fillable_f6765.pdf     # Fillable version with AcroForm fields
      f6765datadefinition.json  # Field position definitions
    mappings/
      {ConfigId}.json        # PDF-to-output mapping configurations
  logs/
    memcal-{date}.json       # Daily rolling structured logs
  appsettings.json           # Application configuration
  appsettings.Development.json  # Development overrides
```

**Key Classes:**

| Class | Location | Responsibility |
|---|---|---|
| `ModelRegistry` | `CalEngine.Infrastructure/Storage/ModelRegistry.cs` | Model CRUD with in-memory + disk persistence |
| `JobStore` | `CalEngine.Infrastructure/Storage/JobStore.cs` | In-memory job storage with TTL cleanup |
| `Form6765MappingStore` | `CalEngine.Infrastructure/Storage/Form6765MappingStore.cs` | Mapping config CRUD with disk persistence |
| `PdfTemplateStore` | `CalEngine.Infrastructure/Storage/PdfTemplateStore.cs` | In-memory PDF template storage |
| `PresetModels` | `CalEngine.Infrastructure/Storage/PresetModels.cs` | Built-in Model001 and Model002 factory |
| `DependencyInjection` | `CalEngine.Infrastructure/DependencyInjection.cs` | Registers all services and configures paths |

**Future Enhancements:**

- Database-backed storage (e.g., PostgreSQL/CosmosDB) for models and mappings instead of file-based JSON.
- Job persistence to disk or database for survival across restarts.
- Blob storage integration (Azure Blob/S3) for PDF templates and large files.
- Configuration hot-reload without application restart.
- Encrypted storage for sensitive model data and credentials.
