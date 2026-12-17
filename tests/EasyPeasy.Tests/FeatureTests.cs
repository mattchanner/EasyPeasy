using System.Net;
using EasyPeasy.Handlers;
using EasyPeasy.Tests.Apis;
using EasyPeasy.Tests.Infrastructure;

namespace EasyPeasy.Tests;

public class QueryObjectTests
{
    private readonly StubHttpHandler handler = StubHttpHandler.Text(string.Empty);

    private IQueryObjectApi Api => EasyPeasyClient.Create<IQueryObjectApi>(handler.CreateClient());

    [Fact]
    public async Task Public_readable_properties_become_camel_cased_query_parameters()
    {
        await Api.SearchAsync(new SearchFilter { Name = "Ann", PageSize = 20, Tags = ["a", "b"], SortBy = "name" }, q: "x");

        Assert.Equal(
            "https://api.test/search?name=Ann&pageSize=20&tags=a&tags=b&sort_by=name&urlValue=x&q=x",
            handler.LastRequest.Uri.AbsoluteUri);
    }

    [Fact]
    public async Task Null_properties_and_null_objects_are_left_out()
    {
        await Api.SearchAsync(new SearchFilter { URLValue = null! });
        Assert.Equal("https://api.test/search?pageSize=0", handler.LastRequest.Uri.AbsoluteUri);

        await Api.SearchAsync(null);
        Assert.Equal("https://api.test/search", handler.LastRequest.Uri.AbsoluteUri);
    }

    [Fact]
    public async Task Inherited_properties_are_included()
    {
        await Api.DerivedAsync(new DerivedFilter { Archived = true, PageSize = 1 });

        Assert.Equal("https://api.test/search?archived=true&pageSize=1&urlValue=x", handler.LastRequest.Uri.AbsoluteUri);
    }

    [Fact]
    public async Task Structs_and_nullable_structs_are_supported()
    {
        await Api.PageAsync(new Paging(2, 50));
        Assert.Equal("https://api.test/page?page=2&size=50", handler.LastRequest.Uri.AbsoluteUri);

        await Api.OptionalPageAsync(null);
        Assert.Equal("https://api.test/page", handler.LastRequest.Uri.AbsoluteUri);
    }
}

public class TimeoutTests
{
    private static ITimeoutApi CreateApi(TimeSpan delay) =>
        EasyPeasyClient.Create<ITimeoutApi>(new HttpClient(new DelayingHandler(delay)) { BaseAddress = new Uri("https://api.test/") });

    [Fact]
    public async Task An_elapsed_method_timeout_throws_like_HttpClient_Timeout()
    {
        var api = CreateApi(TimeSpan.FromSeconds(10));

        var exception = await Assert.ThrowsAsync<TaskCanceledException>(() => api.SlowAsync());
        Assert.IsType<TimeoutException>(exception.InnerException);

        await Assert.ThrowsAsync<TaskCanceledException>(() => api.SlowResultAsync());
        await Assert.ThrowsAsync<TaskCanceledException>(() => api.SlowApiResponseAsync());
        await Assert.ThrowsAsync<TaskCanceledException>(async () =>
        {
            await foreach (var _ in api.SlowStreamAsync())
            {
            }
        });
    }

    [Fact]
    public async Task Caller_cancellation_is_not_reported_as_a_timeout()
    {
        var api = CreateApi(TimeSpan.FromSeconds(10));
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        var exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => api.SlowAsync(cancellation.Token));
        Assert.IsNotType<TimeoutException>(exception.InnerException);
    }

    [Fact]
    public async Task Calls_that_finish_in_time_succeed()
    {
        var api = CreateApi(TimeSpan.Zero);

        Assert.Equal("ok", await api.InterfaceTimeoutAsync());
    }

    private sealed class DelayingHandler(TimeSpan delay) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Task.Delay(delay, cancellationToken);
            return StubHttpHandler.Respond(HttpStatusCode.OK, "\"ok\"", "application/json");
        }
    }
}

public class BearerTokenTests
{
    private readonly StubHttpHandler handler = StubHttpHandler.Text(string.Empty);

    private IAuthApi CreateApi(Func<CancellationToken, ValueTask<string?>> provider) =>
        EasyPeasyClient.Create<IAuthApi>(handler.CreateClient(), new EasyPeasySettings { BearerTokenProvider = provider });

    [Fact]
    public async Task The_token_is_sent_as_a_bearer_authorization_header()
    {
        int calls = 0;
        var api = CreateApi(_ => ValueTask.FromResult<string?>("token-" + ++calls));

        await api.MeAsync();
        Assert.Equal("Bearer token-1", handler.LastRequest.Header("Authorization"));

        await api.MeAsync();
        Assert.Equal("Bearer token-2", handler.LastRequest.Header("Authorization"));
    }

    [Fact]
    public async Task An_explicit_authorization_header_wins()
    {
        var api = CreateApi(_ => throw new InvalidOperationException("The provider should not be called."));

        await api.ExplicitAsync("Basic abc");

        Assert.Equal("Basic abc", handler.LastRequest.Header("Authorization"));
    }

    [Fact]
    public async Task No_header_is_sent_without_a_token()
    {
        var api = CreateApi(_ => ValueTask.FromResult<string?>(null));

        await api.MeAsync();

        Assert.Null(handler.LastRequest.Header("Authorization"));
    }
}

public class SettingsTests
{
    [Fact]
    public void Default_json_options_are_shared_and_read_only()
    {
        var first = (JsonMediaTypeHandler)GetJsonHandler(new EasyPeasySettings());
        var second = (JsonMediaTypeHandler)GetJsonHandler(new EasyPeasySettings());

        Assert.Same(first.Options, second.Options);
        Assert.True(first.Options.IsReadOnly);
    }

    [Fact]
    public async Task A_query_string_in_the_base_address_is_kept()
    {
        var handler = new StubHttpHandler();
        var api = EasyPeasyClient.Create<IQueryObjectApi>(handler.CreateClient("https://api.test/v1/?api-key=k%20y"));

        await api.SearchAsync(null, q: "x");
        Assert.Equal("https://api.test/v1/search?api-key=k%20y&q=x", handler.LastRequest.Uri.AbsoluteUri);

        await api.SearchAsync(null);
        Assert.Equal("https://api.test/v1/search?api-key=k%20y", handler.LastRequest.Uri.AbsoluteUri);
    }

    private static IMediaTypeHandler GetJsonHandler(EasyPeasySettings settings) =>
        settings.MediaTypeHandlers.TryGetHandler(MediaType.ApplicationJson, out var handler) ? handler : throw new InvalidOperationException();
}
