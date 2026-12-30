using HomeUtilities.Core.Common;
using HomeUtilities.Core.Domain;

namespace HomeUtilities.Core.Consumption;

/// <summary>Turns meter readings into consumption, handling rollover, meter replacement and gaps.</summary>
public static class ConsumptionCalculator
{
    /// <summary>
    /// Consumption between the latest reading on or before <paramref name="from"/> and the latest reading
    /// on or before <paramref name="to"/> over the register of the given kind.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="to"/> is before <paramref name="from"/>.</exception>
    public static ConsumptionResult Calculate(MeterChain chain, RegisterKind kind, DateOnly from, DateOnly to) =>
        Calculate(chain, kind, from, to, null);

    /// <summary>Like <see cref="Calculate(MeterChain, RegisterKind, DateOnly, DateOnly)"/>, sharing the sorted readings of a run.</summary>
    public static ConsumptionResult Calculate(MeterChain chain, RegisterKind kind, DateOnly from, DateOnly to, ConsumptionCache? cache)
    {
        ArgumentNullException.ThrowIfNull(chain);
        if (to < from)
        {
            throw new ArgumentException("The end date is before the start date.", nameof(to));
        }

        var readings = ReadingsOf(chain, kind, cache);
        return Compute(chain, kind, LatestOnOrBefore(readings, from), LatestOnOrBefore(readings, to), []);
    }

    /// <summary>
    /// Consumption of a month: between the readings assigned to the previous period and to <paramref name="period"/>.
    /// With a reading window (days of month from/to) the latest reading inside the window of a period is used;
    /// if there is none, the earliest reading between the window end and the next period's window start (a late
    /// reading) or else the latest reading before the window start (an early reading) is used with
    /// <see cref="ConsumptionWarningCodes.ReadingOutsideWindow"/>; an early reading that already serves as the
    /// start reading is not used again. Without a window the latest reading on or before
    /// the last day of the period is used.
    /// </summary>
    public static ConsumptionResult CalculateForPeriod(
        MeterChain chain,
        RegisterKind kind,
        YearMonth period,
        (int From, int To)? readingWindowDays,
        ConsumptionCache? cache = null)
    {
        ArgumentNullException.ThrowIfNull(chain);

        if (readingWindowDays is not { } days)
        {
            return Calculate(chain, kind, period.AddMonths(-1).LastDay, period.LastDay, cache);
        }

        var readings = ReadingsOf(chain, kind, cache);
        var warnings = new List<ConsumptionWarning>();
        var start = PickForWindow(readings, period.AddMonths(-1), days, null, warnings);
        var end = PickForWindow(readings, period, days, start, warnings);
        return Compute(chain, kind, start, end, warnings);
    }

    private static LocatedReading? PickForWindow(List<LocatedReading> readings, YearMonth period, (int From, int To) days, LocatedReading? excluded, List<ConsumptionWarning> warnings)
    {
        var (from, to) = ReadingWindow.For(period, days.From, days.To);
        var inside = Last(readings, r => r.Date >= from && r.Date <= to);
        if (inside is not null)
        {
            return inside;
        }

        var nextFrom = ReadingWindow.For(period.AddMonths(1), days.From, days.To).From;
        var picked = First(readings, r => r.Date > to && r.Date < nextFrom) ?? Last(readings, r => r.Date < from);
        if (picked is null || picked == excluded)
        {
            return null;
        }

        warnings.Add(new(ConsumptionWarningCodes.ReadingOutsideWindow, [period.ToString()]));
        return picked;
    }

    private static List<LocatedReading> ReadingsOf(MeterChain chain, RegisterKind kind, ConsumptionCache? cache)
    {
        if (cache is null)
        {
            return LocateReadings(chain, kind);
        }

        if (!cache.Readings.TryGetValue((chain, kind), out var readings))
        {
            cache.Readings[(chain, kind)] = readings = LocateReadings(chain, kind);
        }

        return readings;
    }

    private static LocatedReading? Last(List<LocatedReading> readings, Func<MeterReading, bool> match)
    {
        for (var i = readings.Count - 1; i >= 0; i--)
        {
            if (match(readings[i].Reading))
            {
                return readings[i];
            }
        }

        return null;
    }

    private static LocatedReading? First(List<LocatedReading> readings, Func<MeterReading, bool> match)
    {
        foreach (var reading in readings)
        {
            if (match(reading.Reading))
            {
                return reading;
            }
        }

        return null;
    }

    /// <summary>Readings of the register of the given kind over all meters of the chain, ordered by date, then by meter position.</summary>
    private static List<LocatedReading> LocateReadings(MeterChain chain, RegisterKind kind)
    {
        var result = new List<LocatedReading>();
        for (var index = 0; index < chain.Meters.Count; index++)
        {
            foreach (var reading in RegisterReadings(chain.Meters[index], kind))
            {
                result.Add(new LocatedReading(reading, index));
            }
        }

        // Readings are normally stored oldest first: sort only when they are not (the sort is stable, like the order of insertion).
        for (var i = 1; i < result.Count; i++)
        {
            if (result[i - 1].Reading.Date > result[i].Reading.Date)
            {
                return [.. result.OrderBy(l => l.Reading.Date).ThenBy(l => l.MeterIndex)];
            }
        }

        return result;
    }

