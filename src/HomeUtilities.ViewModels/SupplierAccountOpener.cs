using HomeUtilities.Core.Abstractions;
using HomeUtilities.Core.Domain;
using HomeUtilities.ViewModels.Common;

namespace HomeUtilities.ViewModels;

/// <summary>Opens the supplier account dialog of a contract, from Charges, Bills and the bill editor (T-065).</summary>
public sealed class SupplierAccountOpener(
    IContractStore contracts,
    ISupplierStore suppliers,
    ILocalizer localizer,
    IDialogService dialogs,
    INavigationService navigation,
    ILauncherService launcher,
    IClipboardService clipboard)
{
    // One dialog at a time: a double tap must not stack two.
    private bool _open;

    /// <summary>Shows the dialog and, if the user asked for it, opens the contract afterwards. Unknown contracts do nothing.</summary>
    public async Task OpenAsync(Guid contractId)
    {
        if (_open)
        {
            return;
        }

        _open = true;
        try
        {
            if (await contracts.GetAsync(contractId) is not { } contract)
            {
                return;
            }

            var supplier = await suppliers.GetAsync(contract.SupplierId) ?? new Supplier();
            var dialog = new SupplierAccountViewModel(localizer, contract, supplier, clipboard, launcher);
            await dialogs.ShowEditorAsync(dialog);
            if (dialog.OpenContractRequested)
            {
                await navigation.GoToAsync(
                    Routes.ContractEdit,
                    new Dictionary<string, object>
                    {
                        [EditorNavigation.PropertyIdParameter] = contract.PropertyId,
                        [EditorNavigation.IdParameter] = contract.Id,
                    });
            }
        }
        finally
        {
            _open = false;
        }
    }
}
