# Phase 2A — hardware catalog domain and Admin foundation

## Repository baseline and scope

The working tree was clean at `829d03a` (`Complete Phase 1C pricing and order integrity`). Recent history also contained Phase 1B (`127b928`) and the .NET 10 upgrade (`1d28b23`). No AGENTS.md was present. The solution contains the ASP.NET Core MVC/Identity/EF Core 10 application and SodalShop.Tests. All 61 existing tests passed before changes. Phase 1B/1C documentation, entities, pricing, controllers/views, tests, migration history and snapshot were inspected before implementation.

Phase 2A is implemented and ready for manual acceptance on a restored copy. No commit, push, branch change, startup seed, main-database connection, or Phase 2B implementation was performed. The main `sodal_coursework` database was not migrated or modified. Existing pricing, checkout, cart, authorization roles and historical order construction remain in place.

## Architecture and final schema

There is still **one Product entity**. Category owns specification definitions; Product owns typed specification values referencing those definitions. Brand is an independent lookup. No derived hardware product classes, JSON specifications, inventory, payment infrastructure or new architectural framework was introduced.

| Entity | New fields / behavior |
| --- | --- |
| Brand | Id, Name (required, 100 characters); Products navigation |
| Product | nullable BrandId, nullable SKU (64 characters), Brand and AttributeValues navigations; all existing fields retained |
| AttributeDefinition | Id, CategoryId, Name (required, 100), DataType, Unit (optional, 30), IsFilterable, IsComparable, SortOrder (0 through Int32.MaxValue) |
| ProductAttributeValue | Id, ProductId, AttributeDefinitionId, TextValue (nullable, 2000), NumberValue (nullable PostgreSQL numeric / C# decimal), BooleanValue (nullable PostgreSQL boolean / C# bool) |

Database-generated shadow columns `Brands.NormalizedName`, `AttributeDefinitions.NormalizedName` and `Products.NormalizedSKU` contain `lower(btrim(...))`. Unique indexes enforce case-insensitive uniqueness using PostgreSQL's database collation, including direct SQL/concurrent writes. These columns are database implementation details, never form inputs.

### Brand and SKU rules

Brand names are trimmed before persistence. Required/non-whitespace names and maximum lengths are validated by dedicated input models. Names are unique across Brands. Optional fields such as logos/websites were not added.

**BrandId and SKU remain optional for both new and edited products.** This keeps legacy edits possible without inventing brand assignments or identifiers. SKU is trimmed, whitespace-only becomes null, maximum input length is 64, and each non-null SKU is unique case-insensitively. Multiple null SKUs are allowed. Archived products continue reserving their SKU and Brand relationship. No existing product is backfilled with guessed data.

DbContext normalization covers synchronous and asynchronous SaveChanges for these catalog strings. Admin duplicate prechecks show validation errors; database uniqueness remains the concurrency guard. If a referenced record disappears or a duplicate wins a race, the form returns a validation error.

### Supported types, values and units

`AttributeDataType` is the canonical enum: Text=0, Number=1, Boolean=2. Input validation and a database check reject every other enum value.

- Text is trimmed, at most 2000 characters, and stored only in TextValue.
- Number accepts a signed decimal with a dot, at most 28 digits after leading zero removal and at most 28 fractional places. Commas, grouping, exponents, unit suffixes, NaN, overflow and excess precision are rejected. NumberValue is numeric, without a database scale that would round hardware measurements.
- Boolean uses an explicit three-choice field: unspecified, true, false. False is a meaningful persisted value, distinct from unspecified.
- All specifications are optional. Blank/whitespace removes the row; no all-null value row is created.
- Unit is optional display metadata, trimmed and length-limited. Store `12` in NumberValue and `GB` in the definition's Unit. Unit edits change the displayed label; there is no automatic unit conversion.

`CatalogSpecifications` centralizes parsing, formatting and replacement. Exactly one typed value column must be populated per persisted row (database check). Matching that column to the definition's type, and matching the definition to Product.CategoryId, are validated server-side in the product workflow. The schema intentionally avoids redundant CategoryId/DataType columns, composite FKs and cross-table triggers. **Direct SQL or future import paths must explicitly maintain these two cross-table rules.**

## Admin and Details workflows

All catalog actions require Admin, have explicit GET/POST verbs, and use dedicated input models with explicit entity mapping. Manager retains order management only. MVC's existing global AutoValidateAntiforgeryToken filter and form tag helpers protect every new mutation. There are no entity-bound POST actions.

1. Admin → Brands: list with product counts, create, edit name, delete unused brands. A used brand, including archived products, cannot be deleted.
2. Admin → Categories → Characteristics: the category is selected by its existing row. List, create and edit definitions; each definition's category is immutable. Names are unique within that category. Used definitions cannot be deleted or change DataType. Name, unit, order and flags remain editable. Remove all values explicitly first if a type really needs changing.
3. Admin → Create/Edit product: manage Brand, SKU, Name, Description, Category, ImageUrl, Price, DiscountPercent, IsAvailable and specification values. IsArchived remains controlled by the existing archive/restore POST actions.
4. Select Category and press **Завантажити характеристики категорії** (Load category specifications). This full-page POST retains the other entered product fields, clears entered specification inputs, and displays definitions for the selected category. It does not save anything. Fill the new inputs, then use Save.
5. On Save, the server reloads authoritative definitions and checks every submitted ID, duplicate, type and value. It ignores no forged foreign definition silently: invalid submissions return errors without partial writes. Metadata such as labels, units and types is never trusted from the client.
6. Category change replaces the specification set with the submitted valid values for the new category. Old incompatible rows are deleted in the same transaction as the product update. An empty set removes all old values. Historical OrderItems are untouched. A direct Save carrying old-category inputs returns validation errors; use the explicit reload first.
7. Reopening Edit reloads typed values, including false and exact decimal values. Updating the same definition updates its existing row rather than inserting a duplicate.

Product saves use a database transaction, lock the existing product FOR UPDATE before loading its values, and lock selected definitions FOR SHARE in ID order. Definition edits take FOR UPDATE before checking usage. This serializes product edits and prevents a concurrent supported definition edit from changing DataType while values are being saved. These are catalog consistency locks, not inventory reservations.

Home/Details/{id} loads Brand, Category, values and definitions without per-row queries. It shows name, image, description, Brand/SKU (or unspecified), category, availability, effective price through ProductPricingService, and specifications ordered by SortOrder, Name and ID. Legacy products have an empty-specification message. Archived Details return 404 publicly; Admin may inspect them. Catalog product names and Admin product names link to Details. The homepage layout and its existing query behavior were not redesigned.

Read-only Admin lists use AsNoTracking, includes or count projections. No cache or speculative filter indexes were introduced.

## Constraints, indexes and delete behavior

| Relationship | Delete behavior |
| --- | --- |
| Brand → Products | Restrict; controller refuses deletion if any products exist |
| Category → Products | Existing Restrict retained, including archived products |
| Category → AttributeDefinitions | Restrict; remove unused definitions explicitly before deleting category |
| AttributeDefinition → ProductAttributeValues | Restrict; no silent specification loss |
| Product → ProductAttributeValues | Cascade for physical cleanup, but application product removal remains archive-only |
| Product → OrderItems | Existing Restrict retained |
| Order → OrderItems | Existing Cascade unchanged; no order-delete endpoint added |
| Identity user → Orders | Existing Restrict retained |

New checks: nonempty/trimmed Brand.Name; optional nonempty/trimmed SKU; nonempty/trimmed definition Name; optional nonempty/trimmed Unit; supported DataType; nonnegative SortOrder; exactly one populated value column with nonblank text. Lengths and FKs are also enforced in PostgreSQL. Existing monetary/status/quantity constraints remain unchanged.

New indexes (six):

- Products.BrandId (FK lookup).
- Products.NormalizedSKU, unique (nulls remain unrestricted).
- Brands.NormalizedName, unique.
- AttributeDefinitions(CategoryId, NormalizedName), unique; its leading CategoryId also supports category lookup.
- ProductAttributeValues.AttributeDefinitionId (usage/FK lookup).
- ProductAttributeValues(ProductId, AttributeDefinitionId), unique; its leading ProductId supports product lookup.

Primary keys are additional standard indexes. No redundant standalone ProductId/CategoryId indexes were added where the composite index already covers that prefix.

## Migration and exact effects

New migration: **20261107212804_HardwareCatalogFoundation**, with its designer and updated snapshot. Every pre-existing migration and designer is unchanged. There is no unrelated Identity/schema churn.

Up creates Brands, AttributeDefinitions and ProductAttributeValues; adds nullable BrandId and SKU plus generated nullable NormalizedSKU to Products; adds the six indexes, seven check constraints and four new FKs described above; and records one migration history entry. Existing Product rows receive null Brand/SKU and retain all other data. All three new tables start empty. Existing Categories, Orders, OrderItems, Identity data, monetary columns, archive flags and historical snapshots receive no data updates. No rows are deleted and no legacy columns are narrowed or replaced.

`phase-2a-upgrade.sql` is the inspected, transactional **incremental** script from Phase 1C to Phase 2A. It is not idempotent and must only run once on a database at the expected Phase 1C migration. Prefer EF for migration locking/history management. The generated Down would discard new Phase 2A metadata/specifications; it was not run. Use a forward fix or restore an untouched backup instead of a data-losing downgrade.

### Restored-copy migration procedure

1. Keep an untouched backup of the main database and migration history. Manually restore a separate copy with a different name. Stop application traffic to that copy while upgrading.
2. Check that its latest history entry is `20261004210425_PricingAndOrderIntegrity`. Record product/order/line counts, historical names/prices/totals, categories and archive flags.
3. From the repository root, run:

```powershell
dotnet tool restore
dotnet restore SodaL-coursework.sln
dotnet build SodaL-coursework.sln

# Enter ONLY the restored disposable copy's connection string.
$phase2aCopyConnection = Read-Host 'Disposable restored-copy connection string' -AsSecureString
$env:SODAL_EF_CONNECTION = [System.Net.NetworkCredential]::new('', $phase2aCopyConnection).Password
dotnet tool run dotnet-ef database update 20261107212804_HardwareCatalogFoundation --project SodaL-coursework --no-build

# Runtime override for this terminal, only after copy migration succeeds:
$env:ConnectionStrings__DefaultConnection = $env:SODAL_EF_CONNECTION
dotnet run --project SodaL-coursework --no-build
# Stop the application before clearing its overrides:
Remove-Item Env:SODAL_EF_CONNECTION
Remove-Item Env:ConnectionStrings__DefaultConnection
Remove-Variable phase2aCopyConnection
```

Alternatively, execute the inspected incremental SQL with psql `-v ON_ERROR_STOP=1 -f docs/phase-2a-upgrade.sql`, explicitly targeting the restored copy. Do not run both upgrade methods on the same already-upgraded copy. The unchanged design-time factory defaults to unreachable loopback port 1 for offline generation and never reads runtime User Secrets.

4. Compare all recorded counts/amounts/snapshots and archive flags; check one new history entry, three empty new tables, and null Brand/SKU on legacy products. Example read-only checks:

```sql
SELECT "MigrationId" FROM "__EFMigrationsHistory" ORDER BY "MigrationId";
SELECT count(*) FROM "Products";
SELECT count(*) FROM "Orders";
SELECT count(*) FROM "OrderItems";
SELECT count(*) FROM "Products" WHERE "BrandId" IS NOT NULL OR "SKU" IS NOT NULL;
SELECT "Id", "ProductNameSnapshot", "PriceAtTimeOfOrder", "Quantity" FROM "OrderItems" ORDER BY "Id";
```

5. Complete the manual acceptance checklist below on the copy before considering an operator-managed upgrade of the main database.

### Reproduce the isolated PostgreSQL tests

The retained PostgreSQL tests opt in through SODAL_TEST_CONNECTION. They reject every host/port/database/user combination except `127.0.0.1:55434`, `sodal_phase2a_tests`, user `phase2a`. Without the variable, nine database tests are explicitly skipped; the other 86 run normally. Never point these tests at a restored real-data copy. They create synthetic fixtures and migrate a dedicated test database.

Use PostgreSQL 16 binaries. Choose a **new** empty cluster directory and a free port 55434; do not drop/recreate any existing database or stop another server. These commands create a fresh cluster, restricted to loopback, with trust authentication only for this disposable local test setup:

```powershell
$phase2aPgBin = 'C:/Program Files/PostgreSQL/16/bin'
$phase2aTestCluster = Join-Path $env:TEMP ('sodal-phase2a-' + [guid]::NewGuid().ToString('N'))
& "$phase2aPgBin/initdb.exe" -D $phase2aTestCluster -U phase2a -A trust --encoding=UTF8 --locale=C
& "$phase2aPgBin/pg_ctl.exe" -D $phase2aTestCluster -l "$phase2aTestCluster/server.log" -o '-h 127.0.0.1 -p 55434' -w start
& "$phase2aPgBin/createdb.exe" -h 127.0.0.1 -p 55434 -U phase2a sodal_phase2a_tests
$env:SODAL_TEST_CONNECTION = 'Host=127.0.0.1;Port=55434;Database=sodal_phase2a_tests;Username=phase2a'
dotnet restore SodaL-coursework.sln
dotnet build SodaL-coursework.sln
dotnet test SodaL-coursework.sln
Remove-Item Env:SODAL_TEST_CONNECTION
& "$phase2aPgBin/pg_ctl.exe" -D $phase2aTestCluster -m fast -w stop
```

On first use, the fixture migrates to Phase 1C, inserts a synthetic legacy product/order/line using that schema, then upgrades to Phase 2A. Most tests roll back their fixtures. Controller tests that own transactions explicitly clean up their synthetic catalog rows. No fixture migrates downward, drops a database, or changes the main database. The disposable files can remain for inspection.

## Verification performed

- Baseline: 61/61 tests passed before implementation.
- Added 25 pure validation/business/security-metadata cases in CatalogSpecificationTests: text/number/boolean parsing, false vs blank, precision/length boundaries, invalid enum, duplicate/foreign/unknown definitions, category replacement, existing-row update, optional SKU normalization, input validation, and explicit catalog authorization/HTTP verbs.
- Added nine opt-in PostgreSQL tests in CatalogPostgresTests: real forward migration/legacy history preservation, normalized Brand/SKU persistence and case-insensitive uniqueness, definition scope/type checks, typed controller create/edit/reopen/category replacement, archive/restore, invalid submissions with no partial writes, used/unused deletion behavior, used type-change refusal, FK restrictions, duplicate values and typed-column checks.
- Final solution restore/build succeeded with **0 warnings, 0 errors**; **95 passed, 0 failed, 0 skipped** with the dedicated test connection set. All original 61 tests remain unchanged and pass.
- EF pending-model check: none. New migration and snapshot inspected; old migration files unchanged.
- Separate PostgreSQL 16 cluster on loopback port 55434, with newly created `sodal_phase2a_tests` and `sodal_phase2a_sql` databases. The second database was migrated only to Phase 1C, given a synthetic legacy product, then upgraded by executing the actual `docs/phase-2a-upgrade.sql`. Success, preserved legacy name/price and null Brand/SKU, and expected seven-entry history were verified. No actual user database copy was used.
- Temporary HTTP smoke against this disposable cluster: synthetic Admin/Manager accounts; Brand create/duplicate error; Category/definition creation; all three specification input types; product create/reopen/Details and 1234 less 35%=802.10; used Brand/definition deletion refusal; used type-change refusal; category reload/replacement; archive/restore and public archived 404; Manager catalog GET/POST denied while Orders allowed; missing antiforgery token rejected (400); GET mutation rejected (405). One smoke-script assertion used the wrong category ID; it was corrected and the category-change check passed. No application defect was associated with that assertion.
- No visual browser review or acceptance against your actual restored data has been performed. Disposable web/server processes were stopped after verification.
- `git diff --check` passed. All changes are left uncommitted and unstaged; no files were deleted. `git diff --stat`: 11 tracked files changed, 410 insertions, 129 deletions. Including the 21 untracked new files: 32 files, 2637 insertions, 129 deletions. Git's ordinary diff stat omits untracked additions.

## Explicit manual demo procedure and acceptance checklist

Use the migrated restored copy, with trusted synthetic Admin, Manager and Customer accounts. Refresh role cookies by signing out/in after provisioning. The existing Phase 1B bootstrap procedure can provision Admin; Manager provisioning stays a trusted Identity operation.

1. As Admin open `/Admin` → Brands. Create ` MSI `; verify the list shows `MSI`. Create `msi` and then ` MSI ` again: both show a duplicate error and create no extra record. Edit the brand to `MSI Demo`, save, then restore its name to `MSI`.
2. Create category `Graphics Cards` using Admin → Categories. Open its Characteristics link. Create these definitions, with both flags checked and distinct sort orders:

   | Name | Type | Unit | SortOrder |
   | --- | --- | --- | --- |
   | VRAM | Number | GB | 10 |
   | Memory Type | Text | blank | 20 |
   | Recommended PSU | Number | W | 30 |
   | Length | Number | mm | 40 |
   | Has Wi-Fi | Boolean | blank | 50 |

3. Attempt ` vram ` in the same category: reject. Create the same name in a separate category: allowed. Reject blank names, unknown numeric DataType, negative SortOrder and Unit longer than 30 (use developer tools to bypass HTML validation where needed).
4. Open Create product. Set Name `RTX 5070 Demo`, Brand MSI, SKU ` GPU-MSI-001 `, Description `Phase 2A demo hardware`, Category Graphics Cards, Price `1234.00`, DiscountPercent `35`, an optional HTTP(S) ImageUrl, and IsAvailable checked. Click Load category specifications. Verify the other product fields remain and Text/Number/Boolean controls appear with GB/W/mm labels.
5. Enter VRAM `12`, Memory Type ` GDDR7 `, Recommended PSU `650`, Length `304`, Has Wi-Fi `false`. Save. Reopen Edit: verify all five values, including false; SKU is `GPU-MSI-001` and text is `GDDR7`. Details shows Brand, SKU, category, units, availability, ordered values and effective price `802.10`.
6. Create another product with SKU `gpu-msi-001`: reject. Blank SKU and Brand are allowed. Nonexistent BrandId/CategoryId must reject. Reject numbers `12 GB`, `1,5`, `1e3`, excessive precision and boolean `yes`; no partial product or value changes should appear.
7. Edit VRAM to `16.5`, set Wi-Fi true, clear Length and save. Reopen: updated number/boolean persist and Length is absent from Details. Save again: no duplicate rows. Change availability off/on and confirm Details/cart eligibility follows the existing rules.
8. Use developer tools to send a repeated AttributeDefinitionId or an ID from another category (even with a blank value): reject with validation errors. No saved values change. Submitted metadata/extra entity properties cannot redefine a specification or alter archive/history fields.
9. Create category `Processors` and definition `Socket`/Text. Edit the GPU product, select Processors, click Load category specifications: old entered fields disappear and Socket appears, while the stored product is unchanged until Save. Enter `AM5` and Save. Reopen and inspect Details: only Socket remains; no VRAM/PSU/Length/GDDR7 rows remain. On another test product, change category and save a completely empty specification set: old rows are removed. A direct Save that still submits old-category IDs must return an error.
10. Archive the product from `/Admin`. It disappears from the public list and public Details returns 404; Admin can still inspect/edit it. Restore it: Details and public listing work again. Specifications and IsAvailable survive archive/restore.
11. Attempt deletion of MSI while it is used by active and then archived products: refuse. Create an empty Brand, edit its name, and delete it: allowed. Brand renaming must not rewrite historical OrderItem names/prices.
12. Attempt deletion of a definition with product values: refuse. Attempt changing its DataType: refuse. Edit Name/Unit/SortOrder/flags: allowed and values are retained (units are labels, not conversion). Create an unused definition, edit it including type, then delete it: allowed.
13. Attempt category deletion with any active/archived product or definitions: refuse. Remove unused definitions explicitly, then delete a truly empty category: allowed.
14. Open several legacy products with null Brand/SKU/no values: public Details, Edit, cart and checkout continue to work. Edit without adding Brand/SKU: allowed. No migration-created fake brands or SKUs exist.
15. Compare an old order's snapshot names, quantities, line prices and total with your pre-migration record. Rename/reprice/rebrand/archive its product and change category/specifications. Both staff order history and owner/guest-authorized confirmation must keep the old snapshots and amounts. Check Phase 1C pricing, checkout idempotency and confirmation ownership using its existing checklist.
16. As Manager, request `/Admin`, Brands, Create/Edit products, Categories and AttributeDefinitions, including direct POSTs with a valid token: denied. Orders and valid order-status transitions remain allowed. As Customer/guest, catalog administration is denied/challenged. As Admin, all catalog workflows work.
17. For Brand/definition/product/category/archive mutations, omit or corrupt antiforgery tokens: reject without changes. GET requests to mutation-only routes cannot mutate. Correct validation errors and verify entered values and authoritative labels remain visible.
18. Review all repository changes and re-run restore/build/tests and `git diff --check` before committing manually. Do not apply this migration to the main database until your restored-copy acceptance succeeds.

Optional additional demonstration definitions can be entered through the same UI, without startup seeding or demo products:

| Category | Definitions (type / unit) |
| --- | --- |
| Processors | Socket Text; Cores Number; Threads Number; Base Clock Number/GHz; Boost Clock Number/GHz; TDP Number/W |
| Memory | Capacity Number/GB; Memory Type Text; Speed Number/MHz |
| Storage | Capacity Number/GB; Interface Text; Form Factor Text; Read Speed Number/MB/s; Write Speed Number/MB/s |

## Known limitations and Phase 2B boundary

Public filters, new search, sorting, pagination, comparison/session comparison and a broad seeded catalog are deferred to Phase 2B. Flags are stored as metadata only. No inventory, payments, uploads, caches or global redesign was added. Brand/SKU/specifications are optional; there are no required-per-category attributes, enum choices or physical measurement range rules beyond valid decimal representation. Category selection uses an explicit full-page reload. Used definition types cannot be converted automatically, and definition categories cannot be moved. Case-insensitive uniqueness follows the database collation; accent folding/transliteration is not implemented. Direct SQL/imports need to preserve cross-table category/type compatibility. There is no general stale-form merge UI. Integration tests are opt-in; visual and restored-real-data acceptance remain the operator's next step.

## File manifest

New files (21):

```text
SodaL-coursework/Controllers/AdminController.Catalog.cs
SodaL-coursework/Migrations/20261107212804_HardwareCatalogFoundation.cs
SodaL-coursework/Migrations/20261107212804_HardwareCatalogFoundation.Designer.cs
SodaL-coursework/Models/AttributeDataType.cs
SodaL-coursework/Models/AttributeDefinition.cs
SodaL-coursework/Models/Brand.cs
SodaL-coursework/Models/ProductAttributeValue.cs
SodaL-coursework/Services/CatalogSpecifications.cs
SodaL-coursework/ViewModels/AttributeDefinitionInput.cs
SodaL-coursework/ViewModels/BrandInput.cs
SodaL-coursework/Views/Admin/AttributeDefinitions.cshtml
SodaL-coursework/Views/Admin/Brands.cshtml
SodaL-coursework/Views/Admin/EditAttributeDefinition.cshtml
SodaL-coursework/Views/Admin/EditBrand.cshtml
SodaL-coursework/Views/Admin/_AttributeDefinitionFields.cshtml
SodaL-coursework/Views/Admin/_ProductFields.cshtml
SodaL-coursework/Views/Home/Details.cshtml
SodalShop.Tests/CatalogPostgresTests.cs
SodalShop.Tests/CatalogSpecificationTests.cs
docs/phase-2a.md
docs/phase-2a-upgrade.sql
```

Modified files (11):

```text
SodaL-coursework/Controllers/AdminController.cs
SodaL-coursework/Controllers/HomeController.cs
SodaL-coursework/Data/ApplicationDbContext.cs
SodaL-coursework/Migrations/ApplicationDbContextModelSnapshot.cs
SodaL-coursework/Models/Product.cs
SodaL-coursework/ViewModels/ProductInput.cs
SodaL-coursework/Views/Admin/Categories.cshtml
SodaL-coursework/Views/Admin/Create.cshtml
SodaL-coursework/Views/Admin/Edit.cshtml
SodaL-coursework/Views/Admin/Index.cshtml
SodaL-coursework/Views/Home/Index.cshtml
```

Deleted files: none. The only public catalog list edit is the Details link on product names. All original tests and migration/designers remain unchanged.
