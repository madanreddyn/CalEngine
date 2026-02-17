using Microsoft.Extensions.DependencyInjection;
using NoStringEvaluating;
using NoStringEvaluating.Contract;
using NoStringEvaluating.Extensions;
using NoStringEvaluating.Models.Values;

namespace CalEngine.Infrastructure.FormulaEngine;

public class NoStringFormulaEvaluator
{
    private static readonly INoStringEvaluator Evaluator = CreateEvaluator();

    public NoStringFormulaEvaluator()
    {
    }

    private static INoStringEvaluator CreateEvaluator()
    {
        var services = new ServiceCollection();
        services.AddNoStringEvaluator(_ => { });
        var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<INoStringEvaluator>();
    }

    public double Evaluate(string expression, Dictionary<string, double> variables)
    {
        var args = new Dictionary<string, EvaluatorValue>();
        foreach (var (key, value) in variables)
            args[key] = value;

        return Evaluator.CalcNumber(expression, args);
    }

    public double EvaluateWithDefaults(string expression, Dictionary<string, double> variables)
    {
        try
        {
            return Evaluate(expression, variables);
        }
        catch
        {
            return 0.0;
        }
    }
}
