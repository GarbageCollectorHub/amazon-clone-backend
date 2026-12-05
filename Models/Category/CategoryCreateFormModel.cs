using AMZN.Shared.Validation.Attributes;

namespace AMZN.Models.Category;

public class CategoryCreateFormModel : CategoryFormModel
{
    [RequiredFile(ErrorMessage = "Image is required")]
    public override IFormFile? Image { get; set; }
}
