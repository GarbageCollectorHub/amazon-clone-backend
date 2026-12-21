using AMZN.Data;
using AMZN.Data.Entities;
using AMZN.DTOs.Products;
using AMZN.DTOs.Products.Reviews;
using AMZN.Repositories.Products.Queries;
using AMZN.Shared.Helpers.Search;
using AMZN.Shared.Limits;
using Microsoft.EntityFrameworkCore;

namespace AMZN.Repositories.Products
{
    public class ProductRepository : IProductRepository
    {
        private readonly DataContext _db;

        public ProductRepository(DataContext db)
        {
            _db = db;
        }

        public void Add(Product product)
        {
            _db.Products.Add(product);
        }

        public Task<bool> TitleExistsAsync(string title)
        {
            return _db.Products.AnyAsync(p => p.Title == title);
        }

        public void Update(Product product)
        {
            _db.Products.Update(product);
        }

        public void Remove(Product product)
        {
            _db.Products.Remove(product);
        }

        public async Task<bool> IsImageInUseAsync(string url, CancellationToken ct)
        {
            return await _db.OrderItems.AnyAsync(item => item.ProductImage == url, ct)
                || await _db.Products.AnyAsync(p => p.PrimaryImageUrl == url, ct)
                || await _db.Products.SelectMany(p => p.Images).AnyAsync(image => image.Url == url, ct);
        }

        public async Task RemoveProductDiscountsAsync(Guid productId, CancellationToken ct)
        {
            // Direct discounts have no use without the listing. Category discounts may still cover other products.
            var discounts = await _db.Discounts.Where(d => d.ProductId == productId).ToListAsync(ct);
            _db.Discounts.RemoveRange(discounts);
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            return _db.SaveChangesAsync(cancellationToken);
        }

        public Task<List<Product>> GetByCategoryAsync(Guid categoryId, int skip, int take)
        {
            return _db.Products
                .AsNoTracking()
                .Where(x => x.CategoryId == categoryId)
                .OrderByDescending(x => x.CreatedAt)
                .Skip(skip)
                .Take(take)
                .ToListAsync();
        }

        public Task<Product?> GetByIdAsync(Guid id)
        {
            return _db.Products
                .FirstOrDefaultAsync(x => x.Id == id);
        }

        public Task<Product?> GetByIdWithImagesAsync(Guid id)
        {
            return _db.Products
                .Include(x => x.Images)
                .FirstOrDefaultAsync(x => x.Id == id);
        }

        public Task<bool> ExistsAsync(Guid id, CancellationToken ct = default)
        {
            return _db.Products.AnyAsync(x => x.Id == id, ct);
        }

        public Task<PricedProduct?> GetDetailsByIdAsync(Guid id, CancellationToken ct = default)
        {
            return _db.Products
                .AsNoTracking()
                .Include(p => p.Category)
                .Include(p => p.Brand)
                .Include(p => p.Images)
                .Where(p => p.Id == id)
                .WithFinalPrice(_db.Discounts, DateTime.UtcNow)
                .FirstOrDefaultAsync(ct);
        }

        // MyProduct View
        public async Task<SellerProductsPage> GetSellerProductsAsync(
            Guid sellerId, SellerProductsQuery filters, CancellationToken ct)
        {
            var query = _db.Products.AsNoTracking().Where(p => p.SellerId == sellerId);
            if (filters.Search.Length > 0)
                query = query.Where(p => p.Title.Contains(filters.Search));
            if (filters.CategoryId is Guid categoryId)
                query = query.Where(p => p.CategoryId == categoryId);
            if (filters.BrandId is Guid brandId)
                query = query.Where(p => p.BrandId == brandId);
            // Считаем все вкладки до фильтра по остаткам и пагинации, но с учётом поиска, бренда и категории.
            var stock = query.Select(p => new
            {
                Product = p,
                Low = p.StockQuantity > ProductLimits.StockMin && p.StockQuantity <= ProductLimits.LowStockThreshold,
                Out = p.StockQuantity == ProductLimits.StockMin
            });
            var counts = await stock.GroupBy(_ => 1)
                .Select(g => new StockCounts(g.Count(), g.Count(p => p.Low), g.Count(p => p.Out)))
                .SingleOrDefaultAsync(ct) ?? new StockCounts(0, 0, 0);

            var result = new SellerProductsPage
            {
                PageSize = filters.PageSize,
                Counts = counts,
                TotalItems = counts.All
            };
            if (filters.Stock == SellerStockFilter.Low)
            {
                query = stock.Where(p => p.Low).Select(p => p.Product);
                result.TotalItems = counts.Low;
            }
            else if (filters.Stock == SellerStockFilter.Out)
            {
                query = stock.Where(p => p.Out).Select(p => p.Product);
                result.TotalItems = counts.Out;
            }
            result.Page = Math.Clamp(filters.Page, 1, Math.Max(1, result.TotalPages));
            if (result.TotalItems == 0)
                return result;

            var sorted = filters.Sort switch
            {
                "oldest" => query.OrderBy(p => p.CreatedAt),
                "title" => query.OrderBy(p => p.Title),
                "price-asc" => query.OrderBy(p => p.Price).ThenByDescending(p => p.CreatedAt),
                "price-desc" => query.OrderByDescending(p => p.Price).ThenByDescending(p => p.CreatedAt),
                _ => query.OrderByDescending(p => p.CreatedAt)
            };
            result.Items = await sorted.ThenBy(p => p.Id)
                .Skip((result.Page - 1) * filters.PageSize)
                .Take(filters.PageSize)
                .Select(p => new SellerProductRow(p.Id, p.Title, p.Category.Name, p.Price,
                    p.StockQuantity, p.PrimaryImageUrl, p.CreatedAt))
                .ToListAsync(ct);
            return result;
        }

