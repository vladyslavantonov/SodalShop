START TRANSACTION;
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

ALTER TABLE "OrderItems" DROP CONSTRAINT "FK_OrderItems_Products_ProductId";

ALTER TABLE "Products" DROP CONSTRAINT "FK_Products_Categories_CategoryId";

ALTER TABLE "Products" ALTER COLUMN "Price" TYPE numeric(18,2);

ALTER TABLE "Products" ADD "IsArchived" boolean NOT NULL DEFAULT FALSE;

ALTER TABLE "Orders" ALTER COLUMN "TotalAmount" TYPE numeric(18,2);

ALTER TABLE "Orders" ADD "CheckoutToken" character varying(64);

ALTER TABLE "Orders" ADD "LegacyUserReference" text;

ALTER TABLE "OrderItems" ALTER COLUMN "PriceAtTimeOfOrder" TYPE numeric(18,2);

ALTER TABLE "OrderItems" ADD "ProductNameSnapshot" text NOT NULL DEFAULT '';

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

ALTER TABLE "Products" ADD CONSTRAINT "CK_Products_Discount" CHECK ("DiscountPercent" BETWEEN 0 AND 100);

ALTER TABLE "Products" ADD CONSTRAINT "CK_Products_Price" CHECK ("Price" >= 0);

CREATE UNIQUE INDEX "IX_Orders_CheckoutToken" ON "Orders" ("CheckoutToken");

CREATE INDEX "IX_Orders_UserId" ON "Orders" ("UserId");

ALTER TABLE "Orders" ADD CONSTRAINT "CK_Orders_Status" CHECK ("Status" IN ('New', 'Processing', 'Completed', 'Cancelled'));

ALTER TABLE "Orders" ADD CONSTRAINT "CK_Orders_Total" CHECK ("TotalAmount" >= 0);

ALTER TABLE "OrderItems" ADD CONSTRAINT "CK_OrderItems_Price" CHECK ("PriceAtTimeOfOrder" >= 0);

ALTER TABLE "OrderItems" ADD CONSTRAINT "CK_OrderItems_Quantity" CHECK ("Quantity" > 0);

ALTER TABLE "OrderItems" ADD CONSTRAINT "FK_OrderItems_Products_ProductId" FOREIGN KEY ("ProductId") REFERENCES "Products" ("Id") ON DELETE RESTRICT;

ALTER TABLE "Orders" ADD CONSTRAINT "FK_Orders_AspNetUsers_UserId" FOREIGN KEY ("UserId") REFERENCES "AspNetUsers" ("Id") ON DELETE RESTRICT;

ALTER TABLE "Products" ADD CONSTRAINT "FK_Products_Categories_CategoryId" FOREIGN KEY ("CategoryId") REFERENCES "Categories" ("Id") ON DELETE RESTRICT;

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261004210425_PricingAndOrderIntegrity', '10.0.12');

COMMIT;

