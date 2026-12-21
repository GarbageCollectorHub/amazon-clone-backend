namespace AMZN.Models.Product
{
    using AMZN.DTOs.Products;
    using AMZN.Repositories.Products.Queries;

    public class MyProductsListViewModel
    {
        public List<MyProductsListItemViewModel> Products { get; set; } = new();
        public string Search { get; set; } = "";
        public string Sort { get; set; } = "newest";
        public Guid? CategoryId { get; set; }
        public Guid? BrandId { get; set; }
        public SellerStockFilter Stock { get; set; }
        public StockCounts Counts { get; set; } = new(0, 0, 0);
        public List<SellerProductFilterOption> Categories { get; set; } = new();
        public List<SellerProductFilterOption> Brands { get; set; } = new();
        public int Page { get; set; }
        public int TotalPages { get; set; }
        public int TotalItems { get; set; }

        public bool HasFilters
        {
            get
            {
                return Search.Length > 0 || CategoryId.HasValue || BrandId.HasValue || Stock != SellerStockFilter.All;
            }
        }
    }
}
