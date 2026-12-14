using AMZN.Data.Entities;
using AMZN.DTOs.Brands;
using AMZN.DTOs.Common;
using AMZN.DTOs.Products;
using AMZN.DTOs.Search;
using AMZN.Repositories.Products.Queries;

namespace AMZN.Shared.Mapping
{
    public static class ProductMapper
    {

        public static ProductCardDto ToCardDto(this PricedProduct row)
        {
            Product p = row.Product;
            return new ProductCardDto
            {
                Id = p.Id,
                Title = p.Title,
                Rating = CalcRatingHalfStep(p.RatingSum, p.RatingCount),
                Price = MapPrice(row),

                Image = new ImageUrlDto { Url = p.PrimaryImageUrl }
            };
        }

        public static ProductDetailsDto ToDetailsDto(this PricedProduct row)
        {
            Product p = row.Product;
            return new ProductDetailsDto
            {
                Id = p.Id,
                Title = p.Title,
                Description = p.Description,
                Rating = CalcRatingHalfStep(p.RatingSum, p.RatingCount),
                RatingCount = p.RatingCount,
                Price = MapPrice(row),

                StockQuantity = p.StockQuantity,
                IsInStock = p.StockQuantity > 0,

                PrimaryImage = new ImageUrlDto { Url = p.PrimaryImageUrl },

                Images = p.Images
                    .OrderBy(i => i.SortOrder)
                    .Select(x => new ImageDto { Url = x.Url, SortOrder = x.SortOrder })
                    .ToList(),

                Category = new CategoryDto
                {
                    Id = p.CategoryId,
                    Name = p.Category.Name
                },

                Brand = new BrandDto
                {
                    Id = p.BrandId,
                    Name = p.Brand.Name
                },
            };
        }

        public static SearchProductSuggestionDto ToSearchSuggestionDto(this PricedProduct row)
        {
            Product p = row.Product;
            return new SearchProductSuggestionDto
            {
                Id = p.Id,
                Title = p.Title,
                Price = MapPrice(row),
                Image = new ImageUrlDto
                {
                    Url = p.PrimaryImageUrl
                },
                BrandName = p.Brand.Name,
                CategoryName = p.Category.Name
            };
        }

        public static BrandDto ToBrandDto(this Brand b)
        {
            return new BrandDto
            {
                Id = b.Id,
                Name = b.Name
            };
        }

        // округляет средний рейтинг до 0.5 для UI звезд
        public static decimal CalcRatingHalfStep(int sum, int count)
        {
            if (count <= 0) 
                return 0m;

            decimal avg = (decimal)sum / count;
            return Math.Round(avg * 2m, MidpointRounding.AwayFromZero) / 2m;
        }

        private static PriceDto MapPrice(PricedProduct row)
        {
            return new PriceDto { Current = row.FinalPrice, Original = row.Product.Price };
        }


    }
}
