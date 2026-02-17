using CalEngine.Api.Endpoints;
using CalEngine.Api.Middleware;
using CalEngine.Api.Swagger;
using CalEngine.Infrastructure;
using Serilog;
using Serilog.Events;
using Serilog.Sinks.ApplicationInsights.TelemetryConverters;
using Syncfusion.Licensing;

var builder = WebApplication.CreateBuilder(args);

// ── Register Syncfusion License ──
var syncfusionLicense = builder.Configuration["Syncfusion:LicenseKey"]
    ?? Environment.GetEnvironmentVariable("SYNCFUSION_LICENSE_KEY");
if (!string.IsNullOrEmpty(syncfusionLicense))
{
    try
    {
        SyncfusionLicenseProvider.RegisterLicense(syncfusionLicense);
    }
    catch (Exception ex)
    {
        // Non-fatal: continue with trial if license registration fails
        System.Console.WriteLine($"Warning: Syncfusion license registration failed: {ex.Message}");
    }
}
else
{
    System.Console.WriteLine("Warning: Syncfusion license key not configured. Using trial version with limitations.");
}

// ── Structured Logging with 3 sinks (Console, JSON File, App Insights) ──
var logConfig = new LoggerConfiguration()
    .ReadFrom.Configuration(builder.Configuration)
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
    .MinimumLevel.Override("Microsoft.Hosting", LogEventLevel.Information)
    .Enrich.FromLogContext()
    .Enrich.WithMachineName()
    .Enrich.WithThreadId()
    .Enrich.WithProperty("Service", "calengine-api")
    .Enrich.WithProperty("Version", "2.0.0")
    // Sink 1: Console with structured template
    .WriteTo.Console(outputTemplate:
        "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} " +
        "{Properties:j}{NewLine}{Exception}")
    // Sink 2: Rolling JSON file for log aggregation
    .WriteTo.File(
        new Serilog.Formatting.Compact.CompactJsonFormatter(),
        "logs/calengine-.json",
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 30,
        fileSizeLimitBytes: 100_000_000);

// Sink 3: Azure Application Insights (if connection string configured)
var appInsightsConnStr = builder.Configuration["ApplicationInsights:ConnectionString"]
    ?? builder.Configuration["CalEngine:AppInsightsConnectionString"];
if (!string.IsNullOrEmpty(appInsightsConnStr))
{
    logConfig.WriteTo.ApplicationInsights(
        appInsightsConnStr,
        new TraceTelemetryConverter(),
        LogEventLevel.Information);
}

Log.Logger = logConfig.CreateLogger();
builder.Host.UseSerilog();

// Services
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v2", new() { Title = "CalEngine Formula Engine", Version = "2.0.0",
        Description = "High-performance formula engine with model-based job processing. Supports Sales Compensation (Model001) and US R&D Tax Credit (Model002) calculations." });
    c.OperationFilter<AllowEmptyValueOperationFilter>();
});

builder.Services.AddCors(options =>
    options.AddDefaultPolicy(p => p.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader()));

builder.Services.AddMediatR(cfg =>
    cfg.RegisterServicesFromAssembly(typeof(CalEngine.Application.Commands.CreateJobCommand).Assembly));

builder.Services.AddCalEngineInfrastructure(builder.Configuration, builder.Environment.ContentRootPath);
builder.Services.AddSingleton<CalEngine.Infrastructure.Storage.Form6765MappingStore>();
builder.Services.AddSingleton<CalEngine.Infrastructure.Storage.PdfTemplateStore>();
builder.Services.AddSingleton<CalEngine.Infrastructure.Pdf.PdfService>();

var app = builder.Build();

// Middleware
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<RequestLoggingMiddleware>();
app.UseCors();
app.UseSerilogRequestLogging(opts =>
{
    opts.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
    {
        diagnosticContext.Set("CorrelationId",
            httpContext.Items["CorrelationId"]?.ToString() ?? "unknown");
        diagnosticContext.Set("ClientIP",
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown");
    };
});

app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v2/swagger.json", "Memcal V2");
    c.RoutePrefix = "swagger";
});

// Endpoints
app.MapHealthEndpoints();
app.MapModelEndpoints();
app.MapJobEndpoints();
app.MapSearchEndpoints();
app.MapRdTaxEndpoints();
app.MapForm6765MappingEndpoints();

// ── Startup: verify PDF template exists for text stamping ────────────────
try
{
    var startupLogger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Startup");

    var templateDirs = new[]
    {
        Path.Combine(app.Environment.ContentRootPath, "data", "templates"),
        Path.Combine(Directory.GetCurrentDirectory(), "src", "CalEngine.Api", "data", "templates"),
        Path.Combine(Directory.GetCurrentDirectory(), "dotnet", "src", "CalEngine.Api", "data", "templates")
    };

    foreach (var dir in templateDirs)
    {
        var pdfPath = Path.Combine(dir, "f6765.pdf");
        if (File.Exists(pdfPath) && new FileInfo(pdfPath).Length > 0)
        {
            startupLogger.LogInformation(
                "Form 6765 PDF template found at {Path} ({Size} bytes). " +
                "Text stamping will be used for PDF generation (no AcroForm fields required).",
                pdfPath, new FileInfo(pdfPath).Length);
            break;
        }
    }
}
catch (Exception ex)
{
    Log.Warning(ex, "Non-fatal: Could not verify PDF template at startup.");
}

// Root
app.MapGet("/", () => Results.Redirect("/swagger/index.html"));

app.MapGet("/health", () => new { Status = "healthy", Version = "2.0.0", ApiVersion = "v2" });

app.Run();
