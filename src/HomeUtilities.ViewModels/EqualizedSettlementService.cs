using HomeUtilities.Core;
using HomeUtilities.Core.Abstractions;
using HomeUtilities.Core.Billing;
using HomeUtilities.Core.Charges;
using HomeUtilities.Core.Common;
using HomeUtilities.Core.Consumption;
using HomeUtilities.Core.Equalized;

namespace HomeUtilities.ViewModels;

/// <summary>The plans of an equalized contract and the settlement table built from them.</summary>
/// <param name="Plans">The non-deleted plans, oldest first.</param>
/// <param name="Settlement">The months since the last settlement bill with their totals.</param>
public sealed record EqualizedReport(IReadOnlyList<EqualizedPlan> Plans, EqualizedSettlementResult Settlement);

/// <summary>
/// Loads what <see cref="EqualizedSettlement"/> needs for one contract — plans, bills and the calculated charge of every month
/// since the last settlement — and returns the table. Used by the contract editor, the settlement page and the charges screen.
/// </summary>
public sealed class EqualizedSettlementService(
    IEqualizedPlanStore plans, IBillStore bills, IChargeInputLoader loader, IClock clock)
{
    /// <summary>The report of the contract for the months up to the current one.</summary>
    public Task<EqualizedReport> LoadAsync(Guid contractId, CancellationToken ct = default) => LoadAsync(contractId, null, ct);

    /// <summary>Like <see cref="LoadAsync(Guid, CancellationToken)"/>, for a caller that has read the contract's bills already.</summary>
    /// <param name="contractId">The equalized contract.</param>
    /// <param name="knownBills">What <see cref="IBillStore.ListByContractAsync"/> returned; null = read them here.</param>
    /// <param name="ct">Cancels the reads.</param>
    public async Task<EqualizedReport> LoadAsync(Guid contractId, IReadOnlyList<Bill>? knownBills, CancellationToken ct = default)
    {
        var planList = await plans.ListByContractAsync(contractId, ct);
        var billList = knownBills ?? await bills.ListByContractAsync(contractId, ct);
        var current = YearMonth.From(clock.Today);
        var (from, to) = EqualizedSettlement.Range(planList, billList, current);

        var requests = new List<(Guid, YearMonth)>();
        for (var month = from; month <= to; month = month.AddMonths(1))
        {
            requests.Add((contractId, month));
        }

        // One read for all months (T-028h) instead of one database round trip per month.
        var inputs = await loader.LoadManyAsync(requests, ct);
        var charges = new Dictionary<YearMonth, CalculatedCharge>();
        // Every month reads the same meters: their chains and sorted readings are built once for this run (T-068).
        var consumption = new ConsumptionCache();
        for (var month = from; month <= to; month = month.AddMonths(1))
        {
            if (inputs.TryGetValue((contractId, month), out var input))
            {
                charges[month] = ChargeCalculator.Calculate(input, consumption);
            }
        }

        return new EqualizedReport(planList, EqualizedSettlement.Calculate(planList, billList, charges, from, to));
    }
}
