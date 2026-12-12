using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AMZN.Migrations
{
    public partial class RenamePromotionsToDiscounts : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameTable(name: "Promotions", schema: "AMZN", newName: "Discounts", newSchema: "AMZN");
            migrationBuilder.RenameTable(name: "ProductPromotions", schema: "AMZN", newName: "ProductDiscounts", newSchema: "AMZN");
            migrationBuilder.RenameTable(name: "CategoryPromotions", schema: "AMZN", newName: "CategoryDiscounts", newSchema: "AMZN");

            migrationBuilder.RenameColumn(name: "PromotionId", schema: "AMZN", table: "ProductDiscounts", newName: "DiscountId");
            migrationBuilder.RenameColumn(name: "PromotionId", schema: "AMZN", table: "CategoryDiscounts", newName: "DiscountId");

            migrationBuilder.RenameIndex(name: "IX_ProductPromotions_PromotionId", schema: "AMZN", table: "ProductDiscounts", newName: "IX_ProductDiscounts_DiscountId");
            migrationBuilder.RenameIndex(name: "IX_ProductPromotions_ProductId", schema: "AMZN", table: "ProductDiscounts", newName: "IX_ProductDiscounts_ProductId");
            migrationBuilder.RenameIndex(name: "IX_CategoryPromotions_PromotionId", schema: "AMZN", table: "CategoryDiscounts", newName: "IX_CategoryDiscounts_DiscountId");
            migrationBuilder.RenameIndex(name: "IX_CategoryPromotions_CategoryId", schema: "AMZN", table: "CategoryDiscounts", newName: "IX_CategoryDiscounts_CategoryId");

            migrationBuilder.Sql("EXEC sp_rename N'[AMZN].[PK_Promotions]', N'PK_Discounts', N'OBJECT';");
            migrationBuilder.Sql("EXEC sp_rename N'[AMZN].[PK_ProductPromotions]', N'PK_ProductDiscounts', N'OBJECT';");
            migrationBuilder.Sql("EXEC sp_rename N'[AMZN].[PK_CategoryPromotions]', N'PK_CategoryDiscounts', N'OBJECT';");
            migrationBuilder.Sql("EXEC sp_rename N'[AMZN].[FK_ProductPromotions_Promotions_PromotionId]', N'FK_ProductDiscounts_Discounts_DiscountId', N'OBJECT';");
            migrationBuilder.Sql("EXEC sp_rename N'[AMZN].[FK_ProductPromotions_Products_ProductId]', N'FK_ProductDiscounts_Products_ProductId', N'OBJECT';");
            migrationBuilder.Sql("EXEC sp_rename N'[AMZN].[FK_CategoryPromotions_Promotions_PromotionId]', N'FK_CategoryDiscounts_Discounts_DiscountId', N'OBJECT';");
            migrationBuilder.Sql("EXEC sp_rename N'[AMZN].[FK_CategoryPromotions_Categories_CategoryId]', N'FK_CategoryDiscounts_Categories_CategoryId', N'OBJECT';");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("EXEC sp_rename N'[AMZN].[FK_CategoryDiscounts_Categories_CategoryId]', N'FK_CategoryPromotions_Categories_CategoryId', N'OBJECT';");
            migrationBuilder.Sql("EXEC sp_rename N'[AMZN].[FK_CategoryDiscounts_Discounts_DiscountId]', N'FK_CategoryPromotions_Promotions_PromotionId', N'OBJECT';");
            migrationBuilder.Sql("EXEC sp_rename N'[AMZN].[FK_ProductDiscounts_Products_ProductId]', N'FK_ProductPromotions_Products_ProductId', N'OBJECT';");
            migrationBuilder.Sql("EXEC sp_rename N'[AMZN].[FK_ProductDiscounts_Discounts_DiscountId]', N'FK_ProductPromotions_Promotions_PromotionId', N'OBJECT';");
            migrationBuilder.Sql("EXEC sp_rename N'[AMZN].[PK_CategoryDiscounts]', N'PK_CategoryPromotions', N'OBJECT';");
            migrationBuilder.Sql("EXEC sp_rename N'[AMZN].[PK_ProductDiscounts]', N'PK_ProductPromotions', N'OBJECT';");
            migrationBuilder.Sql("EXEC sp_rename N'[AMZN].[PK_Discounts]', N'PK_Promotions', N'OBJECT';");

            migrationBuilder.RenameIndex(name: "IX_CategoryDiscounts_CategoryId", schema: "AMZN", table: "CategoryDiscounts", newName: "IX_CategoryPromotions_CategoryId");
            migrationBuilder.RenameIndex(name: "IX_CategoryDiscounts_DiscountId", schema: "AMZN", table: "CategoryDiscounts", newName: "IX_CategoryPromotions_PromotionId");
            migrationBuilder.RenameIndex(name: "IX_ProductDiscounts_ProductId", schema: "AMZN", table: "ProductDiscounts", newName: "IX_ProductPromotions_ProductId");
            migrationBuilder.RenameIndex(name: "IX_ProductDiscounts_DiscountId", schema: "AMZN", table: "ProductDiscounts", newName: "IX_ProductPromotions_PromotionId");

            migrationBuilder.RenameColumn(name: "DiscountId", schema: "AMZN", table: "CategoryDiscounts", newName: "PromotionId");
            migrationBuilder.RenameColumn(name: "DiscountId", schema: "AMZN", table: "ProductDiscounts", newName: "PromotionId");

            migrationBuilder.RenameTable(name: "CategoryDiscounts", schema: "AMZN", newName: "CategoryPromotions", newSchema: "AMZN");
            migrationBuilder.RenameTable(name: "ProductDiscounts", schema: "AMZN", newName: "ProductPromotions", newSchema: "AMZN");
            migrationBuilder.RenameTable(name: "Discounts", schema: "AMZN", newName: "Promotions", newSchema: "AMZN");
        }
    }
}
