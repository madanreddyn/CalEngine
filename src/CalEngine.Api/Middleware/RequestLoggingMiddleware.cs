using System.Diagnostics;

namespace CalEngine.Api.Middleware;

public class RequestLoggingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<RequestLoggingMiddleware> _logger;
    private static readonly HashSet<string> ExcludedPaths = new()
    {
        "/health", "/api/v2/health", "/api/v2/health/ready",
        "/api/v2/health/live", "/metrics", "/favicon.ico"
    };

    public RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (ExcludedPaths.Contains(context.Request.Path.Value ?? ""))
        {
            await _next(context);
            return;
        }

        var correlationId = context.Items["CorrelationId"]?.ToString() ?? "unknown";
        var sw = Stopwatch.StartNew();

        _logger.LogInformation("Request started {Method} {Path} CorrelationId={CorrelationId}",
            context.Request.Method, context.Request.Path, correlationId);

        try
        {
            await _next(context);
        }
        finally
        {
            sw.Stop();
            var level = context.Response.StatusCode >= 500 ? LogLevel.Error
                : context.Response.StatusCode >= 400 ? LogLevel.Warning
                : LogLevel.Information;

            _logger.Log(level, "Request completed {Method} {Path} StatusCode={StatusCode} Duration={Duration}ms CorrelationId={CorrelationId}",
                context.Request.Method, context.Request.Path, context.Response.StatusCode, sw.Elapsed.TotalMilliseconds, correlationId);
        }
    }
}
