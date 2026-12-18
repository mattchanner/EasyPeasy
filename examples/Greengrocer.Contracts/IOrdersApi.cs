using EasyPeasy.Attributes;

namespace Greengrocer;

/// <summary>Orders need a bearer token, which the client adds with EasyPeasySettings.BearerTokenProvider.</summary>
[Path("/orders")]
public interface IOrdersApi
{
    [POST]
    Task<Order> PlaceAsync(NewOrder order, CancellationToken cancellationToken = default);

    [GET]
    Task<List<Order>> ListAsync(CancellationToken cancellationToken = default);
}
