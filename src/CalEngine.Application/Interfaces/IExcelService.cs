using CalEngine.Domain.Entities;

namespace CalEngine.Application.Interfaces;

public interface IExcelService
{
    Dictionary<string, List<Dictionary<string, object?>>> ReadExcelFile(byte[] fileContent);
    byte[] WriteExcelFile(Dictionary<string, List<Dictionary<string, object?>>> sheets);
    byte[] GenerateTemplate(ReactorModel model);
}
