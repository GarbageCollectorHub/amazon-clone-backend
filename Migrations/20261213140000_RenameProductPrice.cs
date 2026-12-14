using Microsoft.EntityFrameworkCore.Migrations;

namespace AMZN.Migrations;

public partial class RenameProductPrice : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Do not make an applied legacy discount's temporary price permanent.
        migrationBuilder.Sql("""
            IF EXISTS (SELECT 1 FROM [AMZN].[Discounts] WHERE [SellerId] IS NULL AND [IsApplied] = 1)
                THROW 50002, 'Resolve applied legacy discounts before changing product prices.', 1;
            """);

        migrationBuilder.DropCheckConstraint(name: "CK_Product_OriginalPrice", table: "Products", schema: "AMZN");
        migrationBuilder.DropCheckConstraint(name: "CK_Product_CurrentPrice", table: "Products", schema: "AMZN");
        migrationBuilder.RenameColumn(name: "CurrentPrice", table: "Products", newName: "Price", schema: "AMZN");
        migrationBuilder.AddCheckConstraint(name: "CK_Product_Price", table: "Products", sql: "Price >= 0", schema: "AMZN");
        // Keep old optional display values in SQL for rollback. The app no longer reads or edits them.
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF EXISTS (SELECT 1 FROM [AMZN].[Products] WHERE [OriginalPrice] < [Price])
                THROW 50003, 'Resolve old display prices before reverting the product price schema.', 1;
            """);

        migrationBuilder.DropCheckConstraint(name: "CK_Product_Price", table: "Products", schema: "AMZN");
        migrationBuilder.RenameColumn(name: "Price", table: "Products", newName: "CurrentPrice", schema: "AMZN");
        migrationBuilder.AddCheckConstraint(name: "CK_Product_CurrentPrice", table: "Products", sql: "CurrentPrice >= 0", schema: "AMZN");
        migrationBuilder.AddCheckConstraint(name: "CK_Product_OriginalPrice", table: "Products",
            sql: "OriginalPrice IS NULL OR OriginalPrice >= CurrentPrice", schema: "AMZN");
    }
}
