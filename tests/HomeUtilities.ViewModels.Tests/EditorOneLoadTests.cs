using HomeUtilities.Core.Abstractions;
using HomeUtilities.Core.Billing;
using HomeUtilities.Core.Common;
using HomeUtilities.Core.Domain;
using HomeUtilities.Core.Equalized;

namespace HomeUtilities.ViewModels.Tests;

/// <summary>
/// T-062: the contract and bill editors read their bills and payments once when they open, and again on appearing only after
/// something was saved.
/// </summary>
public sealed class EditorOneLoadTests : IDisposable
{
    private static readonly string Euro = "Currency_Symbol_EUR [en]";

    private readonly DataChangeNotifier _changes = new();
    private readonly BillTestKit _kit = new(new DateOnly(2026, 11, 10));

    public EditorOneLoadTests()
    {
        ViewModelBase.DataChanges = _changes;
        ViewModelBase.GateClock = _kit.Kit.Clock;
    }

    public void Dispose()
    {
        ViewModelBase.DataChanges = null;
        ViewModelBase.GateClock = null;
    }

    [Fact]
    public async Task Contract_ReadsBillsAndPaymentsOnce_AndTheFirstAppearanceReadsNothing()
    {
        var data = Arrange();
        var vm = _kit.Kit.CreateContractEditor();

        await vm.LoadAsync(data.Contract.PropertyId, data.Contract.Id);

        Assert.Equal((1, 1, 0), Reads());

        await vm.OnAppearingAsync();

        Assert.Equal((1, 1, 0), Reads());
    }

    [Fact]
    public async Task Contract_AppearingAgain_ReadsOnlyAfterASave()
    {
        var data = Arrange();
        var vm = _kit.Kit.CreateContractEditor();
        await vm.LoadAsync(data.Contract.PropertyId, data.Contract.Id);
        await vm.OnAppearingAsync();
        _kit.AddPayment(30m, (data.September, 30m));

        // Nothing was announced: the card stays as it is.
        await vm.OnAppearingAsync();
        Assert.Equal((1, 1, 0), Reads());

        _changes.Notify();
        await vm.OnAppearingAsync();

        Assert.Equal((2, 2, 0), Reads());
        Assert.Equal(BillBadgeKind.Paid, vm.BillRows[1].Badge);
        Assert.Equal(Money(175m), vm.BalancePaidText);

        await vm.OnAppearingAsync();
        Assert.Equal((2, 2, 0), Reads());
    }

    [Fact]
    public async Task Contract_AppearingOnANewDay_ReadsAgain()
    {
        var data = Arrange();
        var vm = _kit.Kit.CreateContractEditor();
        await vm.LoadAsync(data.Contract.PropertyId, data.Contract.Id);

        _kit.Kit.Clock.Today = new DateOnly(2026, 11, 21);
        await vm.OnAppearingAsync();

        // The October bill was due on 20 November.
        Assert.Equal(BillBadgeKind.Overdue, vm.BillRows[0].Badge);
    }

    [Fact]
    public async Task Contract_ARefreshKeepsWhatWasTyped()
    {
        var data = Arrange();
        var vm = _kit.Kit.CreateContractEditor();
        await vm.LoadAsync(data.Contract.PropertyId, data.Contract.Id);
        vm.ContractTitle = "Not saved yet";

        _changes.Notify();
        await vm.OnAppearingAsync();

        Assert.Equal("Not saved yet", vm.ContractTitle);
        Assert.True(vm.IsDirty);
    }

    [Fact]
    public async Task Contract_CardsShowStatesBalanceAndTaxYears()
    {
        // Billed 30 + 40 + 50 + 60 = 180. Paid by the contract's own payments 55 + 20 + 70 = 145 (the 15 of the other
        // contract's payment counts for the August bill, not for the balance). Unallocated: the 70 whose allocation was deleted.
        var data = Arrange();
        data.July.Kind = BillKind.TaxInstallment;
        data.August.Kind = BillKind.TaxInstallment;
        var vm = _kit.Kit.CreateContractEditor();

        await vm.LoadAsync(data.Contract.PropertyId, data.Contract.Id);

        Assert.Equal(["10.2026", "09.2026", "08.2026", "07.2026"], vm.BillRows.Select(r => r.PeriodText));
        Assert.Equal(
            [BillBadgeKind.Unpaid, BillBadgeKind.Overdue, BillBadgeKind.Overdue, BillBadgeKind.Paid],
            vm.BillRows.Select(r => r.Badge));
        Assert.Equal($"BillBadgeOverdueOpen {Money(30m)} [en]", vm.BillRows[1].BadgeText);
        Assert.Equal($"BillBadgeOverdueOpen {Money(25m)} [en]", vm.BillRows[2].BadgeText);
        Assert.Equal(Money(180m), vm.BalanceBilledText);
        Assert.Equal(Money(145m), vm.BalancePaidText);
        Assert.Equal(BalanceKind.Debt, vm.BalanceKind);
        Assert.Equal($"ContractBalanceDebt {Money(35m)} [en]", vm.BalanceResultText);
        Assert.True(vm.HasUnallocated);
        Assert.Equal($"ContractBalanceUnallocated {Money(70m)} [en]", vm.UnallocatedText);

        var year = Assert.Single(vm.TaxYears);
        Assert.Equal($"TaxYearHeader 2026|{Money(70m)} [en]", year.HeaderText);
        Assert.Equal($"TaxYearSummary {Money(45m)}|{Money(25m)} [en]", year.SummaryText);
    }

