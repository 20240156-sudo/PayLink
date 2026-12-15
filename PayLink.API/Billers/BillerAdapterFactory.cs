namespace PayLink.API.Billers;

public sealed class UnknownBillerException : Exception
{
    public UnknownBillerException(string billerCode) : base($"No adapter registered for biller '{billerCode}'") { }
}

// Factory: gives Payment Processing the right adapter for a biller code.
// Adding a biller = a new adapter + module + config. This class never changes (hard case 8).
public sealed class BillerAdapterFactory
{
    private readonly Dictionary<string, IBillerAdapter> _adapters;

    public BillerAdapterFactory(IEnumerable<IBillerAdapter> adapters)
    {
        _adapters = adapters.ToDictionary(a => a.BillerCode, StringComparer.OrdinalIgnoreCase);
    }

    public IBillerAdapter For(string billerCode) =>
        _adapters.TryGetValue(billerCode, out var adapter) ? adapter : throw new UnknownBillerException(billerCode);
}