    private static List<MeterReading> RegisterReadings(Meter meter, RegisterKind kind)
    {
        var readings = new List<MeterReading>();
        foreach (var register in meter.Registers)
        {
            if (register.IsDeleted || register.Kind != kind)
            {
                continue;
            }

            foreach (var reading in register.Readings)
            {
                if (!reading.IsDeleted)
                {
                    readings.Add(reading);
                }
            }
        }

        for (var i = 1; i < readings.Count; i++)
        {
            if (readings[i - 1].Date > readings[i].Date)
            {
                return [.. readings.OrderBy(r => r.Date)];
            }
        }

        return readings;
    }

    // The last reading of a replaced meter: its Final reading, or the estimated one the import stored on the removal date.
    private static MeterReading? LastReadingOf(Meter meter, List<MeterReading> own) =>
        own.LastOrDefault(r => r.Kind == ReadingKind.Final)
        ?? own.LastOrDefault(r => r.Kind == ReadingKind.Estimated && r.Date == meter.RemovedOn);

    private static LocatedReading? LatestOnOrBefore(List<LocatedReading> readings, DateOnly date) =>
        Last(readings, r => r.Date <= date);

    private static ConsumptionResult Compute(MeterChain chain, RegisterKind kind, LocatedReading? start, LocatedReading? end, List<ConsumptionWarning> warnings)
    {
        var segments = new List<ConsumptionSegment>();
        var complete = true;

        if (start is null)
        {
            warnings.Add(new(ConsumptionWarningCodes.MissingStartReading));
            complete = false;
        }

        if (end is null)
        {
            warnings.Add(new(ConsumptionWarningCodes.MissingEndReading));
            complete = false;
        }

        if (start is null || end is null)
        {
            return Finish(start, end, segments, warnings, false);
        }

        var (first, last) = (start.Value, end.Value);
        if (first.MeterIndex > last.MeterIndex)
        {
            warnings.Add(new(ConsumptionWarningCodes.NegativeConsumption));
            return Finish(start, end, segments, warnings, false);
        }

        for (var i = first.MeterIndex; i <= last.MeterIndex && complete; i++)
        {
            var meter = chain.Meters[i];
            var own = i == first.MeterIndex && i == last.MeterIndex ? null : RegisterReadings(meter, kind);

            MeterReading? segStart = i == first.MeterIndex ? first.Reading : FirstReading(own!);
            MeterReading? segEnd = i == last.MeterIndex ? last.Reading : LastReadingOf(meter, own!);

            if (segStart is null)
            {
                warnings.Add(new(ConsumptionWarningCodes.MissingInitialReading, [meter.Id]));
                complete = false;
            }
            else if (segEnd is null)
            {
                warnings.Add(new(ConsumptionWarningCodes.MissingFinalReading, [meter.Id]));
                complete = false;
            }
            else
            {
                complete = AddSegment(segments, warnings, meter, segStart, segEnd);
            }
        }

        return Finish(start, end, segments, warnings, complete);
    }

    private static MeterReading? FirstReading(List<MeterReading> readings) =>
        readings.FirstOrDefault(r => r.Kind == ReadingKind.Initial) ?? readings.FirstOrDefault();

    private static bool AddSegment(List<ConsumptionSegment> segments, List<ConsumptionWarning> warnings, Meter meter, MeterReading startReading, MeterReading endReading)
    {
        var rollover = false;
        var quantity = endReading.Value - startReading.Value;
        if (quantity < 0)
        {
            if (meter.Digits is not { } digits)
            {
                warnings.Add(new(ConsumptionWarningCodes.NegativeConsumption, [meter.Id]));
                return false;
            }

            quantity += Pow10(digits);
            rollover = true;
            warnings.Add(new(ConsumptionWarningCodes.RolloverAssumed, [meter.Id]));
        }

        segments.Add(new(meter.Id, startReading.Value, endReading.Value, MoneyMath.RoundQuantity(quantity), rollover));
        return true;
    }

    private static ConsumptionResult Finish(LocatedReading? start, LocatedReading? end, List<ConsumptionSegment> segments, List<ConsumptionWarning> warnings, bool complete)
    {
        if (complete)
        {
            if (start?.Reading.Kind == ReadingKind.Estimated || end?.Reading.Kind == ReadingKind.Estimated)
            {
                warnings.Add(new(ConsumptionWarningCodes.EstimatedReadingUsed));
            }
        }
        else
        {
            segments = [];
        }

        var quantity = complete ? MoneyMath.RoundQuantity(segments.Sum(s => s.Quantity)) : 0m;
        return new ConsumptionResult(quantity, start?.Reading, end?.Reading, segments, warnings, complete);
    }

    private static decimal Pow10(int digits)
    {
        var result = 1m;
        for (var i = 0; i < digits; i++)
        {
            result *= 10m;
        }

        return result;
    }
}
