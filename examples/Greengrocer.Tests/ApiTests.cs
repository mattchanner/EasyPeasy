using System.Net;
using System.Text;
using EasyPeasy;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Greengrocer.Tests;

/// <summary>
/// Integration tests: WebApplicationFactory hosts the API in memory, and its HttpClient is handed to EasyPeasy.
/// Each test gets a fresh factory, so the in-memory store starts from the seed data.
/// </summary>
public sealed class ApiTests : IDisposable
{
    private readonly WebApplicationFactory<Program> factory = new();

    public void Dispose() => factory.Dispose();

    private T Client<T>(EasyPeasySettings? settings = null)
        where T : class =>
        EasyPeasyClient.Create<T>(factory.CreateClient(), settings ?? new EasyPeasySettings());

    [Fact]
    public async Task Get_returns_the_product()
    {
        var product = await Client<ICatalogApi>().GetAsync(1);

        Assert.Equal("Garden peas", product.Name);
    }

    [Fact]
    public async Task Get_of_a_missing_product_throws_ApiException_with_the_problem_details()
    {
        var ex = await Assert.ThrowsAsync<ApiException>(() => Client<ICatalogApi>().GetAsync(999));

        Assert.Equal(HttpStatusCode.NotFound, ex.StatusCode);
        Assert.Contains("There is no product 999", ex.Content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TryGet_reports_a_missing_product_without_throwing()
    {
        var response = await Client<ICatalogApi>().TryGetAsync(999);

        Assert.False(response.IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Null(response.Content);
    }

    [Fact]
    public async Task Head_returns_the_etag()
    {
        var response = await Client<ICatalogApi>().CheckAsync(1);

        Assert.Equal("\"v1\"", response.Headers.ETag?.Tag);
    }

    [Fact]
    public async Task Find_sends_each_tag_as_a_repeated_query_parameter()
    {
        var products = await Client<ICatalogApi>().FindAsync(tags: ["green", "fresh"]);

        Assert.Equal(["Sugar snap peas", "Mint", "Pea shoots"], products.Select(p => p.Name));
    }

    [Fact]
    public async Task Search_sends_the_query_object_properties()
    {
        var page = await Client<ICatalogApi>().SearchAsync(
            new ProductFilter { Category = "Vegetables", MaxPrice = 2.00m, SortBy = "-price" });

        Assert.Equal(2, page.TotalCount);
        Assert.Equal(["Garden peas", "Chantenay carrots"], page.Items.Select(p => p.Name));
    }

    [Fact]
    public async Task Create_returns_the_location_header()
    {
        var response = await Client<ICatalogApi>().CreateAsync(new NewProduct("Marrowfat peas", "Vegetables", 0.65m));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal($"/products/{response.Content!.Id}", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Create_with_invalid_data_carries_the_validation_errors()
    {
        var response = await Client<ICatalogApi>().CreateAsync(new NewProduct("", "Vegetables", -1m));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("A product needs a name.", response.Error!.Content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Update_with_a_stale_etag_is_rejected()
    {
        var catalog = Client<ICatalogApi>();
        var etag = (await catalog.CheckAsync(1)).Headers.ETag!.Tag;
        await catalog.UpdateAsync(1, new NewProduct("Petits pois", "Vegetables", 1.40m), etag);

        var ex = await Assert.ThrowsAsync<ApiException>(
            () => catalog.UpdateAsync(1, new NewProduct("Mangetout", "Vegetables", 1.40m), etag));

        Assert.Equal(HttpStatusCode.PreconditionFailed, ex.StatusCode);
    }

    [Fact]
    public async Task SetPrice_sends_a_form_field()
    {
        var product = await Client<ICatalogApi>().SetPriceAsync(1, 0.99m);

        Assert.Equal(0.99m, product.Price);
    }

    [Fact]
    public async Task Photos_upload_as_multipart_and_download_as_a_stream()
    {
        var catalog = Client<ICatalogApi>();
        using var upload = new MemoryStream(Encoding.UTF8.GetBytes("pea picture"));

        var info = await catalog.UploadPhotoAsync(1, new FilePart(upload, "pea.png", "image/png"), caption: "A pea");
        using var download = await catalog.DownloadPhotoAsync(1);
        using var reader = new StreamReader(download);

        Assert.Equal(new PhotoInfo("pea.png", "image/png", 11, "A pea"), info);
        Assert.Equal("pea picture", await reader.ReadToEndAsync());
    }

    [Fact]
    public async Task Delete_removes_the_product()
    {
        var catalog = Client<ICatalogApi>();

        await catalog.DeleteAsync(2);

        Assert.Equal(HttpStatusCode.NotFound, (await catalog.TryGetAsync(2)).StatusCode);
    }

    [Fact]
    public async Task Export_streams_every_product()
    {
        var names = new List<string>();
        await foreach (var product in Client<ICatalogApi>().ExportAsync())
        {
            names.Add(product.Name);
        }

        Assert.Equal(8, names.Count);
    }

    [Fact]
    public async Task Orders_need_the_bearer_token()
    {
        var anonymous = await Assert.ThrowsAsync<ApiException>(() => Client<IOrdersApi>().ListAsync());
        var orders = Client<IOrdersApi>(new EasyPeasySettings
        {
            BearerTokenProvider = _ => ValueTask.FromResult<string?>("sample-token"),
        });

        var order = await orders.PlaceAsync(new NewOrder(1, 3));

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal([order], await orders.ListAsync());
    }

    [Fact]
    public async Task Product_count_is_read_from_text()
    {
        Assert.Equal(8, await Client<IShopApi>().ProductCountAsync());
    }

    [Fact]
    public async Task Flaky_fails_twice_then_succeeds()
    {
        var shop = Client<IShopApi>();

        await Assert.ThrowsAsync<ApiException>(() => shop.FlakyAsync("a"));
        await Assert.ThrowsAsync<ApiException>(() => shop.FlakyAsync("a"));

        Assert.Equal("Succeeded on attempt 3", await shop.FlakyAsync("a"));
    }

    [Fact]
    public async Task Fixed_and_parameter_headers_are_sent()
    {
        var headers = await Client<IShopApi>().EchoHeadersAsync(correlationId: "abc");

        Assert.Equal("abc", headers["X-Correlation-Id"]);
    }
}
