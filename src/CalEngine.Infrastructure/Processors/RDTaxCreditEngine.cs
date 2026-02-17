using CalEngine.Domain.Entities.RdTax;
using CalEngine.Domain.Enums;
using CalEngine.Domain.ValueObjects;

namespace CalEngine.Infrastructure.Processors;

public class RDTaxCreditEngine
{
    private readonly USRDTaxCreditCalculation _calc;
    private readonly List<CalculationResultItem> _results = new();
    private readonly List<string> _warnings = new();

    public IReadOnlyList<CalculationResultItem> Results => _results;
    public IReadOnlyList<string> Warnings => _warnings;

    public RDTaxCreditEngine(USRDTaxCreditCalculation calculation) => _calc = calculation;

    public Dictionary<string, decimal> CalculateTotalQres()
    {
        var wageQre = _calc.WageQres.Sum(w => w.QualifiedWageAmount);
        var supplyQre = _calc.SupplyQres.Sum(s => s.QualifiedAmount);
        var contractQre = _calc.ContractQres
            .Where(c => !c.ForeignResearchFlag && c.SubstantialRightsRetained)
            .Sum(c => c.QualifiedAmount * c.QrcPercentage / 100m);
        var computerQre = _calc.ComputerQres.Sum(c => c.QualifiedAmount);
        var total = wageQre + supplyQre + contractQre + computerQre;

        _results.Add(new CalculationResultItem
        {
            Name = "Total QREs", Value = total,
            Formula = "Wage QRE + Supply QRE + Contract QRE + Computer QRE",
            Inputs = new() { ["wage_qre"] = wageQre, ["supply_qre"] = supplyQre, ["contract_qre"] = contractQre, ["computer_qre"] = computerQre },
            Notes = new() { "Contract research includes 65%/75% reduction" }
        });

        return new() { ["wage_qre"] = wageQre, ["supply_qre"] = supplyQre, ["contract_qre"] = contractQre, ["computer_qre"] = computerQre, ["total_qre"] = total };
    }

    public FixedBasePercentage CalculateFixedBasePercentage(List<BasePeriodData> basePeriodQres, bool isStartup = false)
    {
        var baseYears = basePeriodQres.Where(bp => bp.BaseYear is >= 1984 and <= 1988).ToList();
        var totalQres = baseYears.Sum(bp => bp.QualifiedResearchExpenses);
        var totalGrs = baseYears.Sum(bp => bp.GrossReceipts);

        if (isStartup)
        {
            return new FixedBasePercentage { TaxpayerId = _calc.Taxpayer.TaxpayerId, TaxYearId = _calc.TaxYear.TaxYearId, TotalBasePeriodQres = totalQres, TotalBasePeriodGr = totalGrs, ComputedFbp = 3m, FinalFbp = 3m, StartupFirmFlag = true, StartupFirmPercentage = 3m };
        }

        var computed = totalGrs > 0 ? totalQres / totalGrs * 100m : 0m;
        var final_fbp = Math.Min(computed, 16m);

        _results.Add(new CalculationResultItem { Name = "Fixed-Base Percentage", Value = final_fbp, Formula = "MIN(Base QREs / Base GRs, 16%)", Inputs = new() { ["total_base_qres"] = totalQres, ["total_base_grs"] = totalGrs }, Notes = new() { $"Base period years: {baseYears.Count}" } });

        return new FixedBasePercentage { TaxpayerId = _calc.Taxpayer.TaxpayerId, TaxYearId = _calc.TaxYear.TaxYearId, TotalBasePeriodQres = totalQres, TotalBasePeriodGr = totalGrs, ComputedFbp = computed, FinalFbp = final_fbp };
    }

    public RegularMethodCalculation CalculateRegularMethod(decimal currentQres, decimal fbp, List<decimal> grossReceipts4yr, bool reducedCredit = false)
    {
        while (grossReceipts4yr.Count < 4) grossReceipts4yr.Add(0m);
        var avgGr = grossReceipts4yr.Sum() / 4m;
        var baseAmount = fbp / 100m * avgGr;
        var excessQre = Math.Max(currentQres - baseAmount, 0m);
        var creditRate = reducedCredit ? 13m : 20m;
        var credit = creditRate / 100m * excessQre;

        _results.Add(new CalculationResultItem { Name = "Regular Method Credit", Value = credit, Formula = $"{creditRate}% * MAX(Current QRE - (FBP * Avg GR), 0)", Inputs = new() { ["current_qres"] = currentQres, ["fbp"] = fbp, ["avg_gr_4yr"] = avgGr, ["base_amount"] = baseAmount, ["excess_qre"] = excessQre }, Notes = new() { $"Base amount: {baseAmount:C2}", $"Excess QRE: {excessQre:C2}" } });

        return new RegularMethodCalculation { TaxYearId = _calc.TaxYear.TaxYearId, CurrentYearQres = currentQres, FixedBasePercentage = fbp, AverageAnnualGr4yr = avgGr, BaseAmount = baseAmount, ExcessQre = excessQre, CreditRate = creditRate, CalculatedCreditRegular = credit, ReducedCreditFlag = reducedCredit, FinalRegularCredit = credit };
    }

