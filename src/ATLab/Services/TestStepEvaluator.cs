using System;
using ATLab.Helpers;
using ATLab.Interfaces;
using ATLab.Models;
using ATLab.Records;

namespace ATLab.Services;

/// <summary>
/// Checks a value against the step limits (rounded to significant digits) and calculates the deviation from
/// nominal.
/// </summary>
public class TestStepEvaluator : ITestStepEvaluator
{
    
    private readonly ILoggingService _loggingService;

    public TestStepEvaluator(ILoggingService loggingService)
    {
        _loggingService = loggingService;
    }
    
    public TestEvaluationResult Evaluate(TestStep testStep, double value)
    {
        if (testStep.LowerLimit > testStep.UpperLimit)
        {
            _loggingService.Error($"Step {testStep.Number}: Lower limit is greater than upper limit");
        }
        
        var roundedValue = NumberHelper.RoundToSignificantDigits(value);
        var isValid = roundedValue >= NumberHelper.RoundToSignificantDigits(testStep.LowerLimit)
                      && roundedValue <= NumberHelper.RoundToSignificantDigits(testStep.UpperLimit);

        // There is no percentage of a nominal value of 0
        double? deviation = testStep.NominalValue != 0
            ? Math.Round((value - testStep.NominalValue) / testStep.NominalValue * 100, 6)
            : null;
        
        return new TestEvaluationResult(isValid, deviation);
    }

}