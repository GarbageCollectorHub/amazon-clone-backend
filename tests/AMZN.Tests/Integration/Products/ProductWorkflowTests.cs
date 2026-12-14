using AMZN.Data;
using AMZN.Data.Entities;
using AMZN.ErrorHandling;
using AMZN.Models.Product;
using AMZN.Repositories.Brands;
using AMZN.Repositories.Categories;
using AMZN.Repositories.Home;
using AMZN.Repositories.Products;
using AMZN.Services.Admin;
using AMZN.Services.Home;
using AMZN.Services.Products;
using AMZN.Services.Storage.Cloud;
using AMZN.Shared.Transactions;
using AMZN.Tests.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AMZN.Tests.Integration.Products;

public class ProductWorkflowTests
{
    // Создаём товар с обложкой и галереей. Проверяем в БД владельца, название без лишних пробелов,
    // цену, отсутствие оценок и порядок загруженных фотографий.
    [LocalDbFact]
    public Task Create_StoresOwnerAndOrderedGallery()
    {
        return WithSellerAsync(async (db, service, storage, seller, form) =>
        {
            var id = await service.CreateAsync(form, seller);
            db.ChangeTracker.Clear();
            var product = await db.Products.Include(p => p.Images).SingleAsync();
            Assert.Equal(id, product.Id);
            Assert.Equal(seller, product.SellerId);
            Assert.Equal("Tablet", product.Title);
            Assert.Equal(form.Price, product.Price);
            Assert.Equal(storage.Uploaded[0], product.PrimaryImageUrl);
            Assert.Equal(storage.Uploaded.Skip(1), product.Images.OrderBy(i => i.SortOrder).Select(i => i.Url));
            Assert.Equal(0, product.RatingCount);
        });
    }

    // Если загрузка третьего файла прервалась, товар не должен попасть в БД,
    // а два уже загруженных файла нужно удалить из хранилища.
    [LocalDbFact]
    public Task Create_FailedGalleryUploadCleansUpEarlierFiles()
    {
        return WithSellerAsync(async (db, service, storage, seller, form) =>
        {
            storage.FailAt = 3;
            await Assert.ThrowsAsync<IOException>(() => service.CreateAsync(form, seller));
            Assert.Equal(2, storage.Uploaded.Count);
            Assert.Equal(storage.Uploaded, storage.Deleted);
            Assert.False(await db.Products.AnyAsync());
        });
    }

