# Testing your clients

An EasyPeasy client is just an implementation of your interface, which makes code that uses it easy to test. There are
three levels, and most projects want the first two.

## Fake the interface

Code that calls an API depends on the interface, not on HTTP. In its tests, replace the interface with a fake and no
requests are made at all:

```csharp
public sealed class CustomerGreeter(ICustomerApi customers)
{
    public async Task<string> GreetAsync(int id) => $"Hello, {(await customers.GetAsync(id)).Name}!";
}
```

```csharp
[Fact]
public async Task Greets_the_customer_by_name()
{
    var customers = Substitute.For<ICustomerApi>();   // NSubstitute; Moq or a hand-written class work too
    customers.GetAsync(42).Returns(new Customer(42, "Ann"));

    var greeting = await new CustomerGreeter(customers).GreetAsync(42);

    Assert.Equal("Hello, Ann!", greeting);
}
```

To test how your code handles failures, make the fake throw what the real client would:

```csharp
customers.GetAsync(7).ThrowsAsync(new ApiException(
    HttpMethod.Get, new Uri("https://api.test/customers/7"), HttpStatusCode.NotFound,
    "Not Found", new HttpResponseMessage().Headers, null, """{"title":"Not Found"}"""));
```

## Check the requests with a stub handler

To check that the interface itself is right (the paths, query strings, headers and bodies it produces) give the client
an `HttpClient` whose handler records requests and returns canned responses:

```csharp
public sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
{
    public List<(HttpRequestMessage Request, string? Body)> Requests { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        // Read the body now: EasyPeasy disposes the request once the call is over.
        string? body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        Requests.Add((request, body));
        return respond(request);
    }

    public static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
}
```

```csharp
[Fact]
public async Task Search_sends_the_filters_as_query_parameters()
{
    var handler = new StubHandler(_ => StubHandler.Json("[]"));
    var customers = EasyPeasyClient.Create<ICustomerApi>(
        new HttpClient(handler) { BaseAddress = new Uri("https://api.test/v1/") });

    await customers.SearchAsync(name: "ann");

    var (request, _) = Assert.Single(handler.Requests);
    Assert.Equal(HttpMethod.Get, request.Method);
    Assert.Equal("https://api.test/v1/customers?name=ann", request.RequestUri!.AbsoluteUri);
}

[Fact]
public async Task Create_posts_the_customer_as_json()
{
    var handler = new StubHandler(_ => StubHandler.Json("""{"id":9,"name":"Bob"}""", HttpStatusCode.Created));
    var customers = EasyPeasyClient.Create<ICustomerApi>(
        new HttpClient(handler) { BaseAddress = new Uri("https://api.test/v1/") });

    var created = await customers.CreateAsync(new Customer(0, "Bob"));

    Assert.Equal("""{"id":0,"name":"Bob"}""", handler.Requests[0].Body);
    Assert.Equal(9, created.Id);
}
```

Many interface mistakes never reach a test, because the generator turns them into
[build errors](../diagnostics/index.md).

### With dependency injection

To test the registration your app really uses, with its handlers and settings, swap only the innermost handler:

```csharp
services.AddEasyPeasyClient<ICustomerApi>(new Uri("https://api.test/v1/"))
    .AddHttpMessageHandler<CorrelationHandler>()
    .ConfigurePrimaryHttpMessageHandler(() => handler);
```

## Test against a real server

If you own the API too, test the client against it in memory with ASP.NET Core's `WebApplicationFactory`. Requests go
through the real routing, model binding and serialization, but never touch the network:

```csharp
public sealed class CustomerApiTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Created_customers_can_be_read_back()
    {
        var customers = EasyPeasyClient.Create<ICustomerApi>(factory.CreateClient());

        var created = await customers.CreateAsync(new Customer(0, "Ann"));
        var read = await customers.GetAsync(created.Id);

        Assert.Equal("Ann", read.Name);
    }
}
```

`factory.CreateClient()` returns an `HttpClient` whose base address points at the test server, which is all
`EasyPeasyClient.Create` needs. The [sample app](sample.md) has a complete test project that does this for every
endpoint.
