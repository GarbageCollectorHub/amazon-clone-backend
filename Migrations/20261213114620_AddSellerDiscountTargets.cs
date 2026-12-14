using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AMZN.Migrations
{
    /// <inheritdoc />
    public partial class AddSellerDiscountTargets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "ProductTitle",
                schema: "AMZN",
                table: "Discounts",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AddColumn<Guid>(
                name: "CategoryId",
                schema: "AMZN",
                table: "Discounts",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ProductId",
                schema: "AMZN",
                table: "Discounts",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SellerId",
                schema: "AMZN",
                table: "Discounts",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Discounts_CategoryId",
                schema: "AMZN",
                table: "Discounts",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_Discounts_ProductId",
                schema: "AMZN",
                table: "Discounts",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_Discounts_SellerId",
                schema: "AMZN",
                table: "Discounts",
                column: "SellerId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Discount_SellerTerms",
                schema: "AMZN",
                table: "Discounts",
                sql: "[SellerId] IS NULL OR ([StartDate] < [EndDate] AND [DiscountPercent] BETWEEN 1 AND 99)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Discount_Target",
                schema: "AMZN",
                table: "Discounts",
                sql: "([SellerId] IS NULL AND [ProductId] IS NULL AND [CategoryId] IS NULL AND [ProductTitle] IS NOT NULL) OR ([SellerId] IS NOT NULL AND (([ProductId] IS NOT NULL AND [CategoryId] IS NULL) OR ([ProductId] IS NULL AND [CategoryId] IS NOT NULL)))");

            migrationBuilder.AddForeignKey(
                name: "FK_Discounts_Categories_CategoryId",
                schema: "AMZN",
                table: "Discounts",
                column: "CategoryId",
                principalSchema: "AMZN",
                principalTable: "Categories",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Discounts_Products_ProductId",
                schema: "AMZN",
                table: "Discounts",
                column: "ProductId",
                principalSchema: "AMZN",
                principalTable: "Products",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Discounts_Users_SellerId",
                schema: "AMZN",
                table: "Discounts",
                column: "SellerId",
                principalSchema: "AMZN",
                principalTable: "Users",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // В старой схеме скидка не привязана к продавцу. Откат не должен стирать эту привязку
            // и превращать скидку на товары одного продавца в общую.
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [AMZN].[Discounts] WHERE [SellerId] IS NOT NULL)
                    THROW 50001, 'Cannot roll back while seller discounts exist.', 1;
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_Discounts_Categories_CategoryId",
                schema: "AMZN",
                table: "Discounts");

            migrationBuilder.DropForeignKey(
                name: "FK_Discounts_Products_ProductId",
                schema: "AMZN",
                table: "Discounts");

            migrationBuilder.DropForeignKey(
                name: "FK_Discounts_Users_SellerId",
                schema: "AMZN",
                table: "Discounts");

            migrationBuilder.DropIndex(
                name: "IX_Discounts_CategoryId",
                schema: "AMZN",
                table: "Discounts");

            migrationBuilder.DropIndex(
                name: "IX_Discounts_ProductId",
                schema: "AMZN",
                table: "Discounts");

            migrationBuilder.DropIndex(
                name: "IX_Discounts_SellerId",
                schema: "AMZN",
                table: "Discounts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Discount_SellerTerms",
                schema: "AMZN",
                table: "Discounts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Discount_Target",
                schema: "AMZN",
                table: "Discounts");

            migrationBuilder.DropColumn(
                name: "CategoryId",
                schema: "AMZN",
                table: "Discounts");

            migrationBuilder.DropColumn(
                name: "ProductId",
                schema: "AMZN",
                table: "Discounts");

            migrationBuilder.DropColumn(
                name: "SellerId",
                schema: "AMZN",
                table: "Discounts");

            migrationBuilder.AlterColumn<string>(
                name: "ProductTitle",
                schema: "AMZN",
                table: "Discounts",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);
        }
    }
}