        public Task<List<SellerProductFilterOption>> GetSellerCategoriesAsync(Guid sellerId, CancellationToken ct)
        {
            return _db.Categories.AsNoTracking()
                .Where(category => category.Products.Any(product => product.SellerId == sellerId))
                .OrderBy(category => category.Name).ThenBy(category => category.Id)
                .Select(category => new SellerProductFilterOption(category.Id, category.Name))
                .ToListAsync(ct);
        }

        public Task<List<SellerProductFilterOption>> GetSellerBrandsAsync(Guid sellerId, CancellationToken ct)
        {
            return _db.Brands.AsNoTracking()
                .Where(brand => brand.Products.Any(product => product.SellerId == sellerId))
                .OrderBy(brand => brand.Name).ThenBy(brand => brand.Id)
                .Select(brand => new SellerProductFilterOption(brand.Id, brand.Name))
                .ToListAsync(ct);
        }

        public void RemoveProductImages(IEnumerable<ProductImage> productImages)
        {
            _db.ProductImages.RemoveRange(productImages);
        }
        public void AddProductImages(IEnumerable<ProductImage> productImages)
        {
            _db.ProductImages.AddRange(productImages);
        }

        // Catalog Page
        // кол-во Products подходящих под фильтры запроса
        public Task<int> CountCatalogProductsAsync(ProductListQueryParams queryParams, List<Guid>? categoryIds, CancellationToken ct = default, DateTime? priceAtUtc = null)
        {
            return BuildCatalogQuery(queryParams, categoryIds, priceAtUtc ?? DateTime.UtcNow).CountAsync(ct);
        }

        // Catalog Products
        public Task<List<PricedProduct>> GetCatalogProductsAsync(
            ProductListQueryParams queryParams,
            int skip,
            int take,
            List<Guid>? categoryIds,
            CancellationToken ct = default,
            DateTime? priceAtUtc = null
            )
        {
            IQueryable<PricedProduct> query = BuildCatalogQuery(queryParams, categoryIds, priceAtUtc ?? DateTime.UtcNow);
            // При равных ключах сортировки Id задаёт стабильный порядок для соседних страниц.
            var sortedQuery = ApplySort(query, queryParams).ThenBy(p => p.Product.Id);

            return sortedQuery
                .Skip(skip)
                .Take(take)
                .ToListAsync(ct);
        }

        public Task<List<Brand>> GetCatalogBrandsAsync(List<Guid>? categoryIds, CancellationToken ct = default)
        {
            IQueryable<Product> productQuery = _db.Products.AsNoTracking();

            if (categoryIds != null && categoryIds.Count > 0)
                productQuery = productQuery.Where(p => categoryIds.Contains(p.CategoryId));

            IQueryable<Guid> brandIdsQuery = productQuery
                .Select(p => p.BrandId)
                .Distinct();

            return _db.Brands
                .AsNoTracking()
                .Where(b => brandIdsQuery.Contains(b.Id))
                .OrderBy(b => b.Name)
                .ToListAsync(ct);
        }

