using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HomeUtilities.Core.Common;
using HomeUtilities.Core.Domain;
using HomeUtilities.ViewModels.Common;

namespace HomeUtilities.ViewModels;

/// <summary>
/// The "Supplier account" dialog (T-065): what is needed to sign in at the supplier's site — customer number, contract number and
/// portal login with a Copy button each, and the links of the contract and its supplier. Read only; copying and opening a link keep
/// the dialog open. No password anywhere: the app never stores one.
/// </summary>
public sealed partial class SupplierAccountViewModel : EditorDialogViewModel
{
    /// <summary>How long a Copy button says "Copied".</summary>
    public static readonly TimeSpan CopiedDuration = TimeSpan.FromSeconds(2);

    /// <summary>The order of the links (the portal first, the general website near the end).</summary>
    private static readonly LinkKind[] KindOrder =
        [LinkKind.CustomerPortal, LinkKind.PayOnline, LinkKind.SubmitReadings, LinkKind.Tariffs, LinkKind.Website, LinkKind.Other];

    private readonly IClipboardService _clipboard;
    private readonly ILauncherService _launcher;
    private readonly ILocalizer _localizer;
    private readonly Func<TimeSpan, Task> _delay;

    public SupplierAccountViewModel(
        ILocalizer localizer,
        Contract contract,
        Supplier supplier,
        IClipboardService clipboard,
        ILauncherService launcher,
        Func<TimeSpan, Task>? delay = null)
        : base(localizer)
    {
        ArgumentNullException.ThrowIfNull(contract);
        ArgumentNullException.ThrowIfNull(supplier);

        _localizer = localizer;
        _clipboard = clipboard;
        _launcher = launcher;
        _delay = delay ?? (time => Task.Delay(time));

        Title = localizer["SupplierAccountTitle"];
        ContractTitle = contract.Title;
        SupplierName = supplier.Name;
        CloseText = localizer["SupplierAccountClose"];
        OpenContractText = localizer["ChargeOpenContract"];
        EmptyText = localizer["SupplierAccountEmpty"];

        Fields =
        [
            .. new (string Key, string? Value)[]
                {
                    ("ContractCustomerNumber", contract.CustomerNumber),
                    ("ContractContractNumber", contract.ContractNumber),
                    ("ContractPortalLogin", contract.PortalLogin),
                }
                .Where(f => !string.IsNullOrWhiteSpace(f.Value))
                .Select(f => new AccountFieldViewModel(localizer[f.Key], f.Value!.Trim(), localizer["SupplierAccountCopy"], CopyAsync)),
        ];
        Links =
        [
            .. contract.GetEffectiveLinks(supplier)
                .OrderBy(l => Array.IndexOf(KindOrder, l.Kind))
                .Select(link => new AccountLinkViewModel(link, localizer, OpenAsync)),
        ];
    }

    /// <summary>The contract, as the Charges card names it.</summary>
    public string ContractTitle { get; }

    public string SupplierName { get; }

    public bool HasSupplier => SupplierName.Length > 0;

    /// <summary>Only the filled fields, in the order of the contract editor.</summary>
    public IReadOnlyList<AccountFieldViewModel> Fields { get; }

    public IReadOnlyList<AccountLinkViewModel> Links { get; }

    public bool HasLinks => Links.Count > 0;

    /// <summary>Nothing filled in and no links: one sentence instead.</summary>
    public bool IsEmpty => Fields.Count == 0 && Links.Count == 0;

    public string EmptyText { get; }

    public string CloseText { get; }

    public string OpenContractText { get; }

    /// <summary>The user asked for the contract editor; the opener navigates once the dialog is closed.</summary>
    public bool OpenContractRequested { get; private set; }

    /// <summary>The pending return of the last "Copied" button to "Copy" (tests await it).</summary>
    public Task PendingReset { get; private set; } = Task.CompletedTask;

    /// <summary>The dialog has nothing to save: no ✓ in the phone's top bar.</summary>
    public override bool ShowPrimary => false;

    public override ICommand PrimaryCommand => CancelCommand;

    protected override bool TryApply() => true;

    // A command of its own, not Cancel: the phone frame hides the buttons bound to Cancel, and "Close" stays on every device.
    [RelayCommand]
    private void Close() => CancelCommand.Execute(null);

    [RelayCommand]
    private void OpenContract()
    {
        OpenContractRequested = true;
        CancelCommand.Execute(null);
    }

    private Task CopyAsync(AccountFieldViewModel field) => RunSafeAsync(async () =>
    {
        await _clipboard.SetTextAsync(field.Value);
        var version = field.MarkCopied(_localizer["Copied"]);
        PendingReset = ResetAsync(field, version);
    });

    private async Task ResetAsync(AccountFieldViewModel field, int version)
    {
        await _delay(CopiedDuration);
        field.Reset(version);
    }

    /// <summary>The same check of the address as in the contract editor.</summary>
    private Task OpenAsync(AccountLinkViewModel link) => RunSafeAsync(async () =>
    {
        var uri = new Link { Url = link.Url.Trim() }.TryGetUri();
        if (uri is null)
        {
            link.ErrorText = ValidationText.For(_localizer, new ValidationError(ErrorCodes.LinkUrlInvalid, nameof(Link.Url)));
            return;
        }

        link.ErrorText = string.Empty;
        await _launcher.OpenAsync(uri);
    });
}

/// <summary>One number or login of the supplier account with its Copy button.</summary>
public sealed partial class AccountFieldViewModel : ObservableObject
{
    private readonly string _copyText;
    private int _version;

    [ObservableProperty]
    private string _buttonText;

    public AccountFieldViewModel(string label, string value, string copyText, Func<AccountFieldViewModel, Task> copy)
    {
        Label = label;
        Value = value;
        _copyText = copyText;
        _buttonText = copyText;
        ButtonDescription = $"{copyText}: {label}";
        CopyCommand = new AsyncRelayCommand(() => copy(this));
    }

    public string Label { get; }

    public string Value { get; }

    /// <summary>What a screen reader says: which field the button copies.</summary>
    public string ButtonDescription { get; }

    public IAsyncRelayCommand CopyCommand { get; }

    /// <summary>Shows <paramref name="copiedText"/> on the button; returns the number of this copy.</summary>
    internal int MarkCopied(string copiedText)
    {
        ButtonText = copiedText;
        return ++_version;
    }

    /// <summary>Back to "Copy", unless the field was copied again meanwhile.</summary>
    internal void Reset(int version)
    {
        if (version == _version)
        {
            ButtonText = _copyText;
        }
    }
}

/// <summary>One link of the dialog: its title (or kind) and the host in muted text.</summary>
public sealed partial class AccountLinkViewModel : ObservableObject
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string _errorText = string.Empty;

    public AccountLinkViewModel(Link link, ILocalizer localizer, Func<AccountLinkViewModel, Task> open)
    {
        ArgumentNullException.ThrowIfNull(link);

        Kind = link.Kind;
        Url = link.Url;
        Name = string.IsNullOrWhiteSpace(link.Title) ? EnumText.Get(localizer, link.Kind) : link.Title.Trim();
        Host = new Link { Url = link.Url.Trim() }.TryGetUri()?.Host ?? link.Url.Trim();
        OpenCommand = new AsyncRelayCommand(() => open(this));
    }

    public LinkKind Kind { get; }

    public string Url { get; }

    public string Name { get; }

    public string Host { get; }

    public bool HasError => ErrorText.Length > 0;

    public IAsyncRelayCommand OpenCommand { get; }
}