    public ASCMethodCalculation CalculateAscMethod(decimal currentQres, List<decimal> priorYearQres, bool reducedCredit = false)
    {
        while (priorYearQres.Count < 3) priorYearQres.Add(0m);
        var y1 = priorYearQres[0]; var y2 = priorYearQres[1]; var y3 = priorYearQres[2];
        var avg = (y1 + y2 + y3) / 3m;
        var fiftyPct = avg * 0.5m;
        var excess = Math.Max(currentQres - fiftyPct, 0m);
        var rate = reducedCredit ? 6m : 14m;
        var credit = rate / 100m * excess;

        _results.Add(new CalculationResultItem { Name = "ASC Method Credit", Value = credit, Formula = $"{rate}% * MAX(Current QRE - 50% * Avg QRE, 0)", Inputs = new() { ["current_qres"] = currentQres, ["avg_qre_3yr"] = avg, ["fifty_pct"] = fiftyPct, ["excess"] = excess }, Notes = new() { $"3-year average QRE: {avg:C2}" } });

        return new ASCMethodCalculation { TaxYearId = _calc.TaxYear.TaxYearId, CurrentYearQres = currentQres, QreYear1 = y1, QreYear2 = y2, QreYear3 = y3, AverageQre3yr = avg, FiftyPercentAvg = fiftyPct, ExcessOverFiftyPct = excess, AscCreditRate = rate, CalculatedCreditAsc = credit, ReducedCreditFlag = reducedCredit, FinalAscCredit = credit };
    }

    public MethodComparison CompareMethods(RegularMethodCalculation regular, ASCMethodCalculation asc, CalculationMethod? priorYearMethod = null)
    {
        var recommended = regular.FinalRegularCredit > asc.FinalAscCredit ? CalculationMethod.Regular : CalculationMethod.Asc;
        var finalCredit = recommended == CalculationMethod.Regular ? regular.FinalRegularCredit : asc.FinalAscCredit;
        var binding = priorYearMethod == CalculationMethod.Asc;
        if (binding) { recommended = CalculationMethod.Asc; finalCredit = asc.FinalAscCredit; _warnings.Add("ASC election from prior year is binding"); }

        return new MethodComparison { TaxYearId = _calc.TaxYear.TaxYearId, RegularCreditAmount = regular.FinalRegularCredit, AscCreditAmount = asc.FinalAscCredit, ElectedMethod = recommended, FinalCreditClaimed = finalCredit, ElectionBindingFlag = binding, PriorYearMethod = priorYearMethod };
    }

    public CreditLimitation CalculateCreditLimitation(decimal creditAmount, decimal regularTax, decimal tmt)
    {
        var netIncomeTax = Math.Max(regularTax - tmt, 0m);
        var twentyFivePctExcess = Math.Max(0.25m * (regularTax - 25000m), 0m);
        var seventyFivePctTmt = 0.75m * tmt;
        var availableOffset = Math.Max(seventyFivePctTmt, twentyFivePctExcess);
        var utilized = Math.Min(Math.Min(creditAmount, availableOffset), regularTax);
        var carryforward = Math.Max(creditAmount - utilized, 0m);

        return new CreditLimitation { TaxYearId = _calc.TaxYear.TaxYearId, CurrentYearCredit = creditAmount, RegularTaxLiability = regularTax, TentativeMinimumTax = tmt, NetIncomeTax = netIncomeTax, TwentyFivePctExcess = twentyFivePctExcess, AvailableOffsetLimit = availableOffset, CreditUtilizedCurrent = utilized, CreditCarryforward = carryforward, CarryforwardExpirationYear = _calc.TaxYear.TaxYearValue + 20 };
    }

