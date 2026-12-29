using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HomeUtilities.Core.Abstractions;
using HomeUtilities.Core.Billing;
using HomeUtilities.ViewModels.Common;

namespace HomeUtilities.ViewModels;

// The "Bills" card of the contract editor: the last bills of the contract, a link to all of them and a button for a new one.
public sealed partial class ContractEditViewModel
{
    /// <summary>How many bills the card lists.</summary>
    public const int BillsShown = 6;

    private readonly IBillStore _billStore;
    private readonly IPaymentStore _paymentStore;
    private readonly BillTemplateLauncher _templateLauncher;
    private IReadOnlyList<(Bill Bill, BillState State)> _recentBills = [];

    [ObservableProperty]
    private IReadOnlyList<ContractBillRowViewModel> _billRows = [];

    [ObservableProperty]
    private string _billsHeader = string.Empty;

    [ObservableProperty]
    private string _billsEmptyText = string.Empty;

    [ObservableProperty]
    private string _allBillsText = string.Empty;

    [ObservableProperty]
    private string _addBillText = string.Empty;

    [ObservableProperty]
    private string _templateFromContractText = string.Empty;

    /// <summary>The card is shown for a saved contract.</summary>
    public bool ShowBillsCard => !IsNew;

    public bool HasBills => BillRows.Count > 0;

    public bool HasNoBills => BillRows.Count == 0;

    /// <summary>
    /// The bills of the contract (without drafts) and every payment that belongs to it or settles one of them, read together
    /// and handed to the cards that need them.
    /// </summary>
    private sealed record ContractMoney(IReadOnlyList<Bill> Bills, IReadOnlyList<Payment> Payments)
    {
        private readonly ILookup<Guid, Payment> _byBill = Payments
            .SelectMany(p => p.Allocations.Select(a => a.BillId).Distinct(), (payment, billId) => (billId, payment))
            .ToLookup(x => x.billId, x => x.payment);

        public BillState StateOf(Bill bill, DateOnly today) => BillStatus.Of(bill, _byBill[bill.Id], today);
    }

    /// <summary>One read of the bills and one of the payments; a new contract has none.</summary>
    private async Task<ContractMoney> ReadMoneyAsync() => IsNew
        ? new ContractMoney([], [])
        : new ContractMoney(
            await _billStore.ListByContractAsync(_contract.Id),
            await _paymentStore.ListByContractAsync(_contract.Id));

    /// <summary>Re-reads the bills and payments for the bills and balance cards.</summary>
    private async Task LoadBillsAsync() => LoadBills(await ReadMoneyAsync());

    /// <summary>The newest bills of the contract with their payment state, then the balance.</summary>
    private void LoadBills(ContractMoney money)
    {
        _recentBills =
        [
            .. money.Bills
                .OrderByDescending(b => b.Period)
                .ThenByDescending(b => b.CreatedAt)
                .Take(BillsShown)
                .Select(b => (b, money.StateOf(b, _clock.Today))),
        ];

        RebuildBills();
        LoadBalance(money);
    }

    private void RebuildBills()
    {
        BillRows =
        [
            .. _recentBills.Select(r => new ContractBillRowViewModel(
                r.Bill.Id,
                BillText.Period(r.Bill.Period),
                BillText.Money(r.Bill.Gross, _localizer["Currency_Symbol_" + r.Bill.Currency]),
                BillBadge.KindOf(r.State),
                BillBadge.TextOf(_localizer, r.State, _localizer["Currency_Symbol_" + r.Bill.Currency]),
                () => _ = RunSafeAsync(() => _navigation.GoToAsync(
                    Routes.BillEdit,
                    new Dictionary<string, object> { [EditorNavigation.IdParameter] = r.Bill.Id })))),
        ];
        OnPropertyChanged(nameof(ShowBillsCard));
        OnPropertyChanged(nameof(HasBills));
        OnPropertyChanged(nameof(HasNoBills));
    }

    /// <summary>"All bills": the Bills screen for the property with this contract highlighted.</summary>
    [RelayCommand]
    private Task OpenAllBillsAsync() => RunSafeAsync(() => _navigation.GoToAsync(
        Routes.BillsFor,
        new Dictionary<string, object>
        {
            [EditorNavigation.PropertyIdParameter] = _contract.PropertyId,
            [EditorNavigation.ContractIdParameter] = _contract.Id,
        }));

    /// <summary>"＋": a new bill for this contract.</summary>
    [RelayCommand]
    private Task AddBillAsync() => RunSafeAsync(() => _navigation.GoToAsync(
        Routes.BillEdit,
        new Dictionary<string, object>
        {
            [EditorNavigation.ContractIdParameter] = _contract.Id,
            [EditorNavigation.PropertyIdParameter] = _contract.PropertyId,
        }));

    /// <summary>"＋ Template from this contract": a new bill template that starts from this contract.</summary>
    [RelayCommand]
    private Task TemplateFromContractAsync() => RunSafeAsync(async () =>
    {
        if (IsNew)
        {
            return;
        }

        if (IsDirty)
        {
            await Dialogs.AlertAsync(_localizer["Dialog_Error_Title"], _localizer["BillSaveBeforeTemplate"]);
            return;
        }

        await _templateLauncher.FromContractAsync(_contract.Id);
    });
}
