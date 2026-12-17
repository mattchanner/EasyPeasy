namespace EasyPeasy.Attributes;

/// <summary>
/// Sends each public readable property of the parameter as a query string parameter.
/// </summary>
/// <remarks>
/// Property names are camelCased (<c>PageSize</c> becomes <c>pageSize</c>); put <see cref="QueryParamAttribute"/>
/// on a property to choose another name. Values are formatted as for <see cref="QueryParamAttribute"/>:
/// <see langword="null"/> values are omitted and sequences repeat the key. A <see langword="null"/> object adds nothing.
/// The properties are read by generated code, so this works with trimming and Native AOT.
/// </remarks>
public sealed class QueryObjectAttribute : ParameterBindingAttribute
{
    /// <summary>Initializes a new instance of the <see cref="QueryObjectAttribute"/> class.</summary>
    public QueryObjectAttribute() : base(null) { }
}
