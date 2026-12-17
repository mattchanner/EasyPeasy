namespace EasyPeasy;

/// <summary>Configures how an EasyPeasy client builds requests and reads responses.</summary>
public sealed class EasyPeasySettings
{
    /// <summary>Gets or sets the handlers used to serialize request bodies and deserialize responses.</summary>
    public MediaTypeHandlerRegistry MediaTypeHandlers { get; set; } = MediaTypeHandlerRegistry.CreateDefault();

    /// <summary>Gets or sets the formatter for path, query, header and form values.</summary>
    public IUrlParameterFormatter UrlParameterFormatter { get; set; } = DefaultUrlParameterFormatter.Instance;

    /// <summary>
    /// Gets or sets the media type used when neither <see cref="Attributes.ConsumesAttribute"/> nor
    /// <see cref="Attributes.ProducesAttribute"/> is specified. Defaults to <c>application/json</c>.
    /// </summary>
    public string DefaultMediaType { get; set; } = MediaType.ApplicationJson;

    /// <summary>
    /// Gets or sets a function that supplies a bearer token for each request, sent as
    /// <c>Authorization: Bearer &lt;token&gt;</c>. It is called once per request, so it should cache tokens itself.
    /// </summary>
    /// <remarks>
    /// The header is not added when the function returns <see langword="null"/> or an empty string, or when the request
    /// already has an <c>Authorization</c> header from <see cref="Attributes.HeaderAttribute"/> or
    /// <see cref="Attributes.HeaderParamAttribute"/>. For other schemes, use a <see cref="DelegatingHandler"/>.
    /// </remarks>
    public Func<CancellationToken, ValueTask<string?>>? BearerTokenProvider { get; set; }
}