    public PayrollTaxCredit CalculatePayrollTaxCredit(decimal rdCredit, bool isQsb, decimal aggregateGr5yr, int? firstGrYear, decimal ficaLiability, bool ertcReceived = false)
    {
        var currentYear = _calc.TaxYear.TaxYearValue;
        var eligible = isQsb && aggregateGr5yr < 5_000_000m && !ertcReceived && (firstGrYear == null || currentYear - firstGrYear <= 5);
        if (!eligible) return new PayrollTaxCredit { TaxYearId = _calc.TaxYear.TaxYearId, IsQualifiedSmallBusiness = false, AggregateGr5yr = aggregateGr5yr, PayrollCreditElected = 0 };

        var credit = Math.Min(rdCredit, 250_000m);
        var quarterly = credit / 4m;
        return new PayrollTaxCredit { TaxYearId = _calc.TaxYear.TaxYearId, IsQualifiedSmallBusiness = true, AggregateGr5yr = aggregateGr5yr, FirstGrYear = firstGrYear, CurrentYearRdCredit = rdCredit, PayrollCreditElected = credit, Quarter1Credit = quarterly, Quarter2Credit = quarterly, Quarter3Credit = quarterly, Quarter4Credit = quarterly, FicaLiability = ficaLiability };
    }

    public StateRDCalculation CalculateStateCredit(StateRDConfiguration config, decimal totalQres, decimal apportionmentFactor, decimal? federalBase = null)
    {
        var apportioned = totalQres * apportionmentFactor / 100m;
        decimal baseAmt, excess;

        if (config.CreditType == StateCreditType.Volume) { baseAmt = 0m; excess = apportioned; }
        else if (config.CreditType == StateCreditType.Incremental) { baseAmt = federalBase ?? 0m; excess = Math.Max(apportioned - baseAmt, 0m); }
        else { baseAmt = (federalBase ?? 0m) * 0.5m; excess = Math.Max(apportioned - baseAmt, 0m); }

        var credit = config.CreditRate / 100m * excess;
        if (config.CreditType == StateCreditType.Super) credit = Math.Min(credit, 5_000_000m);

        return new StateRDCalculation { TaxYearId = _calc.TaxYear.TaxYearId, StateCode = config.StateCode, StateTaxYear = _calc.TaxYear.TaxYearValue, TotalQres = totalQres, ApportionedQres = apportioned, ApportionmentFactor = apportionmentFactor, StateBaseAmount = baseAmt, ExcessQre = excess, StateCreditRate = config.CreditRate, CalculatedStateCredit = credit, PiggybackFederalFlag = config.CalculationMethod == StateCalculationMethod.FederalBased };
    }

