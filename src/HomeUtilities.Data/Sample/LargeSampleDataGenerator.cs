using HomeUtilities.Core;
using HomeUtilities.Core.Abstractions;
using HomeUtilities.Core.Billing;
using HomeUtilities.Core.Common;
using HomeUtilities.Core.Domain;
using HomeUtilities.Core.Equalized;
using HomeUtilities.Core.Tariffs;
using Microsoft.EntityFrameworkCore;

namespace HomeUtilities.Data.Sample;

/// <summary>
/// Fills an empty database with a large, invented history for timing runs (T-060, test mode only): 3 properties, 7 contracts
/// with a bill for every month (and one payment per bill, except the last bill of two contracts), tariffs with price changes
/// and meters with monthly readings. Deterministic: a fixed seed and dates relative to today. No attachments.
/// </summary>
public sealed class LargeSampleDataGenerator(
    IDbContextFactory<HomeUtilitiesDbContext> factory,
    IDatabaseInitializer initializer,
    IClock clock)
{
    /// <summary>Months of history of a full run.</summary>
    public const int DefaultMonths = 270;

    private const int BatchSize = 200;
    private const decimal VatPercent = 21m;

    /// <summary>A price change every this many months.</summary>
    private const int PriceStepMonths = 36;

    /// <summary>Fills the database; false (and nothing written) when there already is a property.</summary>
    public async Task<bool> FillAsync(int months = DefaultMonths, CancellationToken ct = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(months, 2);
        await initializer.InitializeAsync(ct);

        List<Category> categories;
        await using (var db = await factory.CreateDbContextAsync(ct))
        {
            if (await db.Properties.AnyAsync(ct))
            {
                return false;
            }

            categories = await db.Categories.ToListAsync(ct);
        }

        var today = clock.Today;
        var first = YearMonth.From(today).AddMonths(-months);
        var random = new Random(20261229);
        var categoryIds = Enum.GetValues<ServiceKind>().ToDictionary(
            k => k,
            k => BuiltInCategories.FindFor(k, categories)
                ?? throw new InvalidOperationException($"The built-in category for {k} is missing."));

        Property[] properties =
        [
            NewProperty("Flat in town", PropertyKind.Apartment, "1 Example Street, apt. 12, Exampleville", 0, first, 52.3m, 3m),
            NewProperty("Cottage", PropertyKind.Cottage, "Lakeside 7, Sampletown", 1, first, 64m, 2m),
            NewProperty("Garage", PropertyKind.Garage, "Garage row 3, box 15, Exampleville", 2, first, 18m, 1m),
        ];
        var (flat, cottage, garage) = (properties[0], properties[1], properties[2]);

        Supplier[] suppliers =
        [
            new() { Name = "Riverside Water" },
            new() { Name = "Northern Heat" },
            new() { Name = "BrightGrid Energy" },
            new() { Name = "Oak Street Management" },
            new() { Name = "CleanCity Waste" },
            new() { Name = "FiberNet" },
        ];

        Contract NewContract(Property property, int supplier, ServiceKind service, string title, BillingMode mode, int number) => new()
        {
            PropertyId = property.Id,
            SupplierId = suppliers[supplier].Id,
            Service = service,
            Title = title,
            CategoryId = categoryIds[service],
            CustomerNumber = $"CN-{number}",
            ContractNumber = $"C/{number}",
            ValidFrom = first.FirstDay,
            BillingMode = mode,
            ReadingDayFrom = 25,
            ReadingDayTo = 28,
            BillDay = 5,
            PaymentDueDay = 20,
        };

        var water = NewContract(flat, 0, ServiceKind.ColdWater, "Water and sewerage", BillingMode.Actual, 70001);
        var heat = NewContract(flat, 1, ServiceKind.Heating, "Heating and hot water", BillingMode.Actual, 70002);
        var power = NewContract(flat, 2, ServiceKind.Electricity, "Electricity", BillingMode.Actual, 70003);
        var maintenance = NewContract(flat, 3, ServiceKind.Maintenance, "Maintenance", BillingMode.Actual, 70004);
        var equalized = NewContract(cottage, 2, ServiceKind.Electricity, "Electricity (day/night, equalized)", BillingMode.Equalized, 70005);
        var waste = NewContract(cottage, 4, ServiceKind.Waste, "Waste", BillingMode.Actual, 70006);
        var internet = NewContract(garage, 5, ServiceKind.InternetTv, "Internet and TV", BillingMode.Fixed, 70007);
        Contract[] contracts = [water, heat, power, maintenance, equalized, waste, internet];

        // Meters with their readings.
        var cold = NewMeter(flat, MeterResource.ColdWater, MeterUnit.M3, "Kitchen cold", first, (RegisterKind.Total, 100m, 3.1m));
        var hot = NewMeter(flat, MeterResource.HotWater, MeterUnit.M3, "Kitchen hot", first, (RegisterKind.Total, 50m, 1.6m));
        var electricity = NewMeter(flat, MeterResource.Electricity, MeterUnit.KWh, "Hallway", first, (RegisterKind.Total, 10_000m, 130m));
        var cottageMeter = NewMeter(cottage, MeterResource.Electricity, MeterUnit.KWh, "Cottage hall", first, (RegisterKind.Day, 8_000m, 90m), (RegisterKind.Night, 5_000m, 60m));

        Meter NewMeter(Property property, MeterResource resource, MeterUnit unit, string location, YearMonth from, params (RegisterKind Kind, decimal Start, decimal Step)[] registers)
        {
            var meter = new Meter
            {
                PropertyId = property.Id,
                Resource = resource,
                Unit = unit,
                Location = location,
                SerialNumber = $"SN-{100000 + random.Next(900000)}",
                Digits = 6,
                InstalledOn = from.FirstDay,
            };
            foreach (var (kind, start, step) in registers)
            {
                var register = new MeterRegister { MeterId = meter.Id, Kind = kind, Direction = EnergyDirection.Import };
                var value = start;
                for (var i = 0; i < months; i++)
                {
                    var month = from.AddMonths(i);
                    if (i > 0)
                    {
                        value += Math.Round(step * (0.8m + (decimal)random.NextDouble() * 0.4m), 3);
                    }

                    register.Readings.Add(new MeterReading
                    {
                        RegisterId = register.Id,
                        Date = new DateOnly(month.Year, month.Month, 26),
                        Value = value,
                        Kind = ReadingKind.Regular,
                    });
                }

                meter.Registers.Add(register);
            }

            return meter;
        }

        ContractMeter Link(Contract contract, Meter meter) => new() { ContractId = contract.Id, MeterId = meter.Id, ValidFrom = meter.InstalledOn };
        ContractMeter[] links = [Link(water, cold), Link(water, hot), Link(heat, hot), Link(power, electricity), Link(equalized, cottageMeter)];

        // Tariffs: 2 to 4 lines per contract, a new price every three years.
        TariffComponent Line(Contract contract, int order, string name, ServiceKind kind, ChargeBasis basis, decimal price)
        {
            var component = new TariffComponent
            {
                ContractId = contract.Id,
                Name = name,
                ChargeKind = kind,
                Basis = basis,
                VatCode = "LV-STANDARD",
                SortOrder = order,
            };
            for (var i = 0; i < months; i += PriceStepMonths)
            {
                component.Rates.Add(new TariffRate
                {
                    ComponentId = component.Id,
                    ValidFrom = first.AddMonths(i).FirstDay,
                    Price = Math.Round(price * (1m + 0.05m * (i / PriceStepMonths)), 4),
                    Currency = Currency.EUR,
                });
            }

            return component;
        }

        var day = Line(equalized, 0, "Energy, day", ServiceKind.Electricity, ChargeBasis.PerUnit, 0.11m);
        day.RegisterKinds = [RegisterKind.Day];
        var night = Line(equalized, 1, "Energy, night", ServiceKind.Electricity, ChargeBasis.PerUnit, 0.07m);
        night.RegisterKinds = [RegisterKind.Night];
        var hotWater = Line(heat, 0, "Hot water heating", ServiceKind.WaterHeating, ChargeBasis.PerUnit, 3.1m);
        TariffComponent[] tariffs =
        [
            Line(water, 0, "Water supply", ServiceKind.ColdWater, ChargeBasis.PerUnit, 1.1m),
            Line(water, 1, "Sewerage", ServiceKind.Sewerage, ChargeBasis.PerUnit, 0.8m),
            hotWater,
            Line(heat, 1, "Heating by area", ServiceKind.Heating, ChargeBasis.PerArea, 0.9m),
            Line(heat, 2, "Service fee", ServiceKind.Heating, ChargeBasis.FixedMonthly, 1.2m),
            Line(power, 0, "Energy", ServiceKind.Electricity, ChargeBasis.PerUnit, 0.09m),
            Line(power, 1, "Distribution", ServiceKind.Electricity, ChargeBasis.PerUnit, 0.035m),
            Line(power, 2, "Fixed fee", ServiceKind.Electricity, ChargeBasis.FixedMonthly, 1.5m),
            Line(maintenance, 0, "Maintenance", ServiceKind.Maintenance, ChargeBasis.PerArea, 0.55m),
            Line(maintenance, 1, "Repair fund", ServiceKind.Maintenance, ChargeBasis.PerArea, 0.1m),
            day,
            night,
            Line(equalized, 2, "Fixed fee", ServiceKind.Electricity, ChargeBasis.FixedMonthly, 2.0m),
            Line(waste, 0, "Waste", ServiceKind.Waste, ChargeBasis.PerResident, 3.5m),
            Line(waste, 1, "Container", ServiceKind.Waste, ChargeBasis.FixedMonthly, 1.0m),
            Line(internet, 0, "Internet", ServiceKind.InternetTv, ChargeBasis.FixedMonthly, 14m),
            Line(internet, 1, "TV", ServiceKind.InternetTv, ChargeBasis.FixedMonthly, 8m),
        ];

        // Equalized plans: a new monthly amount every year.
        var plans = new List<EqualizedPlan>();
        for (var i = 0; i < months; i += 12)
        {
            plans.Add(new EqualizedPlan
            {
                ContractId = equalized.Id,
                ValidFrom = first.AddMonths(i).FirstDay,
                ValidTo = i + 12 < months ? first.AddMonths(i + 11).LastDay : null,
                MonthlyAmount = 18m + i / 12,
            });
        }

        await SaveAsync([.. properties, .. suppliers, .. contracts], ct);
        await SaveAsync([cold, hot, electricity, cottageMeter], ct);
        await SaveAsync([.. links, .. tariffs, .. plans], ct);

        // Bills and their payments, month by month.
        var batch = new List<object>();
        var number = 0;
        for (var i = 0; i < months; i++)
        {
            var period = first.AddMonths(i);
            foreach (var contract in contracts)
            {
                number++;
                var bill = Bill.CreateFor(contract, period, clock);
                bill.Number = $"INV-{period.Year}-{number:00000}";
                bill.IssuedOn = Earlier(DayOf(period.AddMonths(1), 5), today);
                bill.DueOn = DayOf(period.AddMonths(1), 20);
                var gross = contract == equalized
                    ? 18m + i / 12
                    : MoneyMath.Round(12m + 5m * Array.IndexOf(contracts, contract) + (decimal)random.NextDouble() * 9m);
                var split = MoneyMath.FromGross(gross, VatPercent);
                bill.Net = split.Net;
                bill.VatPercent = VatPercent;
                bill.Vat = split.Vat;
                bill.Gross = split.Gross;
                if (number % 10 == 0)
                {
                    AddLines(bill);
                }

                batch.Add(bill);

                var unpaid = i == months - 1 && (contract == water || contract == power);
                if (!unpaid)
                {
                    var payment = new Payment
                    {
                        ContractId = contract.Id,
                        PropertyId = contract.PropertyId,
                        PaidOn = Earlier(DayOf(period.AddMonths(1), 17), today),
                        Amount = bill.Gross,
                        Currency = bill.Currency,
                        Method = PaymentMethod.BankTransfer,
                        Reference = bill.Number,
                    };
                    payment.Allocations.Add(new PaymentAllocation { PaymentId = payment.Id, BillId = bill.Id, Amount = bill.Gross });
                    batch.Add(payment);
                }

                if (batch.Count >= BatchSize)
                {
                    await SaveAsync(batch, ct);
                    batch.Clear();
                }
            }
        }

        await SaveAsync(batch, ct);
        return true;
    }

    // Three lines that add up to the bill exactly: the last one takes the rounding rest.
    private static void AddLines(Bill bill)
    {
        var net = bill.Net ?? 0m;
        var vat = bill.Vat ?? 0m;
        var partNet = MoneyMath.Round(net / 3m);
        var partVat = MoneyMath.Round(vat / 3m);
        for (var i = 0; i < 3; i++)
        {
            var lineNet = i < 2 ? partNet : net - 2 * partNet;
            var lineVat = i < 2 ? partVat : vat - 2 * partVat;
            bill.Lines.Add(new BillLine
            {
                BillId = bill.Id,
                Description = $"Item {i + 1}",
                Net = lineNet,
                VatPercent = bill.VatPercent,
                Vat = lineVat,
                Gross = lineNet + lineVat,
                SortOrder = i,
            });
        }
    }

    private async Task SaveAsync(IReadOnlyList<object> entities, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);

        // As on a synced device: nothing waits to be uploaded.
        db.SuppressOutbox = true;
        db.AddRange(entities);
        await db.SaveChangesAsync(ct);
    }

    private static Property NewProperty(string name, PropertyKind kind, string address, int order, YearMonth from, decimal area, decimal residents)
    {
        var property = new Property { Name = name, Kind = kind, Address = address, SortOrder = order };
        property.Parameters.Add(new PropertyParameter { PropertyId = property.Id, Kind = PropertyParameterKind.TotalArea, Value = area, ValidFrom = from.FirstDay });
        property.Parameters.Add(new PropertyParameter { PropertyId = property.Id, Kind = PropertyParameterKind.DeclaredResidents, Value = residents, ValidFrom = from.FirstDay });
        return property;
    }

    private static DateOnly DayOf(YearMonth month, int day) => new(month.Year, month.Month, day);

    private static DateOnly Earlier(DateOnly a, DateOnly b) => a < b ? a : b;
}
