using System.ComponentModel.DataAnnotations;
using AMZN.Models.Category;
using AMZN.Models.Product;
using Xunit;

using AMZN.Tests.Infrastructure;

namespace AMZN.Tests.Unit.Uploads;

public class ImageUploadFormTests
{
    private const int FileLimitBytes = 5 * 1024 * 1024;

    // Проверяем Data Annotations поля изображения в каждой форме: файл ровно 5 MB
    // допустим, а файл на байт больше отклоняется. Другие поля формы здесь не проверяются.
    [Theory]
    [InlineData(typeof(ProductCreateFormModel), nameof(ProductCreateFormModel.PrimaryImage))]
    [InlineData(typeof(ProductEditFormModel), nameof(ProductEditFormModel.NewPrimaryImage))]
    [InlineData(typeof(CategoryFormModel), nameof(CategoryFormModel.Image))]
    [InlineData(typeof(CategoryCreateFormModel), nameof(CategoryCreateFormModel.Image))]
    public void ImageField_RejectsFilesAboveSizeLimit(Type formType, string fieldName)
    {
        var context = new ValidationContext(Activator.CreateInstance(formType)!) { MemberName = fieldName };
        var errors = new List<ValidationResult>();

        Assert.True(Validator.TryValidateProperty(TestImages.Create(size: FileLimitBytes), context, errors));
        Assert.False(Validator.TryValidateProperty(TestImages.Create(size: FileLimitBytes + 1), context, errors));
        Assert.Single(errors);
    }

    // Для новой категории нужна обложка. При редактировании пустое поле означает, что оставляем текущую.
    [Fact]
    public void CategoryImage_RequiredOnlyWhenCreating()
    {
        var create = new ValidationContext(new CategoryCreateFormModel()) { MemberName = nameof(CategoryFormModel.Image) };
        var edit = new ValidationContext(new CategoryFormModel()) { MemberName = nameof(CategoryFormModel.Image) };

        Assert.False(Validator.TryValidateProperty(null, create, new List<ValidationResult>()));
        Assert.True(Validator.TryValidateProperty(null, edit, new List<ValidationResult>()));
    }

    // Передаём допустимые файлы в галереи создания и редактирования. Ровно десять файлов
    // проходят, а одиннадцать дают ошибку галереи независимо от размера отдельных файлов.
    [Theory]
    [InlineData(10, true)]
    [InlineData(11, false)]
    public void Gallery_EnforcesSameImageCountForCreateAndEdit(int imageCount, bool expectedValid)
    {
        var files = Enumerable.Repeat(TestImages.Create(), imageCount).ToList();
        var create = new ProductCreateFormModel { Images = files };
        var edit = new ProductEditFormModel { NewGalleryImages = files };

        Assert.Equal(expectedValid, !create.Validate(new ValidationContext(create)).Any());
        Assert.Equal(expectedValid, !edit.Validate(new ValidationContext(edit)).Any());
    }
}
