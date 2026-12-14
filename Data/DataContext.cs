using AMZN.Data.Entities;
using AMZN.Shared.Limits;
using Microsoft.EntityFrameworkCore;

namespace AMZN.Data;

public class DataContext: DbContext
{
    private const string MoneyColumnType = "decimal(18,2)";

    public DbSet<User> Users { get; private set; } = null!;
    public DbSet<UserRefreshToken> UserRefreshTokens { get; private set; } = null!;

    public DbSet<Product> Products { get; private set; } = null!;
    public DbSet<ProductImage> ProductImages { get; private set; } = null!;
    public DbSet<ImageUploadUsage> ImageUploadUsage { get; private set; } = null!;
    public DbSet<ProductRating> ProductRatings { get; private set; } = null!;
    public DbSet<ProductReview> ProductReviews { get; private set; } = null!;
    public DbSet<ProductQuestion> ProductQuestions { get; private set; } = null!;
    public DbSet<ProductQuestionAnswer> ProductQuestionAnswers { get; private set; } = null!;

    public DbSet<Category> Categories { get; private set; } = null!;
    public DbSet<Discount> Discounts { get; private set; } = null!;
    public DbSet<Brand> Brands { get; private set; } = null!;

    public DbSet<ProductDiscount> ProductDiscounts { get; private set; } = null!;
    
    public DbSet<CategoryDiscount> CategoryDiscounts { get; private set; } = null!;
    
    public DbSet<DeletedUser>  DeletedUsers { get; private set; } = null!;
    
    public DbSet<PaymentMethod> PaymentMethods { get; private set; } = null!;
    
    public DbSet<DeliveryAddress> DeliveryAddresses { get; private set; } = null!;
    
    public DbSet<Cart> Carts { get; private set; } = null!;
    
    public DbSet<CartItem> CartItems { get; private set; } = null!;
    
    public DbSet<Order> Orders { get; private set; } = null!;
    
    public DbSet<OrderItem> OrderItems { get; private set; } = null!;

    public DataContext(DbContextOptions options) : base(options) {}

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.HasDefaultSchema("AMZN");

        modelBuilder.Entity<ImageUploadUsage>(usage =>
        {
            usage.HasKey(x => x.Month);
            usage.Property(x => x.Month).ValueGeneratedNever();
            usage.ToTable("ImageUploadUsage", t =>
                t.HasCheckConstraint("CK_ImageUploadUsage_ReservedBytes", "ReservedBytes >= 0"));
        });


        modelBuilder.Entity<User>(u =>
        {
            u.HasIndex(x => x.Email)
                .IsUnique();

            
            u.Property(x => x.Role)
                .HasConversion<string>()   // храним enum Role как строку в БД (Admin/User), а не как int (0/1)
                .HasMaxLength(32)
                .IsRequired();
        });


        modelBuilder.Entity<UserRefreshToken>(u =>
        {
            u.HasIndex(x => x.TokenHash)
                .IsUnique();

            u.HasOne(x => x.User)
                .WithMany(x => x.RefreshTokens)
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });


