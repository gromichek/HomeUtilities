using HomeUtilities.Core.Domain;

namespace HomeUtilities.Core.Consumption;

/// <summary>
/// The meter chains and their readings in order, built once for many calculations over the <em>same</em> meter objects (the months
/// of a settlement). It holds no results. It must not outlive the calculation run it was created for, and the meters and their
/// readings must not change while it is used.
/// </summary>
public sealed class ConsumptionCache
{
    private readonly Dictionary<Guid, MeterChain> _chains = [];

    internal Dictionary<(MeterChain Chain, RegisterKind Kind), List<LocatedReading>> Readings { get; } = new(new KeyByChainInstance());

    /// <summary>Like <see cref="MeterChain.Build"/>, once per meter.</summary>
    public MeterChain Chain(IEnumerable<Meter> meters, Guid anyMeterId)
    {
        if (!_chains.TryGetValue(anyMeterId, out var chain))
        {
            _chains[anyMeterId] = chain = MeterChain.Build(meters, anyMeterId);
        }

        return chain;
    }

    // A record compares by value, which would walk the meters: the chains here are compared by instance.
    private sealed class KeyByChainInstance : IEqualityComparer<(MeterChain Chain, RegisterKind Kind)>
    {
        public bool Equals((MeterChain Chain, RegisterKind Kind) x, (MeterChain Chain, RegisterKind Kind) y) =>
            ReferenceEquals(x.Chain, y.Chain) && x.Kind == y.Kind;

        public int GetHashCode((MeterChain Chain, RegisterKind Kind) obj) =>
            HashCode.Combine(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj.Chain), obj.Kind);
    }
}

/// <summary>A reading and the position of its meter in the chain.</summary>
internal readonly record struct LocatedReading(MeterReading Reading, int MeterIndex);
