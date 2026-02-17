using CalEngine.Domain.Entities;
using CalEngine.Domain.Interfaces;

namespace CalEngine.Application.Interfaces;

public interface IProcessorFactory
{
    IProcessor GetProcessor(ReactorModel model);
}
