using AMZN.Data.Entities;
using AMZN.ErrorHandling;
using AMZN.Repositories.Carts;
using AMZN.Repositories.Orders;
using AMZN.Repositories.Products;
using AMZN.Repositories.Users;
using AMZN.Services.Carts;
using AMZN.Services.Orders;
using AMZN.Shared.Transactions;
using AMZN.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AMZN.Tests.Integration.Orders;

public class CheckoutTests
{
    // Корзина становится черновиком заказа и затем обновляется. Если одного товара не хватает,
    // подтверждение не должно менять ни остатки, ни корзину. После пополнения тот же заказ подтверждается.
    [LocalDbFact]
    public Task Checkout_WhenStockIsInsufficient_KeepsOrderAndCartIntact()
    {
        return TestCatalog.RunAsync(async (db, seller, products) =>
        {
            var address = new DeliveryAddress
            {
                UserId = seller.Id, FirstName = "Demo", LastName = "Seller", Address = "Test Street",
                City = "Test City", Country = "Test Country", PostalCode = "00000", PhoneNumber = "0000000000"
            };
            var payment = new PaymentMethod
            {
                UserId = seller.Id, CardNumber = "4111111111111111", ExpirationDate = new DateOnly(2099, 1, 1)
            };
            db.AddRange(address, payment);
            await db.SaveChangesAsync();
            await db.Products.Where(p => p.Id == products[1].Id).ExecuteUpdateAsync(s => s.SetProperty(p => p.StockQuantity, 0));
            db.ChangeTracker.Clear();

            var cartRepository = new CartRepository(db);
            var productRepository = new ProductRepository(db);
            var userRepository = new UserRepository(db);
            var cart = new CartService(cartRepository, productRepository, userRepository);
            var order = new OrderService(new OrderRepository(db), cartRepository, productRepository, userRepository,
                new EfTransactionManager(db));

            var firstCart = await cart.AddToCartAsync(seller.Id, products[0].Id);
            Assert.NotNull(firstCart.Items);
            Assert.Single(firstCart.Items);
            Assert.Equal(2, (await cart.AddToCartAsync(seller.Id, products[1].Id)).Items?.Count);
            Assert.Equal(2, (await order.CreateOrderAsync(seller.Id)).TotalQuantity);
            await cart.IncreaseQuantityAsync(seller.Id, products[0].Id);
            Assert.Equal(3, (await order.UpdateOrderAsync(seller.Id)).TotalQuantity);
            db.ChangeTracker.Clear();

            var rejected = await Assert.ThrowsAsync<ApiException>(() =>
            {
                return order.CompleteOrderAsync(seller.Id, payment.Id, address.Id);
            });
            Assert.Equal(409, rejected.StatusCode);
            db.ChangeTracker.Clear();
            Assert.Equal(5, await db.Products.Where(p => p.Id == products[0].Id).Select(p => p.StockQuantity).SingleAsync());
            Assert.Equal(2, await db.CartItems.CountAsync());
            Assert.Equal(OrderStatus.Pending, await db.Orders.Select(o => o.Status).SingleAsync());

            await db.Products.Where(p => p.Id == products[1].Id).ExecuteUpdateAsync(s => s.SetProperty(p => p.StockQuantity, 1));
            Assert.Equal(OrderStatus.Confirmed, (await order.CompleteOrderAsync(seller.Id, payment.Id, address.Id)).Status);
            Assert.Equal(0, await db.CartItems.CountAsync());
            Assert.Equal(3, await db.Products.Where(p => p.Id == products[0].Id).Select(p => p.StockQuantity).SingleAsync());
        });
    }

    // Если скидка заканчивается после показа цены, заказ нельзя подтвердить по другой сумме.
    // Покупатель видит новую цену после обновления черновика; подтверждённая сумма больше не меняется.
    [LocalDbFact]
    public Task Checkout_WhenDiscountEndsAfterQuote_RequiresUpdatedOrder()
    {
        return TestCatalog.RunAsync(async (db, seller, products) =>
        {
            var product = products[0];
            var now = DateTime.UtcNow;
            var discount = new Discount
            {
                Name = "Tablet deal", SellerId = seller.Id, ProductId = product.Id, DiscountPercent = 20,
                StartDate = now.AddDays(-2), EndDate = now.AddDays(1)
            };
            var address = new DeliveryAddress
            {
                UserId = seller.Id, FirstName = "Demo", LastName = "Seller", Address = "Test Street",
                City = "Test City", Country = "Test Country", PostalCode = "00000", PhoneNumber = "0000000000"
            };
            var payment = new PaymentMethod
            {
                UserId = seller.Id, CardNumber = "4111111111111111", ExpirationDate = new DateOnly(2099, 1, 1)
            };
            db.AddRange(discount, address, payment);
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();

            var productsRepository = new ProductRepository(db);
            var cartsRepository = new CartRepository(db);
            var usersRepository = new UserRepository(db);
            var cart = new CartService(cartsRepository, productsRepository, usersRepository);
            var orders = new OrderService(new OrderRepository(db), cartsRepository, productsRepository, usersRepository,
                new EfTransactionManager(db));

            Assert.Equal(80m, Assert.Single((await cart.AddToCartAsync(seller.Id, product.Id)).Items!).Price);
            Assert.Equal(80m, (await orders.CreateOrderAsync(seller.Id)).TotalAmount);
            await db.Discounts.Where(d => d.Id == discount.Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(d => d.EndDate, now.AddDays(-1)));
            db.ChangeTracker.Clear();

            var error = await Assert.ThrowsAsync<ApiException>(() => orders.CompleteOrderAsync(seller.Id, payment.Id, address.Id));
            Assert.Equal(ErrorCodes.OrderPriceChanged, error.Code);
            Assert.Equal(5, await db.Products.Where(p => p.Id == product.Id).Select(p => p.StockQuantity).SingleAsync());
            Assert.Equal(1, await db.CartItems.CountAsync());
            db.ChangeTracker.Clear();

            Assert.Equal(100m, (await orders.UpdateOrderAsync(seller.Id)).TotalAmount);
            Assert.Equal(100m, (await orders.CompleteOrderAsync(seller.Id, payment.Id, address.Id)).TotalAmount);
            await db.Products.Where(p => p.Id == product.Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(p => p.Price, 120m));
            db.ChangeTracker.Clear();
            Assert.Equal(100m, await db.OrderItems.Select(item => item.UnitPrice).SingleAsync());
        });
    }
}