    [Fact]
    public async Task EqualizedContract_ReadsBillsOnce_AndShowsThePlanAndSettlement()
    {
        // October: 30.00 billed by the plan, 45.10 calculated from the readings, so 15.10 more is expected.
        var contract = _kit.AddWaterContract();
        contract.BillingMode = BillingMode.Equalized;
        _kit.AddBill(contract, new YearMonth(2026, 10), 30m);
        _kit.Kit.Plans.All.Add(new EqualizedPlan { ContractId = contract.Id, ValidFrom = new DateOnly(2026, 10, 1), MonthlyAmount = 30m });
        var vm = _kit.Kit.CreateContractEditor();

        await vm.LoadAsync(contract.PropertyId, contract.Id);

        Assert.Equal((1, 1, 0), Reads());
        Assert.Single(vm.PlanRows);
        Assert.StartsWith($"EqSummarySurcharge {Money(15.10m)}|10.2026|", vm.PlanSummaryText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Bill_ReadsThePaymentsOnce_AndTheFirstAppearanceReadsNothing()
    {
        var data = Arrange();
        var vm = _kit.CreateEditor();

        await vm.LoadAsync(data.August.Id);
        await vm.PendingRefresh;
        await vm.OnAppearingAsync();

        Assert.Equal((0, 1, 0), Reads());
        // Paid by the other contract's payment; the prepayment is this contract's own.
        Assert.Equal(Money(15m), vm.PaidAmountText);
        Assert.Equal(Money(25m), vm.OpenAmountText);
        Assert.Single(vm.PaymentRows);
        Assert.Equal($"BillUsePrepayment {Money(70m)} [en]", vm.UsePrepaymentText);
    }

    [Fact]
    public async Task Bill_AppearingAfterAPaymentWasSaved_ReadsAgain()
    {
        var data = Arrange();
        var vm = _kit.CreateEditor();
        await vm.LoadAsync(data.August.Id);
        _kit.AddPayment(25m, (data.August, 25m));
        _changes.Notify();

        await vm.OnAppearingAsync();

        Assert.Equal((0, 2, 0), Reads());
        Assert.Equal(BillBadgeKind.Paid, vm.StatusKind);
        Assert.Equal(2, vm.PaymentRows.Count);
    }

    private static string Money(decimal amount) => BillText.Money(amount, Euro);

    private (int Bills, int ContractPayments, int BillPayments) Reads() =>
        (_kit.Bills.ContractReads, _kit.Payments.ContractReads, _kit.Payments.BillReads);

    /// <summary>
    /// July 30 (paid by a payment split with the second contract), August 40 (15 paid by the second contract's payment),
    /// September 50 (20 paid), October 60 (only a deleted allocation; the 70 of it are a prepayment).
    /// </summary>
    private (Contract Contract, Bill July, Bill August, Bill September) Arrange()
    {
        var contract = _kit.AddWaterContract(tariff: false);
        var other = _kit.AddWaterContract("Gas", tariff: false);
        var july = _kit.AddBill(contract, new YearMonth(2026, 7), 30m);
        var august = _kit.AddBill(contract, new YearMonth(2026, 8), 40m);
        var september = _kit.AddBill(contract, new YearMonth(2026, 9), 50m);
        var october = _kit.AddBill(contract, new YearMonth(2026, 10), 60m);
        var elsewhere = _kit.AddBill(other, new YearMonth(2026, 9), 25m);

        _kit.AddPayment(55m, (july, 30m), (elsewhere, 25m));
        _kit.AddPayment(15m, (elsewhere, 0m), (august, 15m));
        _kit.AddPayment(20m, (september, 20m));
        _kit.AddPayment(70m, (october, 70m)).Allocations[0].IsDeleted = true;
        return (contract, july, august, september);
    }
}
