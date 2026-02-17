namespace CalEngine.Api.Endpoints;

public static class HealthEndpoints
{
    public static void MapHealthEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/v2/health").WithTags("Health");
        group.MapGet("", () => new { Status = "healthy", Version = "2.0.0", ApiVersion = "v2" });
        group.MapGet("/ready", () => new { Status = "ready", Version = "2.0.0" });
        group.MapGet("/live", () => new { Status = "alive" });
    }
}
