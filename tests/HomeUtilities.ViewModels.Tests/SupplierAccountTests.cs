using HomeUtilities.Core.Billing;
using HomeUtilities.Core.Common;
using HomeUtilities.Core.Domain;
using HomeUtilities.ViewModels.Common;

namespace HomeUtilities.ViewModels.Tests;

/// <summary>The supplier account dialog (T-065) and the places it opens from.</summary>
public class SupplierAccountTests
{
    private static readonly DateOnly Today = new(2026, 10, 27);

    private readonly BillTestKit _kit = new(Today);

    private static Link NewLink(LinkKind kind, string url, string? title = null, int order = 0) =>
        new() { Kind = kind, Url = url, Title = title, SortOrder = order };

    private SupplierAccountViewModel Dialog(Contract contract, Supplier? supplier = null, Func<TimeSpan, Task>? delay = null) =>
        new(_kit.Kit.Localizer, contract, supplier ?? new Supplier { Name = "Water utility Ltd" }, _kit.Kit.Clipboard, _kit.Kit.Launcher, delay);

    private Bill AddBill(Contract? contract, decimal gross, bool draft = false)
    {
        var bill = new Bill
        {
            ContractId = contract?.Id,
            PropertyId = _kit.Kit.Property.Id,
            SupplierId = contract?.SupplierId,
            CategoryId = _kit.Kit.CategoryIdFor(ServiceKind.ColdWater),
            Title = contract is null ? "Plumber" : null,
            Period = YearMonth.From(Today),
            Kind = BillKind.Regular,
            Gross = gross,
            IsDraft = draft,
        };
        _kit.Bills.All.Add(bill);
        return bill;
    }

    [Fact]
    public void Only_filled_fields_are_shown_in_the_order_of_the_contract_editor()
    {
        var contract = new Contract { Title = "Water", CustomerNumber = " C-100 ", ContractNumber = " ", PortalLogin = "tenant@example.com" };

        var dialog = Dialog(contract);

        Assert.Equal(["ContractCustomerNumber [en]", "ContractPortalLogin [en]"], dialog.Fields.Select(f => f.Label));
        Assert.Equal(["C-100", "tenant@example.com"], dialog.Fields.Select(f => f.Value));
        Assert.Equal("Water", dialog.ContractTitle);
        Assert.Equal("Water utility Ltd", dialog.SupplierName);
        Assert.False(dialog.IsEmpty);
    }

    [Fact]
    public void Links_are_ordered_by_kind_and_the_contract_wins_over_the_supplier()
    {
        var contract = new Contract
        {
            Links =
            [
                NewLink(LinkKind.Other, "https://news.example.com", "News"),
                NewLink(LinkKind.CustomerPortal, "https://own.example.com/account", order: 1),
            ],
        };
        var supplier = new Supplier
        {
            Links =
            [
                NewLink(LinkKind.Website, "https://www.example.com", order: 0),
                NewLink(LinkKind.CustomerPortal, "https://portal.example.com", order: 1),
                NewLink(LinkKind.PayOnline, "https://pay.example.com", order: 2),
                NewLink(LinkKind.SubmitReadings, "https://portal.example.com/readings", order: 3),
                NewLink(LinkKind.Tariffs, "https://www.example.com/tariffs", order: 4),
                NewLink(LinkKind.Other, "https://faq.example.com", "Questions", order: 5),
            ],
        };

        var links = Dialog(contract, supplier).Links;

        Assert.Equal(
            [LinkKind.CustomerPortal, LinkKind.PayOnline, LinkKind.SubmitReadings, LinkKind.Tariffs, LinkKind.Website, LinkKind.Other, LinkKind.Other],
            links.Select(l => l.Kind));
        Assert.Equal("own.example.com", links[0].Host);
        Assert.Equal(["News", "Questions"], links.Skip(5).Select(l => l.Name));
    }

    [Fact]
    public async Task Copy_puts_exactly_the_value_on_the_clipboard_and_keeps_the_dialog_open()
    {
        var release = new TaskCompletionSource();
        var dialog = Dialog(new Contract { CustomerNumber = "C-100", ContractNumber = "C/7" }, delay: _ => release.Task);
        var closed = 0;
        dialog.CloseRequested += () => closed++;

        await dialog.Fields[0].CopyCommand.ExecuteAsync(null);
        await dialog.Fields[1].CopyCommand.ExecuteAsync(null);

        Assert.Equal(["C-100", "C/7"], _kit.Kit.Clipboard.Texts);
        Assert.Equal("Copied [en]", dialog.Fields[1].ButtonText);
        Assert.Equal(0, closed);

        release.SetResult();
        await dialog.PendingReset;
        Assert.Equal("SupplierAccountCopy [en]", dialog.Fields[1].ButtonText);
    }

