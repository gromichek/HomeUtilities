using HomeUtilities.Core.Charges;
using HomeUtilities.Core.Common;
using HomeUtilities.Core.Consumption;
using HomeUtilities.Core.Domain;
using HomeUtilities.Core.Tariffs;
using static HomeUtilities.Core.Tests.Fakes.MeterBuilder;

namespace HomeUtilities.Core.Tests.Charges;

/// <summary>Months calculated with one shared <see cref="ConsumptionCache"/> must give what each gives on its own.</summary>
public class ConsumptionCacheTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Shared_chains_and_readings_change_no_charge(bool window)
    {
        var b = new ChargeBuilder();
        if (window)
        {
            b.Window(20, 26);
        }

        // Replaced in May 2026 with a rollover on the old meter; readings stored out of order; one month without a reading.
        var old = b.AddMeter(Meter(D(2025, 1, 1), 3));
        old.Add(D(2025, 12, 24), 990m);
        old.Add(D(2026, 2, 23), 25m);
        old.Add(D(2026, 1, 25), 998m);
        old.Add(D(2026, 3, 24), 40m);
        old.Add(D(2026, 5, 10), 52m, ReadingKind.Final);
        old.RemovedOn = D(2026, 5, 10);
        var next = b.AddMeter(Meter(D(2026, 5, 10), 6, old.Id), link: false);
        next.Add(D(2026, 5, 10), 0m, ReadingKind.Initial);
        next.Add(D(2026, 5, 25), 7m);
        next.Add(D(2026, 7, 28), 31m);
        next.Add(D(2026, 8, 24), 44m, ReadingKind.Estimated);

        var tiered = b.Add("Tiered", ChargeBasis.PerUnit, 1m);
        tiered.Rates[0].TierPeriod = TierPeriod.Year;
        tiered.Rates[0].Tiers = [new(30m, 1m), new(null, 2m)];
        b.Add("Flat", ChargeBasis.PerUnit, 0.5m, sortOrder: 1);

        var inputs = Enumerable.Range(1, 10)
            .Select(m => new ChargeInput(b.Contract, b.Property, b.Components, b.Links, b.Meters, b.Vat, new YearMonth(2026, m)))
            .ToList();
        var cache = new ConsumptionCache();

        foreach (var input in inputs)
        {
            var expected = ChargeCalculator.Calculate(input);
            var shared = ChargeCalculator.Calculate(input, cache);

            Assert.Equal(Text(expected), Text(shared));
        }

        Assert.Contains(inputs, i => ChargeCalculator.Calculate(i).TotalGross > 0);
    }

    private static string Text(CalculatedCharge charge) => System.Text.Json.JsonSerializer.Serialize(charge);
}
