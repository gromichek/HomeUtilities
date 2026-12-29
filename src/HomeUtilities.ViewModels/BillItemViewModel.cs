using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HomeUtilities.ViewModels.Common;
using HomeUtilities.Core.Billing;
using HomeUtilities.Core.Overview;

namespace HomeUtilities.ViewModels;

/// <summary>One row of the bills list.</summary>
public sealed partial class BillItemViewModel : ObservableObject, ISelectableListItem
{
    [ObservableProperty]
    private bool _isSelected;

    /// <summary>The bill belongs to the contract the screen was opened for; shown with a tint, not with the selection border.</summary>
    [ObservableProperty]
    private bool _isHighlighted;

    public BillItemViewModel(
        Bill bill,
        string title,
        string supplierName,
        string color,
        BillState state,
        string currencySymbol,
        ILocalizer localizer,
        bool isHighlighted,
        Action<Guid> select,
        Action<Guid> markPaid,
        Action<Guid>? confirm = null,
        DateOnly? today = null,
        Action<Guid>? openAccount = null)
    {
        Id = bill.Id;
        ContractId = bill.ContractId;
        PeriodText = BillText.Period(bill.Period);
        Title = title;
        SupplierName = supplierName;
        Color = color;
        TotalText = BillText.Money(bill.Gross, currencySymbol);
        IsDraft = bill.IsDraft;
        Badge = IsDraft ? BillBadgeKind.Draft : BillBadge.KindOf(state, bill.DueOn, today);
        BadgeText = IsDraft
            ? (bill.Gross > 0 ? localizer["BillBadgeDraft"] : localizer["BillBadgeDraftAmount"])
            : BillBadge.TextOf(localizer, state, currencySymbol, Badge, bill.DueOn);
        IsHighlighted = isHighlighted;
        CanMarkPaid = QuickPayService.CanMarkPaid(bill, state);
        // The supplier account is at hand where something is still to be done: an open bill or a draft of a contract (T-065).
        ShowAccount = openAccount is not null && bill.ContractId is not null && (IsDraft || CanMarkPaid);
        AccountText = localizer["SupplierAccountButton"];
        MarkPaidText = localizer["BillMarkPaid"];
        ConfirmText = localizer["BillConfirm"];

        var comparison = BillComparison.Compare(bill, bill.CalculatedSnapshot, BillComparison.MeteredQuantity(bill.CalculatedSnapshot));
        if (comparison.Difference is { } difference)
        {
            DifferenceText = BillText.Difference(difference, comparison.DifferencePercent, currencySymbol);
            var tone = BillComparison.ToneOf(comparison.DifferencePercent);
            DifferenceHigher = tone == DifferenceTone.Higher;
            DifferenceLower = tone == DifferenceTone.Lower;
        }

        SelectCommand = new RelayCommand(() => select(Id));
        MarkPaidCommand = new RelayCommand(() => markPaid(Id));
        ConfirmCommand = new RelayCommand(() => (confirm ?? select)(Id));
        AccountCommand = new RelayCommand(() =>
        {
            if (ContractId is { } contractId)
            {
                openAccount?.Invoke(contractId);
            }
        });
    }

    public Guid Id { get; }

    public Guid? ContractId { get; }

    /// <summary>"10.2026" — the month the bill belongs to.</summary>
    public string PeriodText { get; }

    /// <summary>The contract's title, or the title of a one-off expense.</summary>
    public string Title { get; }

    public string SupplierName { get; }

    public bool HasSupplier => SupplierName.Length > 0;

    /// <summary>Colour of the category as <c>#RRGGBB</c>.</summary>
    public string Color { get; }

    /// <summary>"46,02 €".</summary>
    public string TotalText { get; }

    public BillBadgeKind Badge { get; }

    /// <summary>Unpaid and due within the next days: amber, with a warning icon.</summary>
    public bool IsBadgeDueSoon => Badge == BillBadgeKind.DueSoon;

    public string BadgeText { get; }

    /// <summary>A draft from a template: shown muted, with a Confirm button instead of Paid.</summary>
    public bool IsDraft { get; }

    /// <summary>Text of the Confirm button of a draft.</summary>
    public string ConfirmText { get; }

    /// <summary>Confirms the draft (or opens it when it still needs an amount).</summary>
    public IRelayCommand ConfirmCommand { get; }

    public bool IsBadgePaid => Badge is BillBadgeKind.Paid or BillBadgeKind.Prepaid;

    public bool IsBadgePartial => Badge == BillBadgeKind.PartiallyPaid;

    public bool IsBadgeOverdue => Badge == BillBadgeKind.Overdue;

    /// <summary>Overdue and partially paid bills carry a warning icon next to the status text (status is never colour alone).</summary>
    public bool ShowBadgeIcon => IsBadgePartial || IsBadgeOverdue || IsBadgeDueSoon;

    /// <summary>"+2,15 € (+3,4 %)", empty when the bill has no calculation to compare with.</summary>
    public string DifferenceText { get; } = string.Empty;

    public bool HasDifference => DifferenceText.Length > 0;

    /// <summary>More than 5 % above the calculation (red).</summary>
    public bool DifferenceHigher { get; }

    /// <summary>More than 5 % below the calculation (green).</summary>
    public bool DifferenceLower { get; }

    /// <summary>The contract the screen was opened for ("All bills" of a contract).</summary>

    public bool CanMarkPaid { get; }

    public string MarkPaidText { get; }

    /// <summary>The "Account" button (supplier account dialog).</summary>
    public bool ShowAccount { get; }

    public string AccountText { get; }

    public IRelayCommand AccountCommand { get; }

    public IRelayCommand SelectCommand { get; }

    public IRelayCommand MarkPaidCommand { get; }
}
