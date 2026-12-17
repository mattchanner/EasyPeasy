using EasyPeasy.Attributes;

namespace EasyPeasy.Tests.Apis;

public class SearchFilter
{
    public string? Name { get; set; }

    public int PageSize { get; set; }

    public string[]? Tags { get; set; }

    [QueryParam("sort_by")]
    public string? SortBy { get; set; }

    public string URLValue { get; set; } = "x";

    public string WriteOnly { set => Hidden = value; }

    internal string? Hidden { get; set; }

    public static string? Ignored { get; set; }
}

public sealed class DerivedFilter : SearchFilter
{
    public bool Archived { get; set; }
}

public readonly record struct Paging(int Page, int Size);

public interface IQueryObjectApi
{
    [GET("/search")]
    Task SearchAsync([QueryObject] SearchFilter? filter, [QueryParam] string? q = null);

    [GET("/search")]
    Task DerivedAsync([QueryObject] DerivedFilter filter);

    [GET("/page")]
    Task PageAsync([QueryObject] Paging paging);

    [GET("/page")]
    Task OptionalPageAsync([QueryObject] Paging? paging);
}

[Timeout(5)]
public interface ITimeoutApi
{
    [GET("/slow"), Timeout(0.05)]
    Task SlowAsync(CancellationToken cancellationToken = default);

    [GET("/slow"), Timeout(0.05)]
    Task<string> SlowResultAsync();

    [GET("/slow"), Timeout(0.05)]
    Task<ApiResponse<string>> SlowApiResponseAsync();

    [GET("/slow"), Timeout(0.05)]
    IAsyncEnumerable<int> SlowStreamAsync();

    [GET("/fast")]
    Task<string> InterfaceTimeoutAsync();
}

public interface IAuthApi
{
    [GET("/me")]
    Task MeAsync();

    [GET("/me")]
    Task ExplicitAsync([HeaderParam("Authorization")] string authorization);
}