    public Extrapolation CalculateExtrapolation(
        SamplePopulation population,
        SampleSelection sample,
        List<SampleResult> sampleResults,
        ExtrapolationMethod method = ExtrapolationMethod.Ratio)
    {
        var n = sampleResults.Count;
        var N = population.TotalPopulationCount;

        var sampleQre = sampleResults.Sum(r => r.QualifiedAmount);
        var sampleValue = sampleResults.Sum(r => r.SampleItemValue);
        var sampleMeanRate = sampleValue > 0
            ? sampleQre / sampleValue * 100m
            : 0m;

        decimal extrapolatedQre;

        if (method == ExtrapolationMethod.Ratio)
        {
            extrapolatedQre = sampleValue > 0
                ? sampleQre / sampleValue * population.TotalPopulationValue
                : 0m;
        }
        else if (method == ExtrapolationMethod.MeanPerUnit)
        {
            extrapolatedQre = n > 0
                ? sampleQre / n * N
                : 0m;
        }
        else // Regression: y = a + bx (OLS)
        {
            if (n > 1 && sampleValue > 0)
            {
                var xMean = sampleValue / n;
                var yMean = sampleQre / n;

                var ssXY = sampleResults.Sum(r =>
                    (r.SampleItemValue - xMean) * (r.QualifiedAmount - yMean));
                var ssXX = sampleResults.Sum(r =>
                    (r.SampleItemValue - xMean) * (r.SampleItemValue - xMean));

                if (ssXX > 0)
                {
                    var b = ssXY / ssXX;
                    extrapolatedQre = N * yMean
                        + b * (population.TotalPopulationValue - N * xMean);
                }
                else
                {
                    // No variance in x; fall back to mean-per-unit
                    extrapolatedQre = yMean * N;
                }
            }
            else
            {
                extrapolatedQre = n > 0 ? sampleQre * ((decimal)N / n) : 0m;
            }
        }

        // Calculate standard error
        decimal se;
        if (n > 1)
        {
            if (method == ExtrapolationMethod.Regression && sampleValue > 0)
            {
                var xMean = sampleValue / n;
                var yMean = sampleQre / n;
                var ssXX = sampleResults.Sum(r =>
                    (r.SampleItemValue - xMean) * (r.SampleItemValue - xMean));

                if (ssXX > 0)
                {
                    var b = sampleResults.Sum(r =>
                        (r.SampleItemValue - xMean) * (r.QualifiedAmount - yMean)) / ssXX;
                    var a = yMean - b * xMean;
                    var residualSS = sampleResults.Sum(r =>
                    {
                        var predicted = a + b * r.SampleItemValue;
                        return (r.QualifiedAmount - predicted) * (r.QualifiedAmount - predicted);
                    });
                    var residualVar = residualSS / Math.Max(n - 2, 1);
                    var stdDev = (decimal)Math.Sqrt((double)residualVar);
                    se = stdDev / (decimal)Math.Sqrt(n);
                }
                else
                {
                    var meanAmount = sampleQre / n;
                    var variance = sampleResults.Sum(r =>
                        (r.QualifiedAmount - meanAmount) * (r.QualifiedAmount - meanAmount))
                        / (n - 1);
                    se = (decimal)Math.Sqrt((double)variance) / (decimal)Math.Sqrt(n);
                }
            }
            else
            {
                var meanAmount = sampleQre / n;
                var variance = sampleResults.Sum(r =>
                    (r.QualifiedAmount - meanAmount) * (r.QualifiedAmount - meanAmount))
                    / (n - 1);
                se = (decimal)Math.Sqrt((double)variance) / (decimal)Math.Sqrt(n);
            }

            // Finite population correction
            var fpc = N > n ? (decimal)Math.Sqrt(1.0 - (double)n / N) : 1m;
            se = se * fpc * N;
        }
        else
        {
            se = 0m;
        }

        // 95% confidence interval (z = 1.96)
        const decimal z = 1.96m;
        var ciLower = extrapolatedQre - z * se;
        var ciUpper = extrapolatedQre + z * se;

        _results.Add(new CalculationResultItem
        {
            Name = "Statistical Extrapolation",
            Value = extrapolatedQre,
            Formula = $"{method} extrapolation",
            Inputs = new()
            {
                ["sample_size"] = n,
                ["population_size"] = N,
                ["sample_qre"] = sampleQre,
                ["sample_value"] = sampleValue,
                ["sample_mean_rate"] = sampleMeanRate
            },
            Notes = new()
            {
                $"95% CI: [{ciLower:C2}, {ciUpper:C2}]",
                $"Standard error: {se:C2}",
                $"Sample qualification rate: {sampleMeanRate:F2}%"
            },
            WarningMessages = n < 30
                ? new() { "Small sample size may affect reliability" }
                : new()
        });

        var result = new Extrapolation
        {
            SampleId = sample.SampleId,
            SampleQualifiedAmount = sampleQre,
            SampleMeanQualificationRate = sampleMeanRate,
            PopulationTotalValue = population.TotalPopulationValue,
            ExtrapolatedQre = extrapolatedQre,
            StandardError = se,
            ConfidenceIntervalLower = Math.Max(ciLower, 0m),
            ConfidenceIntervalUpper = ciUpper,
            ExtrapolationMethod = method
        };

        _calc.Extrapolations.Add(result);
        return result;
    }

    public W2Fiscalization CalculateFiscalizedWages(
        string employeeId,
        decimal cy1W2Wages,
        int cy1MonthsInFiscal,
        decimal cy1QualifiedPct,
        decimal cy2W2Wages,
        int cy2MonthsInFiscal,
        decimal cy2QualifiedPct)
    {
        var cy1Portion = cy1W2Wages * cy1MonthsInFiscal / 12m * cy1QualifiedPct / 100m;
        var cy2Portion = cy2W2Wages * cy2MonthsInFiscal / 12m * cy2QualifiedPct / 100m;
        var fiscalizedQre = cy1Portion + cy2Portion;

        _results.Add(new CalculationResultItem
        {
            Name = "Fiscalized Wages",
            Value = fiscalizedQre,
            Formula = "(CY1_W2 * cy1_months/12 * cy1_qualified_pct/100) + (CY2_W2 * cy2_months/12 * cy2_qualified_pct/100)",
            Inputs = new()
            {
                ["employee_id"] = employeeId,
                ["cy1_w2_wages"] = cy1W2Wages,
                ["cy1_months"] = cy1MonthsInFiscal,
                ["cy1_qualified_pct"] = cy1QualifiedPct,
                ["cy2_w2_wages"] = cy2W2Wages,
                ["cy2_months"] = cy2MonthsInFiscal,
                ["cy2_qualified_pct"] = cy2QualifiedPct
            },
            Notes = new()
            {
                $"CY1 portion: {cy1Portion:C2}",
                $"CY2 portion: {cy2Portion:C2}"
            }
        });

        var result = new W2Fiscalization
        {
            TaxYearId = _calc.TaxYear.TaxYearId,
            EmployeeId = employeeId,
            FiscalYearEnd = _calc.TaxYear.PeriodEndDate.ToDateTime(TimeOnly.MinValue),
            Cy1W2Wages = cy1W2Wages,
            Cy2W2Wages = cy2W2Wages,
            Cy1QualifiedPercentage = cy1QualifiedPct,
            Cy2QualifiedPercentage = cy2QualifiedPct,
            Cy1MonthsInFiscal = cy1MonthsInFiscal,
            Cy2MonthsInFiscal = cy2MonthsInFiscal,
            FiscalizedWageQre = fiscalizedQre
        };

        _calc.Fiscalizations.Add(result);
        return result;
    }

