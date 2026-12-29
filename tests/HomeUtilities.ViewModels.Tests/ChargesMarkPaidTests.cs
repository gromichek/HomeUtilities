using HomeUtilities.Core.Abstractions;
using HomeUtilities.Core.Billing;
using HomeUtilities.Core.Common;
using HomeUtilities.Core.Domain;

namespace HomeUtilities.ViewModels.Tests;

/// <summary>"Mark as paid" and "Account" on the Charges cards (T-065).</summary>
public class ChargesMarkPaidTests
{
    private static readonly DateOnly Today = new(2026, 10, 27);

    private readonly BillTestKit _kit = new(Today);
    private readonly Contract _contract;

    public ChargesMarkPaidTests()
    {
        _contract = _kit.AddWaterContract(tariff: false, timing: BillingTiming.InServiceMonth);
    }

    private Bill AddBill(decimal gross, bool draft = false)
    {
        var bill = new Bill
        {
            ContractId = _contract.Id,
            PropertyId = _contract.PropertyId,
            SupplierId = _contract.SupplierId,
            CategoryId = _contract.CategoryId,
            Period = YearMonth.From(Today),
            Kind = BillKind.Regular,
            Gross = gross,
            IsDraft = draft,
        };
        _kit.Bills.All.Add(bill);
        return bill;
    }

    private async Task<ChargesViewModel> LoadAsync(IDataChangeNotifier? changes = null)
    {
        var vm = _kit.Kit.CreateCharges(changes: changes);
        await vm.OnAppearingAsync();
        return vm;
    }

    private async Task PayPartAsync(Bill bill, decimal amount)
    {
        var payment = new Payment { ContractId = bill.ContractId, PropertyId = bill.PropertyId, PaidOn = Today, Amount = amount, Currency = bill.Currency };
        payment.Allocations.Add(new PaymentAllocation { PaymentId = payment.Id, BillId = bill.Id, Amount = amount });
        await _kit.Payments.SaveAsync(payment);
    }

    [Fact]
    public async Task Without_a_bill_only_the_account_is_offered()
    {
        var card = Assert.Single((await LoadAsync()).Cards);

        Assert.False(card.CanMarkPaid);
        Assert.True(card.ShowAccount);
        Assert.True(card.ShowEnterBill);
    }

    [Theory]
    [InlineData(10, false, true)]
    [InlineData(10, true, false)]
    [InlineData(-5, false, true)]
    public async Task The_button_follows_the_rule_of_the_bills_list(int gross, bool draft, bool offered)
    {
        var bill = AddBill(gross, draft);
        var card = Assert.Single((await LoadAsync()).Cards);
        var bills = _kit.CreateBills();
        await bills.ReloadAsync();

        Assert.Equal(offered, card.CanMarkPaid);
        Assert.Equal(offered, bills.Items.Single(i => i.Id == bill.Id).CanMarkPaid);
        Assert.True(card.ShowAccount);
    }

    [Fact]
    public async Task A_partially_paid_bill_can_be_paid_and_a_paid_one_cannot()
    {
        var bill = AddBill(10m);
        await PayPartAsync(bill, 4m);
        var vm = await LoadAsync();
        Assert.True(Assert.Single(vm.Cards).CanMarkPaid);
        Assert.Contains("BillBadgePartial", vm.Cards[0].BillText, StringComparison.Ordinal);

        await vm.MarkPaidAsync(bill.Id);

        Assert.False(vm.Cards[0].CanMarkPaid);
        Assert.Contains("BillBadgePaid", vm.Cards[0].BillText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Mark_as_paid_creates_one_payment_of_the_open_amount_dated_today_and_keeps_the_card()
    {
        var bill = AddBill(10m);
        var changes = new DataChangeNotifier();
        var vm = await LoadAsync(changes);
        var card = Assert.Single(vm.Cards);
        var month = vm.Month;
        card.IsExpanded = false;

        await Task.WhenAll(vm.MarkPaidAsync(bill.Id), vm.MarkPaidAsync(bill.Id));

        var payment = Assert.Single(await _kit.Payments.ListByBillAsync(bill.Id));
        Assert.Equal(10m, payment.Amount);
        Assert.Equal(Today, payment.PaidOn);
        Assert.Same(card, Assert.Single(vm.Cards));
        Assert.False(card.IsExpanded);
        Assert.False(card.CanMarkPaid);
        Assert.Equal(month, vm.Month);
        Assert.Equal(["BillMarkedPaid [en]"], _kit.Kit.Toast.Messages);
    }

    [Fact]
    public async Task Undo_removes_the_payment_and_offers_the_button_again()
    {
        var bill = AddBill(10m);
        _kit.Kit.Toast.ActionResult = (_, _) => true;
        var vm = await LoadAsync();
        var card = Assert.Single(vm.Cards);

        await vm.MarkPaidAsync(bill.Id);

        Assert.Empty(await _kit.Payments.ListByBillAsync(bill.Id));
        Assert.Same(card, Assert.Single(vm.Cards));
        Assert.True(card.CanMarkPaid);
        Assert.Contains("BillBadge", card.BillText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_account_button_opens_the_dialog_of_the_contract()
    {
        var card = Assert.Single((await LoadAsync()).Cards);

        card.AccountCommand!.Execute(null);

        var dialog = Assert.IsType<SupplierAccountViewModel>(_kit.Kit.Dialogs.LastEditor);
        Assert.Equal(_contract.Title, dialog.ContractTitle);
    }
}
