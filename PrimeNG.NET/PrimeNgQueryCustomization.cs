namespace PrimeNG.NET;

/// <summary>
/// Pre-projection / custom field handlers for table keys that cannot be applied
/// as stock property filters after <c>Select</c> (computed labels, nested lookups, etc.).
/// Keys are matched case-insensitively against <see cref="Requests.PrimeNgTableRequest"/> filters/sort.
/// </summary>
public sealed class PrimeNgQueryCustomization<T>
{
    public Dictionary<string, Func<IQueryable<T>, string, PrimeNgMatchMode, IQueryable<T>>> StringFilters { get; }
        = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, Func<IQueryable<T>, bool, IQueryable<T>>> Sorts { get; }
        = new(StringComparer.OrdinalIgnoreCase);
}