    // Другой продавец не может открыть форму правки, изменить или удалить товар.
    // Проверяем, что название сохранено, а файлы не загружались и не удалялись повторно.
    [LocalDbFact]
    public Task AnotherSeller_CannotOpenEditOrDeleteListing()
    {
        return WithSellerAsync(async (db, service, storage, seller, form) =>
        {
            var id = await service.CreateAsync(form, seller);
            var other = Guid.NewGuid();
            var edit = (await service.BuildProductEditVmAsync(id, seller)).Form;
            edit.Title = "Changed";
            edit.NewPrimaryImage = TestImages.Create();
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.BuildProductEditVmAsync(id, other));
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.UpdateAsync(id, edit, other));
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.DeleteAsync(id, other));
            Assert.Equal("Tablet", await db.Products.Select(p => p.Title).SingleAsync());
            Assert.Equal(3, storage.Uploaded.Count);
            Assert.Empty(storage.Deleted);
        });
    }

    // Повторяющийся или неизвестный ID фотографии должен остановить правку до загрузки новой обложки.
    // Обе фотографии исходной галереи должны остаться в базе.
    [LocalDbFact]
    public Task Edit_RejectsDuplicateAndUnknownGalleryIdsBeforeUploading()
    {
        return WithSellerAsync(async (db, service, storage, seller, form) =>
        {
            var id = await service.CreateAsync(form, seller);
            var edit = (await service.BuildProductEditVmAsync(id, seller)).Form;
            var first = edit.ExistingGalleryImageIdsInOrder[0];
            edit.NewPrimaryImage = TestImages.Create();
            foreach (var invalid in new[] { first, Guid.NewGuid() })
            {
                edit.ExistingGalleryImageIdsInOrder = [first, invalid];
                await Assert.ThrowsAsync<InvalidOperationException>(() => service.UpdateAsync(id, edit, seller));
            }
            Assert.Equal(3, storage.Uploaded.Count);
            Assert.Empty(storage.Deleted);
            Assert.Equal(2, await db.Products.SelectMany(p => p.Images).CountAsync());
        });
    }

    // Если на старую обложку никто не ссылается, после замены в БД должен остаться новый URL,
    // а из хранилища должен удалиться только старый файл.
    [LocalDbFact]
    public Task Edit_DeletesUnusedImageAfterReplacement()
    {
        return WithSellerAsync(async (db, service, storage, seller, form) =>
        {
            var id = await service.CreateAsync(form, seller);
            var edit = (await service.BuildProductEditVmAsync(id, seller)).Form;
            edit.NewPrimaryImage = TestImages.Create();
            await service.UpdateAsync(id, edit, seller);
            Assert.Equal(storage.Uploaded[0], Assert.Single(storage.Deleted));
            Assert.Equal(storage.Uploaded[3], await db.Products.Select(p => p.PrimaryImageUrl).SingleAsync());
        });
    }

    // Меняем обложку, переставляем фотографии и добавляем новую в конец галереи.
    // Проверяем порядок и остаток в БД. Старую обложку нельзя удалять: её URL сохранён в заказе.
    [LocalDbFact]
    public Task Edit_ReordersGalleryAndKeepsImageUsedByOrder()
    {
        return WithSellerAsync(async (db, service, storage, seller, form) =>
        {
            var id = await service.CreateAsync(form, seller);
            db.Orders.Add(new Order
            {
                UserId = seller, Status = OrderStatus.Confirmed, TotalAmount = form.Price,
                OrderItems = [new OrderItem { ProductId = id, ProductTitle = "Tablet", Brand = "Demo",
                    ProductImage = storage.Uploaded[0], UnitPrice = form.Price, Quantity = 1 }]
            });
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();
            var edit = (await service.BuildProductEditVmAsync(id, seller)).Form;
            edit.ExistingGalleryImageIdsInOrder.Reverse();
            edit.NewPrimaryImage = TestImages.Create();
            edit.NewGalleryImages = [TestImages.Create()];
            edit.StockQuantity = 12;
            await service.UpdateAsync(id, edit, seller);
            db.ChangeTracker.Clear();
            var product = await db.Products.Include(p => p.Images).SingleAsync();
            Assert.Equal(12, product.StockQuantity);
            Assert.Equal(storage.Uploaded[3], product.PrimaryImageUrl);
            Assert.Equal(new[] { storage.Uploaded[2], storage.Uploaded[1], storage.Uploaded[4] },
                product.Images.OrderBy(i => i.SortOrder).Select(i => i.Url));
            Assert.DoesNotContain(await db.OrderItems.Select(i => i.ProductImage).SingleAsync(), storage.Deleted);
        });
    }

    // При удалении товара удаляем его галерею и индивидуальную скидку. Обложка остаётся для истории
    // заказов, а скидка категории продолжает действовать для остальных товаров.
    [LocalDbFact]
    public Task Delete_RemovesListingAndGalleryButKeepsCategoryDiscount()
    {
        return WithSellerAsync(async (db, service, storage, seller, form) =>
        {
            var id = await service.CreateAsync(form, seller);
            var start = DateTime.UtcNow.Date;
            db.Discounts.AddRange(
                new Discount { SellerId = seller, ProductId = id, Name = "Tablet sale",
                    DiscountPercent = 10, StartDate = start, EndDate = start.AddDays(2) },
                new Discount { SellerId = seller, CategoryId = form.CategoryId, Name = "Category sale",
                    DiscountPercent = 5, StartDate = start, EndDate = start.AddDays(2) });
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();
            await service.DeleteAsync(id, seller);
            Assert.False(await db.Products.AnyAsync());
            Assert.Equal(form.CategoryId, (await db.Discounts.SingleAsync()).CategoryId);
            Assert.Equal(storage.Uploaded.Skip(1).Order(), storage.Deleted.Order());
        });
    }

    // Без оценок товар доступен по ID, но подборки главной пусты. Продавцу запрещено оценивать свой товар.
    // После оценки покупателя 4 товар появляется на главной, а при замене оценки на 2 исчезает без второй записи.
    [LocalDbFact]
    public Task Home_NewListingNeedsBuyerRatingAndFollowsRatingChanges()
    {
        return WithSellerAsync(async (db, service, _, seller, form) =>
        {
            var id = await service.CreateAsync(form, seller);
            var buyer = User("buyer@example.test");
            db.Users.Add(buyer);
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();
            var products = new ProductService(new ProductRepository(db), new CategoryRepository(db), new EfTransactionManager(db));
            var home = new HomeService(new HomeRepository(db));
            var empty = await home.GetHomeAsync(default);
            Assert.Empty(empty.TopCategories);
            Assert.Empty(empty.CategoryBlocks);
            Assert.Empty(empty.PopularCategories);
            Assert.Empty(empty.MoreProducts);
            Assert.Empty(empty.PopularProducts);
            Assert.Empty(empty.ProductsUnderTwenty);
            Assert.Equal(id, (await products.GetByIdAsync(id, default)).Id);
            var error = await Assert.ThrowsAsync<ApiException>(() => products.SetRatingAsync(id, seller, 5));
            Assert.Equal(ErrorCodes.CannotRateOwnProduct, error.Code);

            await products.SetRatingAsync(id, buyer.Id, 4);
            Assert.Equal(id, Assert.Single((await home.GetHomeAsync(default)).PopularProducts).Id);
            db.ChangeTracker.Clear();
            var updated = await products.SetRatingAsync(id, buyer.Id, 2);
            Assert.Equal(1, updated.RatingsCount);
            Assert.Empty((await home.GetHomeAsync(default)).PopularProducts);
        });
    }

    private static User User(string email)
    {
        return new User { FirstName = "Alex", LastName = "Smith", Email = email, PasswordHash = "unused" };
    }

    private static Task WithSellerAsync(Func<DataContext, AdminProductService, Storage, Guid, ProductCreateFormModel, Task> test)
    {
        return LocalDatabase.RunAsync(async db =>
        {
            var seller = User("seller@example.test");
            var category = new Category { Name = "Tablets", Description = "", ImageUrl = "/tablet.png" };
            var brand = new Brand { Name = "Demo" };
            db.AddRange(seller, category, brand);
            await db.SaveChangesAsync();
            var storage = new Storage();
            var service = new AdminProductService(new ProductRepository(db), new CategoryRepository(db),
                storage, new BrandRepository(db), NullLogger<AdminProductService>.Instance);
            await test(db, service, storage, seller.Id, new ProductCreateFormModel
            {
                Title = " Tablet ", Price = 19.99m, StockQuantity = 5, CategoryId = category.Id, BrandId = brand.Id,
                PrimaryImage = TestImages.Create(), Images = [TestImages.Create(), TestImages.Create()]
            });
        });
    }

    private sealed class Storage : ICloudStorageService
    {
        public List<string> Uploaded { get; } = [];
        public List<string> Deleted { get; } = [];
        public int? FailAt { get; set; }

        public Task<string> SaveImageAsync(IFormFile file, CancellationToken ct = default)
        {
            int number = Uploaded.Count + 1;
            if (number == FailAt)
                throw new IOException("Upload failed");
            string url = $"/images/{number}.jpg";
            Uploaded.Add(url);
            return Task.FromResult(url);
        }

        public Task<bool> DeleteFileByUrlAsync(string fileUrl, CancellationToken ct = default)
        {
            Deleted.Add(fileUrl);
            return Task.FromResult(true);
        }

        public Task<bool> DeleteFileByNameAsync(string blobName, CancellationToken ct = default)
        {
            throw new NotSupportedException();
        }

        public Task<Stream?> GetFileAsync(string fileName, CancellationToken ct = default)
        {
            throw new NotSupportedException();
        }
    }
}