    [Fact]
    public async Task Open_link_opens_the_browser_and_keeps_the_dialog_open()
    {
        var dialog = Dialog(new Contract { Links = [NewLink(LinkKind.CustomerPortal, "https://own.example.com/a")] });
        var closed = 0;
        dialog.CloseRequested += () => closed++;

        await dialog.Links[0].OpenCommand.ExecuteAsync(null);

        Assert.Equal("https://own.example.com/a", Assert.Single(_kit.Kit.Launcher.Opened).ToString());
        Assert.Equal(0, closed);
    }

    [Fact]
    public async Task A_bad_address_shows_the_message_of_the_contract_editor()
    {
        var dialog = Dialog(new Contract { Links = [NewLink(LinkKind.Website, "not an address")] });

        await dialog.Links[0].OpenCommand.ExecuteAsync(null);

        var expected = ValidationText.For(_kit.Kit.Localizer, new ValidationError(ErrorCodes.LinkUrlInvalid, nameof(Link.Url)));
        Assert.Equal(expected, dialog.Links[0].ErrorText);
        Assert.Empty(_kit.Kit.Launcher.Opened);
    }

    [Fact]
    public void An_empty_contract_says_so()
    {
        var dialog = Dialog(new Contract());

        Assert.True(dialog.IsEmpty);
        Assert.Empty(dialog.Fields);
        Assert.False(dialog.HasLinks);
        Assert.False(dialog.ShowPrimary);
    }

    [Fact]
    public void Close_is_its_own_command_and_closes()
    {
        var dialog = Dialog(new Contract());
        var closed = 0;
        dialog.CloseRequested += () => closed++;

        dialog.CloseCommand.Execute(null);

        Assert.Equal(1, closed);
        Assert.False(dialog.OpenContractRequested);
    }

    [Fact]
    public async Task Open_contract_navigates_after_the_dialog_closed()
    {
        var contract = _kit.AddWaterContract(tariff: false);
        _kit.Kit.Dialogs.EditorScript = e => ((SupplierAccountViewModel)e).OpenContractCommand.Execute(null);

        await _kit.Kit.Account.OpenAsync(contract.Id);

        var (route, parameters) = Assert.Single(_kit.Kit.Navigation.Visited);
        Assert.Equal(Routes.ContractEdit, route);
        Assert.Equal(contract.Id, parameters![EditorNavigation.IdParameter]);
        Assert.Equal(contract.PropertyId, parameters[EditorNavigation.PropertyIdParameter]);
    }

    [Fact]
    public async Task Bills_offer_the_account_on_open_bills_and_drafts_of_a_contract_only()
    {
        var contract = _kit.AddWaterContract(tariff: false);
        var open = AddBill(contract, 10m);
        var draft = AddBill(contract, 0m, draft: true);
        var paid = AddBill(contract, 5m);
        var oneOff = AddBill(null, 20m);
        await _kit.QuickPay.MarkPaidAsync(paid.Id);
        var vm = _kit.CreateBills();
        await vm.ReloadAsync();

        var rows = vm.Items.ToDictionary(i => i.Id);
        Assert.True(rows[open.Id].ShowAccount);
        Assert.True(rows[draft.Id].ShowAccount);
        Assert.False(rows[paid.Id].ShowAccount);
        Assert.False(rows[oneOff.Id].ShowAccount);

        await vm.OpenAccountAsync(contract.Id);
        Assert.IsType<SupplierAccountViewModel>(_kit.Kit.Dialogs.LastEditor);
    }

    [Fact]
    public async Task The_bill_editor_opens_the_account_without_changing_or_asking_anything()
    {
        var contract = _kit.AddWaterContract(tariff: false);
        var vm = _kit.CreateEditor();
        vm.PresetContractId = contract.Id;
        vm.PresetPropertyId = contract.PropertyId;
        await vm.LoadAsync(null);
        vm.Number = "INV-1";
        var dirty = vm.IsDirty;

        Assert.True(vm.ShowAccount);
        await vm.OpenAccountCommand.ExecuteAsync(null);

        Assert.IsType<SupplierAccountViewModel>(_kit.Kit.Dialogs.LastEditor);
        Assert.Equal("INV-1", vm.Number);
        Assert.Equal(dirty, vm.IsDirty);
        Assert.Empty(_kit.Kit.Dialogs.Confirmations);
        Assert.Equal(0, _kit.Kit.Dialogs.UnsavedAsked);
        Assert.Empty(_kit.Kit.Navigation.Visited);
    }

    [Fact]
    public async Task A_bill_without_a_contract_has_no_account_button()
    {
        var vm = _kit.CreateEditor();
        await vm.LoadAsync(null);

        vm.IsOneOff = true;

        Assert.False(vm.ShowAccount);
    }
}
