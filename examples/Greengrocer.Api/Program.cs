using System.Runtime.CompilerServices;
using Greengrocer;
using Greengrocer.Api;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<Store>();
builder.Services.AddProblemDetails();

var app = builder.Build();
app.UseStatusCodePages();

app.MapGet("/", () => "Greengrocer sample API. Run the Greengrocer.Client project to call it.");

// ---------------------------------------------------------------------------------------------------
// Products
// ---------------------------------------------------------------------------------------------------
var products = app.MapGroup("/products");

products.MapGet("/{id:int}", Results<Ok<Product>, ProblemHttpResult> (int id, Store store, HttpContext http) =>
{
    if (!store.TryGet(id, out var product, out var etag))
    {
        return NotFound(id);
    }

    http.Response.Headers.ETag = etag;
    return TypedResults.Ok(product);
});

products.MapMethods("/{id:int}", [HttpMethods.Head], IResult (int id, Store store, HttpContext http) =>
{
    if (!store.TryGet(id, out _, out var etag))
    {
        return TypedResults.NotFound();
    }

    http.Response.Headers.ETag = etag;
    return TypedResults.Ok();
});

products.MapGet("/", (Store store, string? name, [FromQuery(Name = "tag")] string[]? tags) =>
    store.All
        .Where(p => name is null || p.Name.Contains(name, StringComparison.OrdinalIgnoreCase))
        .Where(p => tags is null || tags.Length == 0 || tags.All(t => p.Tags.Contains(t, StringComparer.OrdinalIgnoreCase)))
        .ToList());

products.MapGet("/search", (Store store, [AsParameters] SearchQuery query) =>
{
    var matches = store.All
        .Where(p => query.Category is null || p.Category.Equals(query.Category, StringComparison.OrdinalIgnoreCase))
        .Where(p => query.MinPrice is null || p.Price >= query.MinPrice)
        .Where(p => query.MaxPrice is null || p.Price <= query.MaxPrice);

    matches = query.SortBy switch
    {
        "price" => matches.OrderBy(p => p.Price),
        "-price" => matches.OrderByDescending(p => p.Price),
        "name" => matches.OrderBy(p => p.Name, StringComparer.Ordinal),
        _ => matches,
    };

    var all = matches.ToList();
    int page = Math.Max(query.Page ?? 1, 1);
    int size = Math.Clamp(query.PageSize ?? 10, 1, 100);
    return new Page<Product>(all.Skip((page - 1) * size).Take(size).ToList(), page, size, all.Count);
});

products.MapPost("/", Results<Created<Product>, ValidationProblem> (NewProduct product, Store store) =>
{
    var errors = new Dictionary<string, string[]>();
    if (string.IsNullOrWhiteSpace(product.Name))
    {
        errors["name"] = ["A product needs a name."];
    }

    if (product.Price <= 0)
    {
        errors["price"] = ["The price must be greater than zero."];
    }

    if (errors.Count > 0)
    {
        return TypedResults.ValidationProblem(errors);
    }

    var created = store.Add(product);
    return TypedResults.Created($"/products/{created.Id}", created);
});

products.MapPut("/{id:int}", IResult (int id, NewProduct product, [FromHeader(Name = "If-Match")] string? ifMatch, Store store, HttpContext http) =>
{
    if (ifMatch is null)
    {
        return TypedResults.Problem("Send the product's ETag in an If-Match header.", statusCode: StatusCodes.Status428PreconditionRequired);
    }

    var result = store.Update(id, p => p with { Name = product.Name, Category = product.Category, Price = product.Price, Tags = product.Tags ?? [] }, ifMatch);
    switch (result.Status)
    {
        case UpdateStatus.NotFound:
            return NotFound(id);
        case UpdateStatus.Stale:
            return TypedResults.Problem(
                $"Product {id} has changed since you read it. Its current ETag is {result.ETag}.",
                statusCode: StatusCodes.Status412PreconditionFailed,
                title: "Precondition failed");
        default:
            http.Response.Headers.ETag = result.ETag;
            return TypedResults.Ok(result.Product);
    }
});

products.MapPatch("/{id:int}/price", IResult (int id, [FromForm] decimal price, Store store, HttpContext http) =>
{
    var result = store.Update(id, p => p with { Price = price });
    if (result.Status == UpdateStatus.NotFound)
    {
        return NotFound(id);
    }

    http.Response.Headers.ETag = result.ETag;
    return TypedResults.Ok(result.Product);
}).DisableAntiforgery();