    public (decimal factor, decimal annualizedValue) CalculateAnnualization(decimal actualValue, int actualMonths)
    {
        if (actualMonths <= 0 || actualMonths > 12)
        {
            _warnings.Add($"Invalid month count for annualization: {actualMonths}");
            return (1m, actualValue);
        }

        if (actualMonths == 12)
            return (1m, actualValue);

        var factor = 12m / actualMonths;
        var annualizedValue = actualValue * factor;

        _results.Add(new CalculationResultItem
        {
            Name = "Annualization",
            Value = annualizedValue,
            Formula = "Annualized = actual_value * (12 / actual_months)",
            Inputs = new()
            {
                ["actual_value"] = actualValue,
                ["actual_months"] = actualMonths,
                ["factor"] = factor
            },
            Notes = new()
            {
                $"Short tax year of {actualMonths} months",
                $"Annualization factor: {factor:F4}"
            }
        });

        return (factor, annualizedValue);
    }

    public List<ControlledGroupMemberAllocation> CalculateControlledGroupAllocation(
        ControlledGroup group,
        List<(string memberId, decimal memberQres)> members,
        decimal totalGroupCredit,
        AllocationMethod method)
    {
        var totalGroupQres = members.Sum(m => m.memberQres);
        var allocations = new List<ControlledGroupMemberAllocation>();

        foreach (var (memberId, memberQres) in members)
        {
            decimal allocationPct;
            decimal allocatedCredit;

            if (method == AllocationMethod.ProRata)
            {
                allocationPct = totalGroupQres > 0 ? memberQres / totalGroupQres * 100m : 0m;
                allocatedCredit = totalGroupQres > 0
                    ? memberQres / totalGroupQres * totalGroupCredit
                    : 0m;
            }
            else
            {
                // Special and TaxEffected methods default to equal allocation
                allocationPct = members.Count > 0 ? 100m / members.Count : 0m;
                allocatedCredit = members.Count > 0 ? totalGroupCredit / members.Count : 0m;
            }

            var allocation = new ControlledGroupMemberAllocation
            {
                ControlledGroupId = group.ControlledGroupId,
                TaxpayerId = memberId,
                TaxYearId = _calc.TaxYear.TaxYearId,
                MemberQres = memberQres,
                AllocationPercentage = allocationPct,
                AllocatedCreditAmount = allocatedCredit,
                FiscalYearEnd = _calc.TaxYear.PeriodEndDate
            };

            allocations.Add(allocation);

            _results.Add(new CalculationResultItem
            {
                Name = $"Controlled Group Allocation - {memberId}",
                Value = allocatedCredit,
                Formula = method == AllocationMethod.ProRata
                    ? "(Member QREs / Total Group QREs) * Group Credit"
                    : "Equal allocation across members",
                Inputs = new()
                {
                    ["member_id"] = memberId,
                    ["member_qres"] = memberQres,
                    ["total_group_qres"] = totalGroupQres,
                    ["total_group_credit"] = totalGroupCredit,
                    ["allocation_method"] = method.ToString()
                },
                Notes = new() { $"Allocation percentage: {allocationPct:F2}%" }
            });
        }

        if (allocations.Count == 0)
            _warnings.Add("No members provided for controlled group allocation");

        return allocations;
    }

