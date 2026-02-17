using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace CalEngine.Api.Swagger;

public class AllowEmptyValueOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        if (operation?.Parameters is null || operation.Parameters.Count == 0) return;

        foreach (var parameter in operation.Parameters)
        {
            if (parameter.Required) continue;

            parameter.AllowEmptyValue = true;
            if (parameter.Schema is not null && parameter.Schema.Nullable != true)
            {
                parameter.Schema.Nullable = true;
            }
        }
    }
}
