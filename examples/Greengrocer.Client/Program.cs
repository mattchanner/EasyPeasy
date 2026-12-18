using System.Net;
using System.Text;
using System.Text.Json;
using EasyPeasy;
using Greengrocer;
using Greengrocer.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

// A tour of EasyPeasy against the Greengrocer minimal API.
// Start the API first:  dotnet run --project examples/Greengrocer.Api
// Then run this:        dotnet run --project examples/Greengrocer.Client [-- --Api:BaseAddress=http://localhost:5080/]

var builder = Host.CreateApplicationBuilder(args);
builder.Logging.SetMinimumLevel(LogLevel.Warning);
builder.Logging.AddFilter("Polly", LogLevel.Error); // the logging handler already shows each retry

var baseAddress = new Uri(builder.Configuration["Api:BaseAddress"] ?? "http://localhost:5080/");

builder.Services.AddTransient<ConsoleLoggingHandler>();

// The catalogue: a plain registration with a logging handler.
builder.Services.AddEasyPeasyClient<ICatalogApi>(baseAddress)
    .AddHttpMessageHandler<ConsoleLoggingHandler>();

// Orders need a bearer token. A real app would get one from MSAL, Azure.Identity or similar, which cache it.
builder.Services.AddEasyPeasyClient<IOrdersApi>(baseAddress, settings =>
        settings.BearerTokenProvider = _ => ValueTask.FromResult<string?>("sample-token"))
    .AddHttpMessageHandler<ConsoleLoggingHandler>();

// The shop API gets the standard resilience handler. The logging handler is added after it, so it runs once per
// attempt and shows the retries.
var shopClient = builder.Services.AddEasyPeasyClient<IShopApi>(baseAddress);
shopClient.AddStandardResilienceHandler(options => options.Retry.Delay = TimeSpan.FromMilliseconds(200));
shopClient.AddHttpMessageHandler<ConsoleLoggingHandler>();

using var host = builder.Build();
var catalog = host.Services.GetRequiredService<ICatalogApi>();
var orders = host.Services.GetRequiredService<IOrdersApi>();
var shop = host.Services.GetRequiredService<IShopApi>();

Console.WriteLine($"EasyPeasy tour against {baseAddress}");

try
{
    await RunAsync();
}
catch (HttpRequestException ex) when (ex.StatusCode is null)
{
    Console.Error.WriteLine();
    Console.Error.WriteLine($"Couldn't reach {baseAddress}: {ex.Message}");
    Console.Error.WriteLine("Start the API first: dotnet run --project examples/Greengrocer.Api");
    return 1;
}

Console.WriteLine();
Console.WriteLine("Tour complete.");
return 0;

