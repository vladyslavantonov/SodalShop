-- Run with psql --single-transaction --set ON_ERROR_STOP=1 against a Phase 2A demo database.
-- Protect category name resolution and definition metadata while adding specifications.
LOCK TABLE "Categories", "AttributeDefinitions" IN SHARE ROW EXCLUSIVE MODE;

CREATE TEMP TABLE sodal_demo_categories (
    name text PRIMARY KEY,
    text_name text NOT NULL,
    number_name text NOT NULL,
    unit text NOT NULL,
    boolean_name text NOT NULL
) ON COMMIT DROP;

INSERT INTO sodal_demo_categories VALUES
    ('Graphics Cards', 'Memory Type', 'VRAM', 'GB', 'Dual BIOS'),
    ('Processors', 'Socket', 'Cores', 'cores', 'Integrated Graphics'),
    ('Memory', 'Memory Type', 'Capacity', 'GB', 'ECC'),
    ('Storage', 'Interface', 'Capacity', 'GB', 'Heatsink'),
    ('Monitors', 'Panel Type', 'Refresh Rate', 'Hz', 'HDR'),
    ('Laptops', 'Processor Family', 'Memory Capacity', 'GB', 'Backlit Keyboard'),
    ('Keyboards', 'Switch Type', 'Key Count', 'keys', 'Wireless'),
    ('Mice', 'Sensor Type', 'Maximum DPI', 'DPI', 'Wireless');

CREATE TEMP TABLE sodal_demo_products (
    sku text PRIMARY KEY,
    category text NOT NULL,
    brand text NOT NULL,
    name text NOT NULL,
    price numeric(18,2) NOT NULL,
    discount integer NOT NULL,
    available boolean NOT NULL,
    text_value text NOT NULL,
    number_value numeric NOT NULL,
    boolean_value boolean
) ON COMMIT DROP;

INSERT INTO sodal_demo_products VALUES
    ('P2B-DEMO-GPU-01', 'Graphics Cards', 'Aster', 'Aster Arc 8', 12999, 10, true, 'GDDR6', 8, false),
    ('P2B-DEMO-GPU-02', 'Graphics Cards', 'Aster', 'Aster Arc 12', 17999, 20, true, 'GDDR6', 12, true),
    ('P2B-DEMO-GPU-03', 'Graphics Cards', 'Boreal', 'Boreal Nova 12', 16250, 0, true, 'GDDR7', 12, false),
    ('P2B-DEMO-GPU-04', 'Graphics Cards', 'Cygnus', 'Cygnus Peak 16', 23999, 15, false, 'GDDR7', 16, true),
    ('P2B-DEMO-GPU-05', 'Graphics Cards', 'Delta', 'Delta Edge 16', 21999, 5, true, 'GDDR6X', 16, null),
    ('P2B-DEMO-CPU-01', 'Processors', 'Aster', 'Aster Core 6', 7299, 5, true, 'AM5', 6, true),
    ('P2B-DEMO-CPU-02', 'Processors', 'Boreal', 'Boreal Work 8', 11599, 0, true, 'LGA1851', 8, true),
    ('P2B-DEMO-CPU-03', 'Processors', 'Cygnus', 'Cygnus Compute 12', 14699, 8, false, 'AM5', 12, false),
    ('P2B-DEMO-RAM-01', 'Memory', 'Delta', 'Delta Kit 16', 1899, 0, true, 'DDR4', 16, false),
    ('P2B-DEMO-RAM-02', 'Memory', 'Aster', 'Aster Kit 32', 3999, 15, true, 'DDR5', 32, false),
    ('P2B-DEMO-RAM-03', 'Memory', 'Boreal', 'Boreal Work 64', 7999, 5, true, 'DDR5', 64, true),
    ('P2B-DEMO-SSD-01', 'Storage', 'Cygnus', 'Cygnus Drive 512', 1799, 0, true, 'SATA', 512, false),
    ('P2B-DEMO-SSD-02', 'Storage', 'Delta', 'Delta Drive 1000', 2999, 15, true, 'NVMe', 1000, false),
    ('P2B-DEMO-SSD-03', 'Storage', 'Aster', 'Aster Drive 2000', 6299, 8, true, 'NVMe', 2000, true),
    ('P2B-DEMO-MON-01', 'Monitors', 'Boreal', 'Boreal View 24', 5199, 0, true, 'IPS', 75, false),
    ('P2B-DEMO-MON-02', 'Monitors', 'Cygnus', 'Cygnus View 27', 8699, 10, true, 'IPS', 165, true),
    ('P2B-DEMO-MON-03', 'Monitors', 'Delta', 'Delta View 32', 15999, 20, false, 'OLED', 240, true),
    ('P2B-DEMO-LAP-01', 'Laptops', 'Aster', 'Aster Mobile 14', 24999, 0, true, 'Ryzen 5', 16, false),
    ('P2B-DEMO-LAP-02', 'Laptops', 'Boreal', 'Boreal Mobile 15', 36999, 12, true, 'Core Ultra 5', 16, true),
    ('P2B-DEMO-LAP-03', 'Laptops', 'Cygnus', 'Cygnus Mobile 16', 49999, 5, true, 'Ryzen 7', 32, true),
    ('P2B-DEMO-KEY-01', 'Keyboards', 'Delta', 'Delta Keys 104', 999, 0, true, 'Membrane', 104, false),
    ('P2B-DEMO-KEY-02', 'Keyboards', 'Aster', 'Aster Keys 87', 2199, 10, true, 'Tactile', 87, false),
    ('P2B-DEMO-KEY-03', 'Keyboards', 'Boreal', 'Boreal Keys 68', 2999, 5, true, 'Linear', 68, true),
    ('P2B-DEMO-MOU-01', 'Mice', 'Cygnus', 'Cygnus Pointer Mini', 10.01, 50, true, 'Optical', 1200, false),
    ('P2B-DEMO-MOU-02', 'Mice', 'Delta', 'Delta Pointer Air', 1499, 0, true, 'Optical', 8000, true),
    ('P2B-DEMO-MOU-03', 'Mice', 'Aster', 'Aster Pointer Pro', 2199, 20, false, 'Laser', 16000, true);