        // 
        private IQueryable<PricedProduct> BuildCatalogQuery(ProductListQueryParams q, List<Guid>? categoryIds, DateTime nowUtc)
        {
            var query = _db.Products.AsNoTracking();

            if (categoryIds != null && categoryIds.Count > 0)
                query = query.Where(p => categoryIds.Contains(p.CategoryId));

            if (q.BrandIds.Count > 0)
                query = query.Where(p => q.BrandIds.Contains(p.BrandId));

            if (!string.IsNullOrWhiteSpace(q.Search))
            {
                var tokens = SearchQueryHelper.SplitTokens(q.Search);

                foreach (var token in tokens)
                {
                    query = query.Where(p =>
                        p.Title.Contains(token) ||
                        p.Brand.Name.Contains(token) ||
                        p.Category.Name.Contains(token));
                }
            }


            if (q.MinRating != null && q.MinRating > 0)
            {
                var minRating = q.MinRating.Value;

                query = query.Where(p =>
                    p.RatingCount > 0 &&
                    p.RatingSum >= minRating * p.RatingCount);
            }

            var priced = query.WithFinalPrice(_db.Discounts, nowUtc);
            if (q.MinPrice is decimal minPrice)
                priced = priced.Where(p => p.FinalPrice >= minPrice);
            if (q.MaxPrice is decimal maxPrice)
                priced = priced.Where(p => p.FinalPrice <= maxPrice);

            return priced;
        }

        private static IOrderedQueryable<PricedProduct> ApplySort(IQueryable<PricedProduct> query, ProductListQueryParams q)
        {
            var sort = q.Sort?.Trim().ToLowerInvariant();

            if (string.IsNullOrWhiteSpace(sort))
            {
                if (!string.IsNullOrWhiteSpace(q.Search))
                    return ApplySearchRelevanceSort(query, q.Search);

                return query
                    .OrderByDescending(p => p.Product.RatingCount)
                    .ThenByDescending(p => p.Product.CreatedAt);
            }

            return sort switch
            {
                "featured" => query
                    .OrderByDescending(p => p.Product.RatingCount)
                    .ThenByDescending(p => p.Product.CreatedAt),

                "price_asc" => query
                    .OrderBy(p => p.FinalPrice),

                "price_desc" => query
                    .OrderByDescending(p => p.FinalPrice),

                "rating" or "rating_desc" => query
                    .OrderByDescending(p => p.Product.RatingCount > 0
                        ? ((decimal)p.Product.RatingSum / p.Product.RatingCount)
                        : 0m)
                    .ThenByDescending(p => p.Product.RatingCount),

                "newest" => query
                    .OrderByDescending(p => p.Product.CreatedAt),

                _ => query
                    .OrderByDescending(p => p.Product.RatingCount)
                    .ThenByDescending(p => p.Product.CreatedAt)
            };
        }

        private static IOrderedQueryable<PricedProduct> ApplySearchRelevanceSort(IQueryable<PricedProduct> query, string? search)
        {
            if (string.IsNullOrWhiteSpace(search))
            {
                return query
                    .OrderByDescending(p => p.Product.RatingCount)
                    .ThenByDescending(p => p.Product.CreatedAt);
            }

            return query
                .OrderByDescending(p => p.Product.Title == search)
                .ThenByDescending(p => p.Product.Title.StartsWith(search))
                .ThenByDescending(p => p.Product.Brand.Name == search)
                .ThenByDescending(p => p.Product.Brand.Name.StartsWith(search))
                .ThenByDescending(p => p.Product.Category.Name == search)
                .ThenByDescending(p => p.Product.Category.Name.StartsWith(search))
                .ThenByDescending(p => p.Product.RatingCount)
                .ThenByDescending(p => p.Product.CreatedAt)
                .ThenBy(p => p.Product.Title);
        }

        // Prodcut Ratings
        public Task<ProductRating?> GetUserRatingAsync(Guid productId, Guid userId)
        {
            return _db.ProductRatings.FirstOrDefaultAsync(x => x.ProductId == productId && x.UserId == userId);
        }

        public void AddRating(ProductRating rating)
        {
            _db.ProductRatings.Add(rating);
        }



        // Блокирует запись в БД (product) для изменений рейтинга и отзывов внутри транзакции
        public Task<Product?> GetByIdForUpdateAsync(Guid id)
        {
            return _db.Products
                .FromSqlInterpolated($"SELECT * FROM [AMZN].[Products] WITH (UPDLOCK, ROWLOCK) WHERE Id = {id}")
                .FirstOrDefaultAsync();
        }