async Task RunAsync()
{
    Tour.Step("Read one product: a path parameter");
    var peas = await catalog.GetAsync(1);
    Tour.Show($"{peas.Name}, {peas.Category}, £{peas.Price}");

    Tour.Step("Find products: query parameters, with an array repeating the key");
    foreach (var product in await catalog.FindAsync(tags: ["green", "fresh"]))
    {
        Tour.Show($"{product.Name} [{string.Join(", ", product.Tags)}]");
    }

    Tour.Step("Search with a query object: each property becomes a query parameter");
    var page = await catalog.SearchAsync(new ProductFilter { Category = "Vegetables", MaxPrice = 2.00m, SortBy = "-price" });
    Tour.Show($"{page.TotalCount} match, page {page.PageNumber}:");
    foreach (var product in page.Items)
    {
        Tour.Show($"  {product.Name} £{product.Price}");
    }

    Tour.Step("Create a product: a JSON body, and the Location header from ApiResponse<T>");
    var created = await catalog.CreateAsync(new NewProduct("Marrowfat peas", "Vegetables", 0.65m, ["dried"]));
    Tour.Show($"{(int)created.StatusCode} {created.StatusCode}, created at {created.Headers.Location}");
    var marrowfat = created.Content!;

    Tour.Step("Validation errors: ApiResponse<T>.Error holds the problem details body");
    var invalid = await catalog.CreateAsync(new NewProduct("", "Vegetables", -1m));
    Tour.Show($"{(int)invalid.StatusCode} {invalid.StatusCode}");
    if (invalid.Error is { HasContent: true } apiException)
    {
        var problem = JsonSerializer.Deserialize<JsonElement>(apiException.Content!);
        foreach (var error in problem.GetProperty("errors").EnumerateObject())
        {
            Tour.Show($"{error.Name}: {error.Value[0]}");
        }
    }

    Tour.Step("HEAD: read the ETag without downloading the product");
    var check = await catalog.CheckAsync(marrowfat.Id);
    var etag = check.Headers.ETag!.Tag;
    Tour.Show($"ETag {etag}");

    Tour.Step("Update with If-Match: a header parameter for optimistic concurrency");
    var renamed = await catalog.UpdateAsync(marrowfat.Id, new NewProduct("Mushy peas", "Vegetables", 0.70m, ["dried"]), etag);
    Tour.Show($"Now called {renamed.Name}");

    Tour.Step("Update again with the old ETag: 412 Precondition Failed becomes ApiException");
    try
    {
        await catalog.UpdateAsync(marrowfat.Id, new NewProduct("Pease pudding", "Vegetables", 0.70m), etag);
    }
    catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.PreconditionFailed)
    {
        Tour.Show($"{(int)ex.StatusCode}: {JsonSerializer.Deserialize<JsonElement>(ex.Content!).GetProperty("detail")}");
    }

    Tour.Step("Change the price: a form field, and a ValueTask result");
    var cheaper = await catalog.SetPriceAsync(marrowfat.Id, 0.55m);
    Tour.Show($"{cheaper.Name} now £{cheaper.Price}");

    Tour.Step("Upload a photo: a FilePart makes the request multipart/form-data");
    using (var photo = new MemoryStream(Encoding.UTF8.GetBytes("<svg xmlns='http://www.w3.org/2000/svg'><circle r='8' fill='green'/></svg>")))
    {
        var info = await catalog.UploadPhotoAsync(marrowfat.Id, new FilePart(photo, "peas.svg"), caption: "A single pea");
        Tour.Show($"Stored {info.FileName} ({info.ContentType}, {info.Length} bytes), caption \"{info.Caption}\"");
    }

    Tour.Step("Download the photo: Task<Stream> returns the body unread");
    await using (var download = await catalog.DownloadPhotoAsync(marrowfat.Id))
    using (var reader = new StreamReader(download))
    {
        Tour.Show($"Read {(await reader.ReadToEndAsync()).Length} characters");
    }

    Tour.Step("Delete it, then look for it: ApiResponse<T> reports the 404 without throwing");
    await catalog.DeleteAsync(marrowfat.Id);
    var gone = await catalog.TryGetAsync(marrowfat.Id);
    Tour.Show($"IsSuccessStatusCode = {gone.IsSuccessStatusCode}, StatusCode = {gone.StatusCode}");

    Tour.Step("Stream the catalogue: IAsyncEnumerable<T> yields items as they arrive");
    var started = DateTime.UtcNow;
    await foreach (var product in catalog.ExportAsync())
    {
        Tour.Show($"+{(DateTime.UtcNow - started).TotalMilliseconds,5:0} ms  {product.Name}");
        if (product.Category == "Herbs")
        {
            Tour.Show("Found a herb, stopping early: breaking out of the loop ends the download.");
            break;
        }
    }

    Tour.Step("Place an order: BearerTokenProvider adds the Authorization header");
    var order = await orders.PlaceAsync(new NewOrder(ProductId: 1, Quantity: 3));
    Tour.Show($"Order {order.Id}: {order.Quantity} x product {order.ProductId}");

    Tour.Step("Read a text/plain response as an int");
    Tour.Show($"{await shop.ProductCountAsync()} products in the catalogue");

    Tour.Step("A [Timeout(1)] method against a 3 second report");
    try
    {
        await shop.SlowReportAsync(seconds: 3);
    }
    catch (TaskCanceledException ex) when (ex.InnerException is TimeoutException)
    {
        Tour.Show($"Timed out: {ex.Message}");
    }

    Tour.Step("A flaky endpoint: the resilience handler retries the 503s");
    Tour.Show(await shop.FlakyAsync(Guid.NewGuid().ToString("N")));

    Tour.Step("Headers: the fixed [Header] on the interface, and a [HeaderParam]");
    var headers = await shop.EchoHeadersAsync(correlationId: "tour-42");
    foreach (var (name, value) in headers)
    {
        Tour.Show($"{name}: {value}");
    }
}
