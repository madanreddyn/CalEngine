using CalEngine.Domain.Entities;
using CalEngine.Domain.ValueObjects;

namespace CalEngine.Domain.Interfaces;

public interface IProcessor
{
    byte[] GenerateTemplate();
    List<string> ValidateInput(byte[] fileContent);
    ProcessorResult Process(byte[] fileContent, ReactorJob job);
    byte[] GenerateOutputExcel(ReactorJob job);
}
