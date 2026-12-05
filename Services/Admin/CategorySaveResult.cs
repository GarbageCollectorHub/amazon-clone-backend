namespace AMZN.Services.Admin;

public sealed class CategorySaveResult
{
    public bool NotFound { get; init; }
    public string? FormError { get; init; }
    public IReadOnlyDictionary<string, string> FieldErrors { get; init; } = new Dictionary<string, string>();

    public bool Succeeded
    {
        get
        {
            return !NotFound && FormError == null && FieldErrors.Count == 0;
        }
    }
}
