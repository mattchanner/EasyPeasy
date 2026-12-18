using System.Collections.Concurrent;

namespace Greengrocer.Api;

/// <summary>An in-memory store. Each product has a version, used as its ETag.</summary>
public sealed class Store
{
    private readonly ConcurrentDictionary<int, (Product Product, int Version)> products = new();
    private readonly ConcurrentDictionary<int, (byte[] Bytes, string ContentType, string FileName)> photos = new();
    private readonly ConcurrentDictionary<int, Order> orders = new();
    private readonly ConcurrentDictionary<string, int> flakyAttempts = new();
    private int nextProductId;
    private int nextOrderId;

    public Store()
    {
        Add(new NewProduct("Garden peas", "Vegetables", 1.20m, ["green", "frozen"]));
        Add(new NewProduct("Sugar snap peas", "Vegetables", 2.10m, ["green", "fresh"]));
        Add(new NewProduct("Chantenay carrots", "Vegetables", 0.95m, ["fresh", "organic"]));
        Add(new NewProduct("Cavendish bananas", "Fruit", 0.80m, ["fresh", "fairtrade"]));
        Add(new NewProduct("Braeburn apples", "Fruit", 1.75m, ["fresh", "british"]));
        Add(new NewProduct("Basil", "Herbs", 0.99m, ["fresh", "organic"]));
        Add(new NewProduct("Mint", "Herbs", 0.89m, ["fresh", "green"]));
        Add(new NewProduct("Pea shoots", "Salad", 1.50m, ["green", "fresh", "organic"]));
    }

    public IEnumerable<Product> All => products.Values.Select(p => p.Product).OrderBy(p => p.Id);

    public int Count => products.Count;

    public bool TryGet(int id, out Product product, out string etag)
    {
        if (products.TryGetValue(id, out var entry))
        {
            (product, etag) = (entry.Product, ETag(entry.Version));
            return true;
        }

        (product, etag) = (null!, string.Empty);
        return false;
    }

    public Product Add(NewProduct product)
    {
        int id = Interlocked.Increment(ref nextProductId);
        var created = new Product(id, product.Name, product.Category, product.Price, product.Tags ?? []);
        products[id] = (created, 1);
        return created;
    }

    /// <summary>Replaces a product if <paramref name="ifMatch"/> is its current ETag.</summary>
    public UpdateResult Update(int id, Func<Product, Product> change, string? ifMatch = null)
    {
        while (products.TryGetValue(id, out var entry))
        {
            if (ifMatch is not null && ifMatch != ETag(entry.Version))
            {
                return new UpdateResult(UpdateStatus.Stale, entry.Product, ETag(entry.Version));
            }

            var updated = (change(entry.Product) with { Id = id }, entry.Version + 1);
            if (products.TryUpdate(id, updated, entry))
            {
                return new UpdateResult(UpdateStatus.Updated, updated.Item1, ETag(updated.Item2));
            }
        }

        return new UpdateResult(UpdateStatus.NotFound, null, null);
    }

    public bool Remove(int id) => products.TryRemove(id, out _);

    public void SetPhoto(int id, byte[] bytes, string contentType, string fileName) => photos[id] = (bytes, contentType, fileName);

    public bool TryGetPhoto(int id, out (byte[] Bytes, string ContentType, string FileName) photo) => photos.TryGetValue(id, out photo);

    public Order AddOrder(NewOrder order, string placedBy)
    {
        int id = Interlocked.Increment(ref nextOrderId);
        return orders[id] = new Order(id, order.ProductId, order.Quantity, placedBy);
    }

    public IEnumerable<Order> Orders => orders.Values.OrderBy(o => o.Id);

    /// <summary>Counts calls to /flaky for one id.</summary>
    public int FlakyAttempt(string id) => flakyAttempts.AddOrUpdate(id, 1, (_, count) => count + 1);

    private static string ETag(int version) => $"\"v{version}\"";
}

public enum UpdateStatus
{
    Updated,
    NotFound,
    Stale,
}

public sealed record UpdateResult(UpdateStatus Status, Product? Product, string? ETag);
