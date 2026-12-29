using HomeUtilities.Data.Sample;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace HomeUtilities.Data.Tests.Sample;

public class LargeSampleDataGeneratorTests
{
    // A short history keeps the test fast; a full run has 270 months.
    private const int Months = 40;

    private static LargeSampleDataGenerator Generator(TestDb db) => new(db.Factory, new DatabaseInitializer(db.Factory), db.Clock);

    [Fact]
    public async Task FillsTheExpectedCountsOnce()
    {
        using var test = new TestDb();

        Assert.True(await Generator(test).FillAsync(Months));
        Assert.False(await Generator(test).FillAsync(Months));

        await using var db = test.NewContext();
        Assert.Equal(3, await db.Properties.CountAsync());
        var contracts = await db.Contracts.ToListAsync();
        Assert.Equal(7, contracts.Count);
        Assert.Single(contracts, c => c.BillingMode == Core.Domain.BillingMode.Equalized);

        var bills = await db.Bills.Include(b => b.Lines).ToListAsync();
        Assert.Equal(7 * Months, bills.Count);
        Assert.All(contracts, c => Assert.Equal(Months, bills.Count(b => b.ContractId == c.Id)));
        Assert.Equal(7 * Months / 10, bills.Count(b => b.Lines.Count == 3));
        Assert.Equal(7 * Months / 10 * 3, bills.Sum(b => b.Lines.Count));

        // One payment per bill; the last bill of two contracts stays unpaid.
        var payments = await db.Payments.Include(p => p.Allocations).ToListAsync();
        Assert.Equal((7 * Months) - 2, payments.Count);
        var paid = payments.Select(p => Assert.Single(p.Allocations).BillId).ToHashSet();
        var unpaid = bills.Where(b => !paid.Contains(b.Id)).ToList();
        Assert.Equal(2, unpaid.Select(b => b.ContractId).Distinct().Count());
        Assert.All(unpaid, b => Assert.Equal(bills.Max(x => x.Period.FirstDay), b.Period.FirstDay));

        var lines = await db.TariffComponents.GroupBy(c => c.ContractId).Select(g => g.Count()).ToListAsync();
        Assert.Equal(7, lines.Count);
        Assert.All(lines, count => Assert.InRange(count, 2, 4));
        Assert.True(await db.TariffRates.CountAsync() > await db.TariffComponents.CountAsync(), "prices change over the years");

        var readings = await db.MeterReadings.GroupBy(r => r.RegisterId).Select(g => g.Count()).ToListAsync();
        Assert.All(readings, count => Assert.Equal(Months, count));
        Assert.Equal(0, await db.Attachments.CountAsync());
    }

    [Fact]
    public async Task AmountsAddUpAndAreTheSameOnEveryRun()
    {
        using var first = new TestDb();
        using var second = new TestDb();
        await Generator(first).FillAsync(Months);
        await Generator(second).FillAsync(Months);

        await using var a = first.NewContext();
        await using var b = second.NewContext();
        var bills = await a.Bills.Include(x => x.Lines).ToListAsync();
        Assert.All(bills, bill =>
        {
            Assert.Equal(bill.Gross, bill.Net + bill.Vat);
            if (bill.Lines.Count > 0)
            {
                Assert.Equal(bill.Gross, bill.Lines.Sum(l => l.Gross));
                Assert.Equal(bill.Net, bill.Lines.Sum(l => l.Net));
            }
        });

        var other = await b.Bills.ToListAsync();
        Assert.Equal(bills.Sum(x => x.Gross), other.Sum(x => x.Gross));
        Assert.Equal(
            (await a.MeterReadings.ToListAsync()).Sum(r => r.Value),
            (await b.MeterReadings.ToListAsync()).Sum(r => r.Value));
    }
}
