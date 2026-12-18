using EasyPeasy;
using EasyPeasy.Attributes;

namespace Greengrocer;

/// <summary>Odds and ends that show text responses, timeouts, retries and headers.</summary>
public interface IShopApi
{
    // The server answers in text/plain; the text "12" is converted to an int.
    [GET("/stats/product-count"), Consumes(MediaType.TextPlain)]
    Task<int> ProductCountAsync(CancellationToken cancellationToken = default);

    // Gives up after one second, whatever HttpClient.Timeout is.
    [GET("/reports/slow"), Timeout(1)]
    Task<string> SlowReportAsync([QueryParam] double seconds, CancellationToken cancellationToken = default);

    // Fails with 503 twice for each id, then succeeds: a job for the resilience handler.
    [GET("/flaky")]
    Task<string> FlakyAsync([QueryParam] string id, CancellationToken cancellationToken = default);

    // Returns the headers the server received.
    [GET("/echo/headers")]
    Task<Dictionary<string, string>> EchoHeadersAsync(
        [HeaderParam("X-Correlation-Id")] string? correlationId = null,
        CancellationToken cancellationToken = default);
}
