using EasyPeasy.Attributes;

namespace Greengrocer;

public sealed record Product(int Id, string Name, string Category, decimal Price, string[] Tags);

public sealed record NewProduct(string Name, string Category, decimal Price, string[]? Tags = null);

public sealed record Page<T>(IReadOnlyList<T> Items, int PageNumber, int PageSize, int TotalCount);

public sealed record PhotoInfo(string FileName, string ContentType, long Length, string? Caption);

public sealed record Order(int Id, int ProductId, int Quantity, string PlacedBy);

public sealed record NewOrder(int ProductId, int Quantity);

/// <summary>Search filters, sent as query parameters by [QueryObject].</summary>
public sealed class ProductFilter
{
    public string? Category { get; init; }

    public decimal? MinPrice { get; init; }

    public decimal? MaxPrice { get; init; }

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 10;

    // The API spells this one differently, so name it explicitly.
    [QueryParam("sort_by")]
    public string? SortBy { get; init; }
}
