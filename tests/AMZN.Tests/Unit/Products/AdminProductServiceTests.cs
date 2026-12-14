using AMZN.Data.Entities;
using AMZN.Models.Product;
using AMZN.Repositories.Brands;
using AMZN.Repositories.Categories;
using AMZN.Repositories.Products;
using AMZN.Services.Admin;
using AMZN.Services.Storage.Cloud;
using AMZN.Tests.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace AMZN.Tests.Unit.Products;

public class AdminProductServiceTests
{
    private readonly Mock<IProductRepository> _products = new(MockBehavior.Strict);
    private readonly Mock<ICategoryRepository> _categories = new(MockBehavior.Strict);
    private readonly Mock<IBrandRepository> _brands = new(MockBehavior.Strict);
    private readonly Mock<ICloudStorageService> _storage = new(MockBehavior.Strict);
    private readonly Product _product = new()
    {
        Id = Guid.NewGuid(), SellerId = Guid.NewGuid(), CategoryId = Guid.NewGuid(),
        BrandId = Guid.NewGuid(), Title = "Tablet"
    };

    private AdminProductService CreateService()
    {
        _products.Setup(r => r.GetByIdWithImagesAsync(_product.Id)).ReturnsAsync(_product);
        return new AdminProductService(_products.Object, _categories.Object, _storage.Object,
            _brands.Object, NullLogger<AdminProductService>.Instance);
    }

    // Продавец не должен узнать по ответу, существует ли чужой товар.
    // Для всех трёх операций ожидаем тот же отказ, что и для отсутствующего товара.
    [Theory]
    [InlineData("open")]
    [InlineData("update")]
    [InlineData("delete")]
    public async Task OtherSeller_StopsAtOwnershipCheck(string operation)
    {
        var service = CreateService();
        var other = Guid.NewGuid();
        Task Act()
        {
            return operation switch
            {
                "open" => service.BuildProductEditVmAsync(_product.Id, other),
                "update" => service.UpdateAsync(_product.Id, new ProductEditFormModel(), other),
                "delete" => service.DeleteAsync(_product.Id, other),
                _ => throw new ArgumentException(nameof(operation))
            };
        }

        var error = await Assert.ThrowsAsync<InvalidOperationException>(Act);
        Assert.Equal("Product not found", error.Message);
        _products.Verify(r => r.GetByIdWithImagesAsync(_product.Id), Times.Once);
        _products.VerifyNoOtherCalls();
        _storage.VerifyNoOtherCalls();
    }

    // Проверка ID галереи должна сработать до изменения товара и загрузки новой обложки.
    [Theory]
    [InlineData(true, "Duplicate gallery image ids")]
    [InlineData(false, "Invalid gallery image ids")]
    public async Task Edit_RejectsInvalidGalleryBeforeChangingProduct(bool duplicate, string message)
    {
        var service = CreateService();
        var first = Guid.NewGuid();
        _product.Images.Add(new ProductImage { Id = first, Url = "/one.jpg" });
        _categories.Setup(r => r.ExistsAsync(_product.CategoryId, default)).ReturnsAsync(true);
        _brands.Setup(r => r.GetByIdAsync(_product.BrandId, default)).ReturnsAsync(new Brand());
        var form = new ProductEditFormModel
        {
            Title = "New title", BrandId = _product.BrandId, CategoryId = _product.CategoryId,
            ExistingGalleryImageIdsInOrder = [first, duplicate ? first : Guid.NewGuid()],
            NewPrimaryImage = TestImages.Create()
        };

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.UpdateAsync(_product.Id, form, _product.SellerId));

        Assert.Equal(message, error.Message);
        Assert.Equal("Tablet", _product.Title);
        Assert.Equal(first, Assert.Single(_product.Images).Id);
        _storage.VerifyNoOtherCalls();
    }
}