        public async Task<(int ratingSum, int ratingCount)> UpdateProductRatingAsync(Guid productId)
        {
            var totals = await _db.ProductRatings
                .Where(x => x.ProductId == productId)
                .GroupBy(x => x.ProductId)
                .Select(g => new
                {
                    RatingSum = g.Sum(x => (int)x.Value),
                    RatingCount = g.Count()
                })
                .FirstOrDefaultAsync();

            int ratingSum = totals?.RatingSum ?? 0;
            int ratingCount = totals?.RatingCount ?? 0;

            await _db.Products
                .Where(x => x.Id == productId)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(x => x.RatingSum, ratingSum)
                    .SetProperty(x => x.RatingCount, ratingCount));

            return (ratingSum, ratingCount);
        }

        // Product Review
        public void AddReview(ProductReview review)
        {
            _db.ProductReviews.Add(review);
        }

        public Task<ProductReview?> GetUserReviewAsync(Guid productId, Guid userId)
        {
            return _db.ProductReviews.FirstOrDefaultAsync(x => x.ProductId == productId && x.UserId == userId);
        }

        public Task<ReviewDto?> GetUserReviewDtoAsync(Guid productId, Guid userId)
        {
            return BuildReviewDtoQuery(productId, userId).FirstOrDefaultAsync();
        }

        public Task<int> CountReviewsAsync(Guid productId, CancellationToken ct = default)
        {
            return _db.ProductReviews
                .AsNoTracking()
                .CountAsync(x => x.ProductId == productId, ct);
        }

        public Task<List<ReviewDto>> GetReviewsPageAsync(Guid productId, string? sort, int skip, int take, CancellationToken ct = default)
        {
            var query = BuildReviewDtoQuery(productId);
            query = ApplyReviewSort(query, sort);

            return query
                .Skip(skip)
                .Take(take)
                .ToListAsync(ct);
        }


        // Helpers Review
        private IQueryable<ReviewDto> BuildReviewDtoQuery(Guid productId, Guid? userId = null)
        {
            var reviewsQuery = _db.ProductReviews.AsNoTracking().Where(x => x.ProductId == productId);

            if (userId != null)
                reviewsQuery = reviewsQuery.Where(x => x.UserId == userId.Value);

            return reviewsQuery
                .Select(review => new ReviewDto
                {
                    Id = review.Id,
                    Rating = _db.ProductRatings
                        .Where(r => r.ProductId == review.ProductId && r.UserId == review.UserId)
                        .Select(r => r.Value)
                        .FirstOrDefault(),

                    Title = review.Title,
                    Text = review.Text,
                    AuthorName = review.User.FirstName + " " + review.User.LastName,
                    CreatedAt = review.CreatedAt,
                    UpdatedAt = review.UpdatedAt
                });
        }

        private static IQueryable<ReviewDto> ApplyReviewSort(IQueryable<ReviewDto> query, string? sort)
        {
            if (string.IsNullOrWhiteSpace(sort))
                sort = "top";
            else
                sort = sort.Trim().ToLowerInvariant();

            return sort switch
            {
                "recent" => query
                    .OrderByDescending(x => x.CreatedAt)
                    .ThenByDescending(x => x.Id),

                "top" => query
                    .OrderByDescending(x => x.Rating)
                    .ThenByDescending(x => x.CreatedAt)
                    .ThenByDescending(x => x.Id),

                _ => query
                    .OrderByDescending(x => x.Rating)
                    .ThenByDescending(x => x.CreatedAt)
                    .ThenByDescending(x => x.Id)
            };
        }

        public Task<Dictionary<Guid, decimal>> GetFinalPricesAsync(Guid[] productIds, DateTime nowUtc)
        {
            if (productIds.Length == 0)
                return Task.FromResult(new Dictionary<Guid, decimal>());

            return _db.Products.AsNoTracking().Where(p => productIds.Contains(p.Id))
                .WithFinalPrice(_db.Discounts, nowUtc)
                .Select(row => new { row.Product.Id, row.FinalPrice })
                .ToDictionaryAsync(row => row.Id, row => row.FinalPrice);
        }

        public Task<List<Product>> GetProductsForUpdateAsync(Guid[] productIds)
        {
            return _db.Products
                .FromSqlRaw("SELECT * FROM [AMZN].[Products] WITH (UPDLOCK, ROWLOCK)")
                .Where(p => productIds.Contains(p.Id))
                .ToListAsync();
        }
    }
}