    public TCJATransitionCalculation CalculateTcjaBlendedRate(
        decimal grossCredit,
        DateOnly fiscalYearStart,
        DateOnly fiscalYearEnd)
    {
        var cutoffDate = new DateOnly(2018, 1, 1);

        // If the fiscal year does not straddle 12/31/2017, no blending needed
        if (fiscalYearStart >= cutoffDate || fiscalYearEnd < cutoffDate)
        {
            var rate = fiscalYearStart >= cutoffDate ? 21m : 35m;

            _results.Add(new CalculationResultItem
            {
                Name = "TCJA Blended Rate",
                Value = grossCredit,
                Formula = "No blending required - fiscal year does not straddle 12/31/2017",
                Inputs = new()
                {
                    ["gross_credit"] = grossCredit,
                    ["fiscal_year_start"] = fiscalYearStart.ToString(),
                    ["fiscal_year_end"] = fiscalYearEnd.ToString()
                },
                Notes = new() { $"Applicable rate: {rate}%" }
            });

            return new TCJATransitionCalculation
            {
                TaxYearId = _calc.TaxYear.TaxYearId,
                IsFiscalYearFiler = false,
                Pre2018Days = fiscalYearStart < cutoffDate ? fiscalYearEnd.DayNumber - fiscalYearStart.DayNumber + 1 : 0,
                Post2018Days = fiscalYearStart >= cutoffDate ? fiscalYearEnd.DayNumber - fiscalYearStart.DayNumber + 1 : 0,
                TotalDays = fiscalYearEnd.DayNumber - fiscalYearStart.DayNumber + 1,
                BlendedRate = rate,
                ReductionRatio = 1m,
                GrossResearchCredit = grossCredit,
                TcjaReducedCredit = grossCredit
            };
        }

        var totalDays = fiscalYearEnd.DayNumber - fiscalYearStart.DayNumber + 1;
        var pre2018Days = cutoffDate.DayNumber - fiscalYearStart.DayNumber;
        var post2018Days = fiscalYearEnd.DayNumber - cutoffDate.DayNumber + 1;

        var blendedRate = (pre2018Days * 35m + post2018Days * 21m) / totalDays;
        var reductionRatio = blendedRate / 35m;
        var reducedCredit = grossCredit * reductionRatio;

        _results.Add(new CalculationResultItem
        {
            Name = "TCJA Blended Rate",
            Value = reducedCredit,
            Formula = "Blended Rate = (Pre-2018 days * 35% + Post-2018 days * 21%) / Total days; Reduced = Gross * (Blended / 35%)",
            Inputs = new()
            {
                ["gross_credit"] = grossCredit,
                ["pre_2018_days"] = pre2018Days,
                ["post_2018_days"] = post2018Days,
                ["total_days"] = totalDays,
                ["blended_rate"] = blendedRate,
                ["reduction_ratio"] = reductionRatio
            },
            Notes = new()
            {
                $"Fiscal year straddles TCJA effective date",
                $"Blended corporate rate: {blendedRate:F4}%",
                $"Credit reduction ratio: {reductionRatio:F6}"
            }
        });

        var result = new TCJATransitionCalculation
        {
            TaxYearId = _calc.TaxYear.TaxYearId,
            IsFiscalYearFiler = true,
            Pre2018Days = pre2018Days,
            Post2018Days = post2018Days,
            TotalDays = totalDays,
            Pre2018Rate = 35m,
            Post2018Rate = 21m,
            BlendedRate = blendedRate,
            ReductionRatio = reductionRatio,
            GrossResearchCredit = grossCredit,
            TcjaReducedCredit = reducedCredit
        };

        _calc.TcjaCalculation = result;
        return result;
    }

