using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PrimeNG.NET.Extensions;
using PrimeNG.NET.Requests;
using PrimeNG.NET.Responses;

namespace PrimeNG.NET.Processing;

public static class PrimeNgTableProcessor
{
    /// <param name="naturalStringSort">
    /// When true, string sort fields use numeric-prefix order on SQL Server and PostgreSQL (Npgsql).
    /// Default is portable lexical <c>OrderBy</c>.
    /// </param>
    public static Task<PrimeNgTableResponse<T>> ProcessAsync<T>(
        IQueryable<T> query,
        PrimeNgTableRequest request,
        ILogger? logger = null,
        bool naturalStringSort = false) =>
        ProcessAsync(query, request, customization: null, logger, naturalStringSort);

    /// <summary>
    /// Applies optional custom string filters/sorts (keys are stripped from a cloned request),
    /// then stock PrimeNG filter/sort/page on the remaining request.
    /// </summary>
    public static async Task<PrimeNgTableResponse<T>> ProcessAsync<T>(
        IQueryable<T> query,
        PrimeNgTableRequest request,
        PrimeNgQueryCustomization<T>? customization,
        ILogger? logger = null,
        bool naturalStringSort = false)
    {
        var table = request;
        if (customization is not null)
        {
            table = CloneRequest(request);
            query = ApplyCustomization(query, table, customization);
        }

        var filteredQuery = query.ApplyPrimeNgFiltering(table, logger);

        var total = await filteredQuery.CountAsync();

        var sortedQuery = filteredQuery.ApplyPrimeNgSorting(table, logger, naturalStringSort);

        var pagedQuery = sortedQuery.ApplyPrimeNgPaging(table);

        var data = await pagedQuery.ToListAsync();

        return new PrimeNgTableResponse<T>
        {
            Data = data,
            TotalRecords = total
        };
    }

    /// <summary>
    /// Applies custom filters/sorts on the entity query, projects to <typeparamref name="TDto"/>,
    /// then stock PrimeNG filter/sort/page on the projected query.
    /// </summary>
    public static async Task<PrimeNgTableResponse<TDto>> ProcessAsync<TEntity, TDto>(
        IQueryable<TEntity> query,
        PrimeNgTableRequest request,
        Expression<Func<TEntity, TDto>> projection,
        PrimeNgQueryCustomization<TEntity>? customization = null,
        ILogger? logger = null,
        bool naturalStringSort = false)
    {
        var table = CloneRequest(request);
        if (customization is not null)
            query = ApplyCustomization(query, table, customization);

        return await ProcessAsync(query.Select(projection), table, customization: null, logger, naturalStringSort);
    }

    internal static PrimeNgTableRequest CloneRequest(PrimeNgTableRequest source) => new()
    {
        First = source.First,
        Rows = source.Rows,
        SortField = source.SortField,
        SortOrder = source.SortOrder,
        Filters = source.Filters is null
            ? null
            : source.Filters.ToDictionary(
                kv => kv.Key,
                kv => new PrimeNgFilter
                {
                    Value = kv.Value.Value,
                    MatchMode = kv.Value.MatchMode,
                },
                StringComparer.OrdinalIgnoreCase),
    };

    internal static IQueryable<T> ApplyCustomization<T>(
        IQueryable<T> query,
        PrimeNgTableRequest request,
        PrimeNgQueryCustomization<T> customization)
    {
        if (request.Filters is not null && customization.StringFilters.Count > 0)
        {
            foreach (var key in request.Filters.Keys.ToList())
            {
                if (!customization.StringFilters.TryGetValue(key, out var binder))
                    continue;

                var filter = request.Filters[key];
                request.Filters.Remove(key);

                var raw = filter.Value?.Trim();
                if (string.IsNullOrEmpty(raw))
                    continue;

                if (!Enum.TryParse<PrimeNgMatchMode>(filter.MatchMode, ignoreCase: true, out var mode))
                    continue;

                query = binder(query, raw.ToLowerInvariant(), mode);
            }
        }

        if (!string.IsNullOrEmpty(request.SortField) &&
            customization.Sorts.TryGetValue(request.SortField, out var sortBinder))
        {
            var ascending = request.SortOrder != -1;
            request.SortField = null;
            request.SortOrder = null;
            query = sortBinder(query, ascending);
        }

        return query;
    }
}