INSERT INTO "Categories" ("Name")
SELECT 'Demo - ' || demo.name
FROM sodal_demo_categories AS demo
WHERE NOT EXISTS (SELECT 1 FROM "Categories" AS category WHERE category."Name" = 'Demo - ' || demo.name);

DO $$
BEGIN
    IF EXISTS (
        SELECT category."Name"
        FROM "Categories" AS category
        JOIN sodal_demo_categories AS demo ON category."Name" = 'Demo - ' || demo.name
        GROUP BY category."Name"
        HAVING count(*) > 1
    ) THEN
        RAISE EXCEPTION 'Ambiguous Demo - category names. No demo changes were applied.';
    END IF;
END $$;

INSERT INTO "Brands" ("Name")
SELECT DISTINCT 'Demo ' || brand FROM sodal_demo_products
ON CONFLICT ("NormalizedName") DO NOTHING;

CREATE TEMP TABLE sodal_demo_definitions ON COMMIT DROP AS
SELECT category."Id" AS category_id, definition.*
FROM sodal_demo_categories AS demo
JOIN "Categories" AS category ON category."Name" = 'Demo - ' || demo.name
CROSS JOIN LATERAL (VALUES
    (demo.text_name, 0, NULL::text, 10),
    (demo.number_name, 1, demo.unit, 20),
    (demo.boolean_name, 2, NULL::text, 30)
) AS definition(name, data_type, unit, sort_order);

INSERT INTO "AttributeDefinitions" ("CategoryId", "Name", "DataType", "Unit", "SortOrder", "IsFilterable", "IsComparable")
SELECT category_id, name, data_type, unit, sort_order, true, true
FROM sodal_demo_definitions
ON CONFLICT ("CategoryId", "NormalizedName") DO NOTHING;

DO $$
BEGIN
    IF EXISTS (
        SELECT 1
        FROM sodal_demo_definitions AS demo
        JOIN "AttributeDefinitions" AS definition
            ON definition."CategoryId" = demo.category_id AND definition."NormalizedName" = lower(demo.name)
        WHERE definition."DataType" <> demo.data_type OR definition."Unit" IS DISTINCT FROM demo.unit
    ) THEN
        RAISE EXCEPTION 'Existing demo definitions have incompatible types or units. No demo changes were applied.';
    END IF;
END $$;

WITH added AS (
    INSERT INTO "Products" ("CategoryId", "BrandId", "SKU", "Name", "Description", "Price",
                            "DiscountPercent", "IsAvailable", "IsArchived")
    SELECT category."Id", brand."Id", demo.sku, demo.name, 'Демонстраційний товар Sodal Shop.',
           demo.price, demo.discount, demo.available, false
    FROM sodal_demo_products AS demo
    JOIN "Categories" AS category ON category."Name" = 'Demo - ' || demo.category
    JOIN "Brands" AS brand ON brand."NormalizedName" = lower('Demo ' || demo.brand)
    ON CONFLICT ("NormalizedSKU") DO NOTHING
    RETURNING "Id", "CategoryId", "SKU"
)
INSERT INTO "ProductAttributeValues" ("ProductId", "AttributeDefinitionId", "TextValue", "NumberValue", "BooleanValue")
SELECT added."Id", definition."Id",
       CASE WHEN expected.data_type = 0 THEN demo.text_value END,
       CASE WHEN expected.data_type = 1 THEN demo.number_value END,
       CASE WHEN expected.data_type = 2 THEN demo.boolean_value END
FROM added
JOIN sodal_demo_products AS demo ON demo.sku = added."SKU"
JOIN sodal_demo_definitions AS expected ON expected.category_id = added."CategoryId"
JOIN "AttributeDefinitions" AS definition
    ON definition."CategoryId" = expected.category_id AND definition."NormalizedName" = lower(expected.name)
WHERE expected.data_type <> 2 OR demo.boolean_value IS NOT NULL;

DROP TABLE pg_temp.sodal_demo_definitions, pg_temp.sodal_demo_products, pg_temp.sodal_demo_categories;
