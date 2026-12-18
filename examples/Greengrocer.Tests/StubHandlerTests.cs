using System.Net;
using System.Text;
using EasyPeasy;

namespace Greengrocer.Tests;

/// <summary>
/// Unit tests without a server: a stub HttpMessageHandler records the request and returns a canned response.
/// </summary>
public sealed class StubHandlerTests
{
    private static readonly Uri BaseAddress = new("https://shop.test/");

    [Fact]
    public async Task Search_builds_the_expected_url()
    {
        var handler = new StubHandler("""{"items":[],"pageNumber":2,"pageSize":5,"totalCount":0}""");
        var catalog = EasyPeasyClient.Create<ICatalogApi>(new HttpClient(handler) { BaseAddress = BaseAddress });

        await catalog.SearchAsync(new ProductFilter { Category = "Fruit", Page = 2, PageSize = 5, SortBy = "name" });

        Assert.Equal(
            "https://shop.test/products/search?category=Fruit&page=2&pageSize=5&sort_by=name",
            handler.LastRequest!.RequestUri!.ToString());
        Assert.Equal("1", handler.LastRequest.Headers.GetValues("X-Api-Version").Single());
    }

    // The timeout is tested with a stub rather than the in-memory server: TestServer answers an aborted request
    // with a 499 response instead of letting the client's cancellation win.
    [Fact]
    public async Task Timeout_attribute_gives_up_after_one_second()
    {
        var handler = new StubHandler("\"done\"", delay: TimeSpan.FromSeconds(10));
        var shop = EasyPeasyClient.Create<IShopApi>(new HttpClient(handler) { BaseAddress = BaseAddress });

        var ex = await Assert.ThrowsAsync<TaskCanceledException>(() => shop.SlowReportAsync(seconds: 10));

        Assert.IsType<TimeoutException>(ex.InnerException);
    }

    private sealed class StubHandler(string json, TimeSpan delay = default) : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequest = request;
            await Task.Delay(delay, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json"),
            };
        }
    }
}
