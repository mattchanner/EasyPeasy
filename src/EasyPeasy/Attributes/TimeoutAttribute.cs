namespace EasyPeasy.Attributes;

/// <summary>
/// Limits how long a call may take. On a method it applies to that method; on an interface, to every method
/// without its own <see cref="TimeoutAttribute"/>.
/// </summary>
/// <remarks>
/// The timeout covers sending the request and reading the response. For <see cref="Stream"/> and
/// <see cref="HttpResponseMessage"/> results it ends when the response headers arrive; for
/// <see cref="IAsyncEnumerable{T}"/> it covers the whole enumeration. When it elapses the call throws a
/// <see cref="TaskCanceledException"/> whose inner exception is a <see cref="TimeoutException"/>, as
/// <see cref="HttpClient.Timeout"/> does. <see cref="HttpClient.Timeout"/> still applies, so the shorter of the two wins.
/// </remarks>
/// <param name="seconds">The timeout in seconds. It must be greater than zero.</param>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Interface, Inherited = false)]
public sealed class TimeoutAttribute(double seconds) : Attribute
{
    /// <summary>Gets the timeout in seconds.</summary>
    public double Seconds { get; } = seconds;
}