products.MapDelete("/{id:int}", IResult (int id, Store store) =>
    store.Remove(id) ? TypedResults.NoContent() : NotFound(id));

products.MapPost("/{id:int}/photo", async Task<IResult> (int id, IFormFile photo, [FromForm] string? caption, Store store, CancellationToken cancellationToken) =>
{
    if (!store.TryGet(id, out _, out _))
    {
        return NotFound(id);
    }

    using var buffer = new MemoryStream();
    await photo.CopyToAsync(buffer, cancellationToken);
    store.SetPhoto(id, buffer.ToArray(), photo.ContentType, photo.FileName);
    return TypedResults.Ok(new PhotoInfo(photo.FileName, photo.ContentType, photo.Length, caption));
}).DisableAntiforgery();

products.MapGet("/{id:int}/photo", IResult (int id, Store store) =>
    store.TryGetPhoto(id, out var photo)
        ? TypedResults.File(photo.Bytes, photo.ContentType, photo.FileName)
        : TypedResults.Problem($"Product {id} has no photo.", statusCode: StatusCodes.Status404NotFound));

// Returning IAsyncEnumerable<T> makes ASP.NET Core write the JSON array as items are produced.
products.MapGet("/export", (Store store, CancellationToken cancellationToken) => Export(store, cancellationToken));

// ---------------------------------------------------------------------------------------------------
// Orders: require "Authorization: Bearer sample-token"
// ---------------------------------------------------------------------------------------------------
var orders = app.MapGroup("/orders").AddEndpointFilter(async (context, next) =>
{
    string? authorization = context.HttpContext.Request.Headers.Authorization;
    return authorization == "Bearer sample-token"
        ? await next(context)
        : TypedResults.Problem("Send 'Authorization: Bearer sample-token'.", statusCode: StatusCodes.Status401Unauthorized);
});

orders.MapPost("/", Results<Created<Order>, ProblemHttpResult> (NewOrder order, Store store) =>
    store.TryGet(order.ProductId, out _, out _)
        ? TypedResults.Created($"/orders", store.AddOrder(order, "sample-user"))
        : NotFound(order.ProductId));

orders.MapGet("/", (Store store) => store.Orders.ToList());

// ---------------------------------------------------------------------------------------------------
// Odds and ends
// ---------------------------------------------------------------------------------------------------
app.MapGet("/stats/product-count", (Store store) =>
    TypedResults.Text(store.Count.ToString(System.Globalization.CultureInfo.InvariantCulture), "text/plain"));

app.MapGet("/reports/slow", async (double seconds, CancellationToken cancellationToken) =>
{
    await Task.Delay(TimeSpan.FromSeconds(seconds), cancellationToken);
    return $"Report ready after {seconds} seconds";
});

app.MapGet("/flaky", IResult (string id, Store store) =>
{
    int attempt = store.FlakyAttempt(id);
    return attempt <= 2
        ? TypedResults.Problem($"Attempt {attempt} failed. Try again.", statusCode: StatusCodes.Status503ServiceUnavailable)
        : TypedResults.Ok($"Succeeded on attempt {attempt}");
});

app.MapGet("/echo/headers", (HttpRequest request) =>
    request.Headers
        .Where(h => h.Key.StartsWith("X-", StringComparison.OrdinalIgnoreCase) || h.Key is "Accept" or "Authorization")
        .ToDictionary(h => h.Key, h => h.Value.ToString()));

app.Run();

static ProblemHttpResult NotFound(int id) =>
    TypedResults.Problem($"There is no product {id}.", statusCode: StatusCodes.Status404NotFound, title: "Not found");

static async IAsyncEnumerable<Product> Export(Store store, [EnumeratorCancellation] CancellationToken cancellationToken)
{
    foreach (var product in store.All)
    {
        // Pretend each one takes a while to produce, so streaming is visible in the client.
        await Task.Delay(150, cancellationToken);
        yield return product;
    }
}

/// <summary>The query string of /products/search.</summary>
internal sealed record SearchQuery(
    string? Category,
    decimal? MinPrice,
    decimal? MaxPrice,
    int? Page,
    int? PageSize,
    [FromQuery(Name = "sort_by")] string? SortBy);

/// <summary>Lets the test project start this app with WebApplicationFactory.</summary>
public partial class Program;
