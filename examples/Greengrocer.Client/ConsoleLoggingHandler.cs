namespace Greengrocer.Client;

/// <summary>Prints each request and its status. Any DelegatingHandler works with EasyPeasy clients.</summary>
public sealed class ConsoleLoggingHandler : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        try
        {
            var response = await base.SendAsync(request, cancellationToken);
            Tour.Wire($"{request.Method} {request.RequestUri?.PathAndQuery} -> {(int)response.StatusCode} {response.ReasonPhrase}");
            return response;
        }
        catch (OperationCanceledException)
        {
            Tour.Wire($"{request.Method} {request.RequestUri?.PathAndQuery} -> cancelled");
            throw;
        }
    }
}
