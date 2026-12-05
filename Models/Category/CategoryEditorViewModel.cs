namespace AMZN.Models.Category;

public class CategoryEditorViewModel
{
    public Guid? CategoryId { get; init; }
    public CategoryFormModel Form { get; set; } = new();
    public string? CurrentImageUrl { get; init; }
    public IReadOnlyList<CategoryParentOption> Parents { get; init; } = [];
}

public sealed record CategoryParentOption(Guid Id, Guid? ParentId, string Name);
