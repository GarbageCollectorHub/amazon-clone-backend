namespace AMZN.Models.Category;

public sealed record CategoryTreeRow(
    Guid Id,
    Guid? ParentId,
    string Name,
    string? ImageUrl,
    DateTime CreatedAt,
    int ProductCount,
    bool HasChildren,
    IReadOnlyList<bool> BranchLines,
    string? DeleteBlockReason);
