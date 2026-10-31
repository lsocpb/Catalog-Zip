namespace CatalogZip.Api;

public sealed class ApiException(int status, string code) : Exception(code)
{
    public int Status { get; } = status;
    public string Code { get; } = code;
    public static ApiException Missing() => new(404, "NOT_FOUND");
}
