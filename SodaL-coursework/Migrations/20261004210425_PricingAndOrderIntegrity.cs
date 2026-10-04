using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SodaL_coursework.Migrations
{
    /// <inheritdoc />
    public partial class PricingAndOrderIntegrity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Reject unknown/inconsistent historical data before changing precision or statuses.
            // Never silently round historical prices, repair totals, or guess an unknown status.
            migrationBuilder.Sql("""
                LOCK TABLE "Products", "OrderItems", "Orders", "AspNetUsers" IN SHARE ROW EXCLUSIVE MODE;
                DO $guard$
                BEGIN
                    IF EXISTS (SELECT 1 FROM "Orders" WHERE "Status" NOT IN ('New', 'Нове', 'Processing', 'Completed', 'Cancelled')) THEN
                        RAISE EXCEPTION 'Phase 1C stopped: unknown legacy Order.Status. Inspect distinct statuses and agree an explicit mapping.';
                    END IF;
                    IF EXISTS (SELECT 1 FROM "Products" WHERE "Price" < 0 OR "Price" >= 10000000000000000
                        OR "Price" <> round("Price", 2) OR "DiscountPercent" NOT BETWEEN 0 AND 100) THEN
                        RAISE EXCEPTION 'Phase 1C stopped: invalid or non-cent Product price/discount. Review affected rows without discarding data.';
                    END IF;
                    IF EXISTS (SELECT 1 FROM "OrderItems" WHERE "Quantity" <= 0 OR "PriceAtTimeOfOrder" < 0
                        OR "PriceAtTimeOfOrder" >= 10000000000000000 OR "PriceAtTimeOfOrder" <> round("PriceAtTimeOfOrder", 2)) THEN
                        RAISE EXCEPTION 'Phase 1C stopped: invalid or non-cent historical order line. Review affected rows without discarding data.';
                    END IF;
                    IF EXISTS (SELECT 1 FROM "Orders" o WHERE o."TotalAmount" < 0 OR o."TotalAmount" >= 10000000000000000
                        OR o."TotalAmount" <> round(o."TotalAmount", 2)
                        OR o."TotalAmount" <> COALESCE((SELECT sum(i."PriceAtTimeOfOrder" * i."Quantity") FROM "OrderItems" i WHERE i."OrderId" = o."Id"), 0)) THEN
                        RAISE EXCEPTION 'Phase 1C stopped: historical order total differs from its lines or cannot fit numeric(18,2). Review before migrating.';
                    END IF;
                    IF EXISTS (SELECT 1 FROM "OrderItems" i LEFT JOIN "Products" p ON p."Id" = i."ProductId" WHERE p."Id" IS NULL) THEN
                        RAISE EXCEPTION 'Phase 1C stopped: an order line has no product for snapshot backfill.';
                    END IF;
                END
                $guard$;
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_OrderItems_Products_ProductId",
                table: "OrderItems");

            migrationBuilder.DropForeignKey(
                name: "FK_Products_Categories_CategoryId",
                table: "Products");

            migrationBuilder.AlterColumn<decimal>(
                name: "Price",
                table: "Products",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric");

            migrationBuilder.AddColumn<bool>(
                name: "IsArchived",
                table: "Products",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AlterColumn<decimal>(
                name: "TotalAmount",
                table: "Orders",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric");

            migrationBuilder.AddColumn<string>(
                name: "CheckoutToken",
                table: "Orders",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LegacyUserReference",
                table: "Orders",
                type: "text",
                nullable: true);

            migrationBuilder.AlterColumn<decimal>(
                name: "PriceAtTimeOfOrder",
                table: "OrderItems",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric");

            migrationBuilder.AddColumn<string>(
                name: "ProductNameSnapshot",
                table: "OrderItems",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.Sql("""
                UPDATE "OrderItems" i SET "ProductNameSnapshot" = p."Name" FROM "Products" p WHERE p."Id" = i."ProductId";
                UPDATE "Orders" SET "Status" = 'New' WHERE "Status" = 'Нове';

                -- IDs take precedence. Preserve every converted/unmatched original reference.
                UPDATE "Orders" o SET "LegacyUserReference" = o."UserId"
                WHERE o."UserId" IS NOT NULL AND NOT EXISTS (SELECT 1 FROM "AspNetUsers" u WHERE u."Id" = o."UserId");
                UPDATE "Orders" o SET "UserId" = (
                    SELECT CASE WHEN count(*) = 1 THEN min(u."Id") ELSE NULL END
                    FROM "AspNetUsers" u
                    WHERE lower(u."UserName") = lower(o."LegacyUserReference") OR lower(u."Email") = lower(o."LegacyUserReference")
                ) WHERE o."LegacyUserReference" IS NOT NULL;
                """);





            migrationBuilder.AddCheckConstraint(
                name: "CK_Products_Discount",
                table: "Products",
                sql: "\"DiscountPercent\" BETWEEN 0 AND 100");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Products_Price",
                table: "Products",
                sql: "\"Price\" >= 0");

            migrationBuilder.CreateIndex(
                name: "IX_Orders_CheckoutToken",
                table: "Orders",
                column: "CheckoutToken",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Orders_UserId",
                table: "Orders",
                column: "UserId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Orders_Status",
                table: "Orders",
                sql: "\"Status\" IN ('New', 'Processing', 'Completed', 'Cancelled')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Orders_Total",
                table: "Orders",
                sql: "\"TotalAmount\" >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_OrderItems_Price",
                table: "OrderItems",
                sql: "\"PriceAtTimeOfOrder\" >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_OrderItems_Quantity",
                table: "OrderItems",
                sql: "\"Quantity\" > 0");

            migrationBuilder.AddForeignKey(
                name: "FK_OrderItems_Products_ProductId",
                table: "OrderItems",
                column: "ProductId",
                principalTable: "Products",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Orders_AspNetUsers_UserId",
                table: "Orders",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Products_Categories_CategoryId",
                table: "Products",
                column: "CategoryId",
                principalTable: "Categories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_OrderItems_Products_ProductId",
                table: "OrderItems");

            migrationBuilder.DropForeignKey(
                name: "FK_Orders_AspNetUsers_UserId",
                table: "Orders");

            // Restore exact legacy reference text before removing its preservation column.
            migrationBuilder.Sql("""
                UPDATE "Orders" SET "UserId" = "LegacyUserReference" WHERE "LegacyUserReference" IS NOT NULL;
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_Products_Categories_CategoryId",
                table: "Products");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Products_Discount",
                table: "Products");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Products_Price",
                table: "Products");

            migrationBuilder.DropIndex(
                name: "IX_Orders_CheckoutToken",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_Orders_UserId",
                table: "Orders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Orders_Status",
                table: "Orders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Orders_Total",
                table: "Orders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_OrderItems_Price",
                table: "OrderItems");

            migrationBuilder.DropCheckConstraint(
                name: "CK_OrderItems_Quantity",
                table: "OrderItems");

            migrationBuilder.DropColumn(
                name: "IsArchived",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "CheckoutToken",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "LegacyUserReference",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "ProductNameSnapshot",
                table: "OrderItems");

            migrationBuilder.AlterColumn<decimal>(
                name: "Price",
                table: "Products",
                type: "numeric",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(18,2)",
                oldPrecision: 18,
                oldScale: 2);

            migrationBuilder.AlterColumn<decimal>(
                name: "TotalAmount",
                table: "Orders",
                type: "numeric",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(18,2)",
                oldPrecision: 18,
                oldScale: 2);

            migrationBuilder.AlterColumn<decimal>(
                name: "PriceAtTimeOfOrder",
                table: "OrderItems",
                type: "numeric",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(18,2)",
                oldPrecision: 18,
                oldScale: 2);





            migrationBuilder.AddForeignKey(
                name: "FK_OrderItems_Products_ProductId",
                table: "OrderItems",
                column: "ProductId",
                principalTable: "Products",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Products_Categories_CategoryId",
                table: "Products",
                column: "CategoryId",
                principalTable: "Categories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
