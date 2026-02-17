using CalEngine.Application.Interfaces;
using CalEngine.Domain.Interfaces;
using CalEngine.Infrastructure.Caching;
using CalEngine.Infrastructure.Excel;
using CalEngine.Infrastructure.FormulaEngine;
using CalEngine.Infrastructure.Pdf;
using CalEngine.Infrastructure.Processors;
using CalEngine.Infrastructure.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CalEngine.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddCalEngineInfrastructure(this IServiceCollection services, IConfiguration configuration, string contentRootPath)
    {
        // Resolve base data path (relative paths resolve from content root)
        var dataPath = configuration["CalEngine:DataPath"] ?? "data";
        if (!Path.IsPathRooted(dataPath))
            dataPath = Path.GetFullPath(dataPath, contentRootPath);

        // Formula Engine
        services.AddSingleton<IFormulaParser, FormulaParser>();
        services.AddSingleton<IFormulaEngine, FormulaEngineService>();

        // Storage
        services.AddSingleton<IJobStore>(new JobStore(maxJobs: 10000, jobTtlHours: 24));
        var modelsPath = configuration["CalEngine:ModelsPath"] ?? "models";
        if (!Path.IsPathRooted(modelsPath))
            modelsPath = Path.Combine(dataPath, modelsPath);
        services.AddSingleton<IModelRegistry>(sp => new ModelRegistry(modelsPath));

        // Excel
        services.AddSingleton<IExcelService, ExcelService>();

        // PDF
        services.AddSingleton<PdfService>();

        // Processors
        services.AddSingleton<IProcessorFactory, ProcessorFactory>();

        // DuckDB Data Store
        var dbPath = configuration["CalEngine:DuckDbPath"] ?? ":memory:";
        if (dbPath != ":memory:" && !Path.IsPathRooted(dbPath))
            dbPath = Path.Combine(dataPath, dbPath);
        services.AddSingleton<IDataStore>(sp =>
            new DuckDbDataStore(dbPath, sp.GetRequiredService<ILogger<DuckDbDataStore>>()));

        // Caching
        var cacheEnabled = configuration.GetValue<bool>("CalEngine:CacheEnabled");
        var redisUrl = configuration["CalEngine:RedisUrl"];

        if (cacheEnabled && !string.IsNullOrEmpty(redisUrl))
        {
            services.AddStackExchangeRedisCache(options =>
            {
                options.Configuration = redisUrl.Replace("redis://", "");
            });
            services.AddSingleton<ICacheManager, RedisCacheManager>();
        }
        else
        {
            services.AddSingleton<ICacheManager, InMemoryCacheManager>();
        }

        return services;
    }
}