    public List<HistoricalQREGRAdjustment> CalculateAcquisitionAdjustment(
        BusinessTransaction transaction,
        List<BasePeriodData> originalBaseData,
        List<BasePeriodData> acquiredBaseData)
    {
        var adjustments = new List<HistoricalQREGRAdjustment>();
        var acquiredLookup = acquiredBaseData.ToDictionary(a => a.BaseYear);

        foreach (var original in originalBaseData)
        {
            var acquiredQre = 0m;
            var acquiredGr = 0m;

            if (acquiredLookup.TryGetValue(original.BaseYear, out var acquired))
            {
                acquiredQre = acquired.QualifiedResearchExpenses;
                acquiredGr = acquired.GrossReceipts;
            }

            var adjustedQre = original.QualifiedResearchExpenses + acquiredQre;
            var adjustedGr = original.GrossReceipts + acquiredGr;
            var recalcFbp = adjustedGr > 0 ? Math.Min(adjustedQre / adjustedGr * 100m, 16m) : 0m;

            var adjustment = new HistoricalQREGRAdjustment
            {
                TransactionId = transaction.TransactionId,
                AdjustmentYear = original.BaseYear,
                OriginalQre = original.QualifiedResearchExpenses,
                AcquiredQre = acquiredQre,
                AdjustedQre = adjustedQre,
                OriginalGr = original.GrossReceipts,
                AcquiredGr = acquiredGr,
                AdjustedGr = adjustedGr,
                RecalculatedFbp = recalcFbp
            };

            adjustments.Add(adjustment);

            _results.Add(new CalculationResultItem
            {
                Name = $"Acquisition Adjustment - Year {original.BaseYear}",
                Value = adjustedQre,
                Formula = "Adjusted QRE = Original QRE + Acquired QRE",
                Inputs = new()
                {
                    ["transaction_id"] = transaction.TransactionId,
                    ["year"] = original.BaseYear,
                    ["original_qre"] = original.QualifiedResearchExpenses,
                    ["acquired_qre"] = acquiredQre,
                    ["original_gr"] = original.GrossReceipts,
                    ["acquired_gr"] = acquiredGr
                },
                Notes = new()
                {
                    $"Acquired entity: {transaction.AcquiredEntityName}",
                    $"Recalculated FBP for year: {recalcFbp:F4}%"
                }
            });
        }

        _calc.HistoricalAdjustments.AddRange(adjustments);

        if (adjustments.Count == 0)
            _warnings.Add("No base period data available for acquisition adjustment");

        return adjustments;
    }

    public MultiYearLookbackStudy CalculateLookbackStudy(List<(int year, decimal credit)> yearlyCalculations)
    {
        var totalCredits = yearlyCalculations.Sum(yc => yc.credit);
        var startYear = yearlyCalculations.Count > 0 ? yearlyCalculations.Min(yc => yc.year) : _calc.TaxYear.TaxYearValue;
        var endYear = yearlyCalculations.Count > 0 ? yearlyCalculations.Max(yc => yc.year) : _calc.TaxYear.TaxYearValue;

        var study = new MultiYearLookbackStudy
        {
            TaxpayerId = _calc.Taxpayer.TaxpayerId,
            StudyStartYear = startYear,
            StudyEndYear = endYear,
            TotalYearsAnalyzed = yearlyCalculations.Count,
            TotalCreditsIdentified = totalCredits,
            TotalCreditsClaimed = 0m,
            TotalCreditsCarryforward = totalCredits,
            StudyCompletionDate = DateTime.UtcNow,
            StudyMethodology = "Engine-computed lookback"
        };

        foreach (var (year, credit) in yearlyCalculations)
        {
            _results.Add(new CalculationResultItem
            {
                Name = $"Lookback Credit - {year}",
                Value = credit,
                Formula = "Per-year credit from lookback study",
                Inputs = new() { ["year"] = year, ["credit"] = credit },
                Notes = new() { $"Tax year {year}" }
            });
        }

        _results.Add(new CalculationResultItem
        {
            Name = "Lookback Study Summary",
            Value = totalCredits,
            Formula = "Sum of all yearly credits",
            Inputs = new()
            {
                ["start_year"] = startYear,
                ["end_year"] = endYear,
                ["total_years"] = yearlyCalculations.Count
            },
            Notes = new()
            {
                $"Study period: {startYear}-{endYear}",
                $"Total years analyzed: {yearlyCalculations.Count}",
                $"Total credits identified: {totalCredits:C2}"
            }
        });

        if (yearlyCalculations.Count == 0)
            _warnings.Add("No yearly calculations provided for lookback study");

        return study;
    }