        modelBuilder.Entity<Product>(p =>
        {
            p.HasIndex(x => new { x.CategoryId, x.CreatedAt });       
            p.HasIndex(x => x.BrandId);
            p.HasIndex(x => x.SellerId);
            p.HasIndex(x => x.Title);

            p.Property(x => x.Title)
                .HasMaxLength(ProductLimits.TitleMaxLength)
                .IsRequired();

            p.Property(x => x.PrimaryImageUrl)
                .HasMaxLength(ProductLimits.ImageUrlMaxLength)
                .IsRequired();

            p.Property(x => x.Price)
                .HasColumnType(MoneyColumnType);

            p.HasOne(x => x.Category)
                .WithMany(c => c.Products)
                .HasForeignKey(x => x.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);

            p.HasOne(x => x.Brand)
                .WithMany(b  => b.Products)
                .HasForeignKey(x => x.BrandId)
                .OnDelete(DeleteBehavior.Restrict);

            p.HasOne(x => x.Seller)
                .WithMany(u => u.Products)
                .HasForeignKey(x => x.SellerId)
                .OnDelete(DeleteBehavior.Restrict);

            p.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Product_Price", $"Price >= {ProductLimits.PriceMin}");
                t.HasCheckConstraint("CK_Product_RatingSum", "RatingSum >= 0");
                t.HasCheckConstraint("CK_Product_RatingCount", "RatingCount >= 0");
                t.HasCheckConstraint("CK_Product_StockQuantity", $"StockQuantity >= {ProductLimits.StockMin}");
            });
        });

        modelBuilder.Entity<ProductImage>(i =>
        {
            i.HasIndex(x => x.ProductId);

            i.Property(x => x.Url)
                .HasMaxLength(ProductLimits.ImageUrlMaxLength)
                .IsRequired();

            i.HasOne(x => x.Product)
                .WithMany(p => p.Images)
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Cascade);

            i.HasIndex(x => new { x.ProductId, x.SortOrder })
                .IsUnique();

            i.ToTable(t =>
            {
                t.HasCheckConstraint("CK_ProductImage_SortOrder", "SortOrder >= 0");
            });
        });


        modelBuilder.Entity<ProductRating>(r =>
        {
            r.HasIndex(x => new { x.ProductId, x.UserId })
                .IsUnique();

            r.Property(x => x.Value)
                .IsRequired();

            r.HasOne(x => x.Product)
                .WithMany(p => p.Ratings)
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Cascade);

            r.HasOne(x => x.User)
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            r.ToTable(t =>
            {
                t.HasCheckConstraint("CK_ProductRating_Value", $"Value >= {ProductFeedbackLimits.RatingMin} AND Value <= {ProductFeedbackLimits.RatingMax}");
            });
        });


        modelBuilder.Entity<ProductReview>(r =>
        {
            r.HasIndex(x => new { x.ProductId, x.UserId })
                .IsUnique();

            r.HasIndex(x => new { x.ProductId, x.CreatedAt });

            r.Property(x => x.Title)
                .HasMaxLength(ProductFeedbackLimits.ReviewTitleMaxLength)
                .IsRequired();

            r.Property(x => x.Text)
                .HasMaxLength(ProductFeedbackLimits.ReviewTextMaxLength)
                .IsRequired();

            r.HasOne(x => x.Product)
                .WithMany(p => p.Reviews)
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Cascade);

            r.HasOne(x => x.User)
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });


        modelBuilder.Entity<ProductQuestion>(q =>
        {
            q.HasIndex(x => new { x.ProductId, x.CreatedAt });

            q.Property(x => x.Text)
                .HasMaxLength(ProductFeedbackLimits.QuestionTextMaxLength)
                .IsRequired();

            q.HasOne(x => x.Product)
                .WithMany(p => p.Questions)
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Cascade);

            q.HasOne(x => x.User)
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });


        modelBuilder.Entity<ProductQuestionAnswer>(a =>
        {
            a.HasIndex(x => new { x.QuestionId, x.CreatedAt });

            a.Property(x => x.Text)
                .HasMaxLength(ProductFeedbackLimits.AnswerTextMaxLength)
                .IsRequired();

            a.HasOne(x => x.Question)
                .WithMany(q => q.Answers)
                .HasForeignKey(x => x.QuestionId)
                .OnDelete(DeleteBehavior.Cascade);

            a.HasOne(x => x.User)
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });






        modelBuilder.Entity<Category>()
            .HasIndex(c => c.Name)
            .IsUnique();

        modelBuilder.Entity<Category>()
            .HasOne(c => c.ParentCategory)
            .WithMany()
            .HasForeignKey(c => c.ParentId);
        
        modelBuilder.Entity<Discount>(discount =>
        {
            discount.HasOne<User>().WithMany().HasForeignKey(d => d.SellerId);
            discount.HasOne<Product>().WithMany().HasForeignKey(d => d.ProductId);
            discount.HasOne<Category>().WithMany().HasForeignKey(d => d.CategoryId);

            // Строки старой админки остаются без владельца и цели по ID. У скидки продавца
            // обязательно есть владелец и ровно одна цель — товар или категория.
            discount.ToTable(table =>
            {
                table.HasCheckConstraint("CK_Discount_Target",
                    "([SellerId] IS NULL AND [ProductId] IS NULL AND [CategoryId] IS NULL AND [ProductTitle] IS NOT NULL) OR " +
                    "([SellerId] IS NOT NULL AND (([ProductId] IS NOT NULL AND [CategoryId] IS NULL) OR " +
                    "([ProductId] IS NULL AND [CategoryId] IS NOT NULL)))");
                table.HasCheckConstraint("CK_Discount_SellerTerms",
                    $"[SellerId] IS NULL OR ([StartDate] < [EndDate] AND [DiscountPercent] BETWEEN {CatalogLimits.DiscountPercentMin} AND {CatalogLimits.DiscountPercentMax})");
            });
        });

        modelBuilder.Entity<ProductDiscount>()
            .HasOne(pa => pa.Product)
            .WithMany()
            .HasForeignKey(pa => pa.ProductId)
            .HasPrincipalKey(p => p.Id);
        
        modelBuilder.Entity<ProductDiscount>()
            .HasOne(pa => pa.Discount)
            .WithMany()
            .HasForeignKey(pa => pa.DiscountId)
            .HasPrincipalKey(a => a.Id);
        
        modelBuilder.Entity<CategoryDiscount>()
            .HasOne(ca => ca.Category)
            .WithMany()
            .HasForeignKey(ca => ca.CategoryId)
            .HasPrincipalKey(c => c.Id);
        
        modelBuilder.Entity<CategoryDiscount>()
            .HasOne(ca => ca.Discount)
            .WithMany()
            .HasForeignKey(ca => ca.DiscountId)
            .HasPrincipalKey(a => a.Id);


        modelBuilder.Entity<Brand>(b =>
        {
            b.Property(x => x.Name)
                .HasMaxLength(CatalogLimits.BrandNameStorageMaxLength)
                .IsRequired();

            b.HasIndex(x => x.Name)
                .IsUnique();
        });
        
        modelBuilder.Entity<PaymentMethod>()
            .HasOne(p => p.User)
            .WithMany(u => u.PaymentMethods)
            .HasForeignKey(p => p.UserId)
            .OnDelete(DeleteBehavior.Cascade);
        
        modelBuilder.Entity<DeliveryAddress>()
            .HasOne(d => d.User)
            .WithMany(u => u.DeliveryAddresses)
            .HasForeignKey(d => d.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<CartItem>()
            .HasOne(ci => ci.Cart)
            .WithMany(c => c.Items)
            .HasForeignKey(ci => ci.CartId);

        modelBuilder.Entity<CartItem>()
            .HasOne(ci => ci.Product)
            .WithMany()
            .HasForeignKey(ci => ci.ProductId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Cart>()
            .HasOne(c => c.User)
            .WithMany()
            .HasForeignKey(c => c.UserId)
            .HasPrincipalKey(u => u.Id);

        modelBuilder.Entity<Order>(o =>
        {
            o.HasOne(x => x.User)
                .WithMany(u => u.Orders)
                .HasForeignKey(x => x.UserId)
                .HasPrincipalKey(u => u.Id)
                .OnDelete(DeleteBehavior.Cascade);

            o.HasOne(x => x.DeliveryAddress)
                .WithMany()
                .HasForeignKey(x => x.DeliveryAddressId)
                .OnDelete(DeleteBehavior.NoAction);

            o.HasOne(x => x.PaymentMethod)
                .WithMany()
                .HasForeignKey(x => x.PaymentMethodId)
                .OnDelete(DeleteBehavior.NoAction);

            o.Property(x => x.TotalAmount).HasColumnType(MoneyColumnType);

            o.Property(x => x.Status)
                .HasConversion<string>()
                .HasMaxLength(16)
                .IsRequired();
        });
        
        modelBuilder.Entity<OrderItem>()
            .HasOne(oi => oi.Order)
            .WithMany(o => o.OrderItems)
            .HasForeignKey(oi => oi.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        /*
        modelBuilder.Entity<OrderItem>()
            .HasOne(oi => oi.Product)
            .WithMany()
            .HasForeignKey(oi => oi.ProductId)
            .OnDelete(DeleteBehavior.NoAction);
        */

        modelBuilder.Entity<OrderItem>()
            .Property(x => x.UnitPrice)
            .HasColumnType(MoneyColumnType);
    }
}
