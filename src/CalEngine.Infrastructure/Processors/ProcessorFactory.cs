using CalEngine.Application.Interfaces;
using CalEngine.Domain.Entities;
using CalEngine.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace CalEngine.Infrastructure.Processors;

public class ProcessorFactory : IProcessorFactory
{
    private readonly IExcelService _excelService;
    private readonly ILoggerFactory _loggerFactory;

    public ProcessorFactory(IExcelService excelService, ILoggerFactory loggerFactory)
    {
        _excelService = excelService;
        _loggerFactory = loggerFactory;
    }

    public IProcessor GetProcessor(ReactorModel model)
    {
        return model.ProcessorType switch
        {
            "sales_compensation" => new SalesCompensationProcessor(model, _excelService),
            "rd_tax" => new RDTaxProcessor(model, _excelService, _loggerFactory.CreateLogger<RDTaxProcessor>()),
            _ => throw new InvalidOperationException(
                $"Unknown processor type '{model.ProcessorType}' for model '{model.ModelId}'. " +
                $"Valid types: sales_compensation, rd_tax")
        };
    }
}