    public Dictionary<string, object> GetResultsSummary()
    {
        var summary = new Dictionary<string, object>();

        // Core QRE totals
        summary["total_wage_qre"] = _calc.TotalWageQre;
        summary["total_supply_qre"] = _calc.TotalSupplyQre;
        summary["total_contract_qre"] = _calc.TotalContractQre;
        summary["total_computer_qre"] = _calc.TotalComputerQre;
        summary["total_qre"] = _calc.TotalQre;

        // Method results
        if (_calc.RegularMethodCalc is { } reg)
            summary["regular_method_credit"] = reg.FinalRegularCredit;

        if (_calc.AscMethodCalc is { } asc)
            summary["asc_method_credit"] = asc.FinalAscCredit;

        if (_calc.MethodComparison is { } comp)
        {
            summary["elected_method"] = comp.ElectedMethod.ToString();
            summary["final_credit"] = comp.FinalCreditClaimed;
        }

        if (_calc.CreditLimitation is { } lim)
        {
            summary["credit_utilized"] = lim.CreditUtilizedCurrent;
            summary["credit_carryforward"] = lim.CreditCarryforward;
        }

        if (_calc.TcjaCalculation is { } tcja)
        {
            summary["tcja_blended_rate"] = tcja.BlendedRate;
            summary["tcja_reduced_credit"] = tcja.TcjaReducedCredit;
        }

        if (_calc.PayrollTaxCredit is { } payroll)
            summary["payroll_tax_credit"] = payroll.PayrollCreditElected;

        // State credits
        if (_calc.StateCalculations.Count > 0)
            summary["state_credits"] = _calc.StateCalculations
                .Select(s => new { s.StateCode, s.CalculatedStateCredit })
                .ToList();

        // Controlled group
        if (_calc.MemberAllocation is { } alloc)
            summary["member_allocation"] = alloc.AllocatedCreditAmount;

        // Calculation detail counts
        summary["calculation_steps"] = _results.Count;
        summary["warnings"] = _warnings.ToList();

        _results.Add(new CalculationResultItem
        {
            Name = "Results Summary",
            Value = _calc.MethodComparison?.FinalCreditClaimed ?? 0m,
            Formula = "Aggregated calculation results",
            Inputs = new() { ["total_steps"] = _results.Count, ["warning_count"] = _warnings.Count },
            Notes = new() { $"Summary generated with {_results.Count} calculation steps and {_warnings.Count} warnings" }
        });

        return summary;
    }

    public Form6765Output GenerateForm6765()
    {
        var qres = CalculateTotalQres();
        var output = new Form6765Output
        {
            Line1Wages = qres["wage_qre"], Line2Supplies = qres["supply_qre"],
            Line3ContractResearch = qres["contract_qre"], Line4ComputerTime = qres["computer_qre"],
            Line5TotalQre = qres["total_qre"]
        };

        if (_calc.RegularMethodCalc is { } reg) { output.Line6BaseAmount = reg.BaseAmount; output.Line7Excess = reg.ExcessQre; output.Line8Credit = reg.FinalRegularCredit; }
        if (_calc.AscMethodCalc is { } asc) { output.Line24CurrentQre = asc.CurrentYearQres; output.Line25PriorYearQre = asc.QreYear1; output.Line26SecondPriorQre = asc.QreYear2; output.Line27ThirdPriorQre = asc.QreYear3; output.Line28AvgQre = asc.AverageQre3yr; output.Line29FiftyPct = asc.FiftyPercentAvg; output.Line30Excess = asc.ExcessOverFiftyPct; output.Line31Credit = asc.FinalAscCredit; }
        if (_calc.MethodComparison is { } comp) { output.FinalCredit = comp.FinalCreditClaimed; output.MethodUsed = comp.ElectedMethod.ToString(); }

        return output;
    }

    public Dictionary<string, object> RunFullCalculation(List<decimal> priorQres, List<decimal> priorGrossReceipts, bool reducedCredit = false, List<StateRDConfiguration>? stateConfigs = null)
    {
        var qres = CalculateTotalQres();
        var currentQres = qres["total_qre"];
        var fbp = CalculateFixedBasePercentage(_calc.BasePeriodData, _calc.Taxpayer.IsStartup);
        var regular = CalculateRegularMethod(currentQres, fbp.FinalFbp, priorGrossReceipts.Take(4).ToList(), reducedCredit);
        _calc.RegularMethodCalc = regular;
        var asc = CalculateAscMethod(currentQres, priorQres.Take(3).ToList(), reducedCredit);
        _calc.AscMethodCalc = asc;
        var comparison = CompareMethods(regular, asc);
        _calc.MethodComparison = comparison;
        var limitation = CalculateCreditLimitation(comparison.FinalCreditClaimed, _calc.TaxYear.FederalTaxLiability, _calc.TaxYear.TentativeMinimumTax);
        _calc.CreditLimitation = limitation;

        if (stateConfigs is not null)
            foreach (var config in stateConfigs)
                _calc.StateCalculations.Add(CalculateStateCredit(config, currentQres, 100m, regular.BaseAmount));

        var form = GenerateForm6765();

        return new Dictionary<string, object>
        {
            ["qres"] = qres, ["fbp"] = fbp, ["regular_method"] = regular, ["asc_method"] = asc,
            ["method_comparison"] = comparison, ["credit_limitation"] = limitation,
            ["state_credits"] = _calc.StateCalculations, ["form_6765"] = form,
            ["results"] = _results.ToList(), ["warnings"] = _warnings.ToList()
        };
    }
}
