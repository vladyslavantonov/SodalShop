# Phase 2B public hardware catalog

## Scope

Phase 2B builds on the product, brand, category, definition and typed value tables from Phase 2A. The EF model matches the Phase 2A migration snapshot. The work started on clean `main` at `f962092`. The catalog and comparison use the existing MVC application, PostgreSQL, pricing service and session middleware.

## Catalog query

`HomeController.Index` passes the GET query string to `CatalogQueryService`. The service starts with an `AsNoTracking` query over non-archived products, then composes the base predicates, search and specification predicates. It counts the filtered result and runs a second SQL query for the requested page with a card projection. Only the page's products are materialized. Catalog cards show a stored image where available, brand, price and discount, availability, Details, cart and comparison actions. The sidebar submits to the same GET endpoint.

Category and brand match by ID. Availability can be any, available or unavailable. The existing sale filter still selects products with a positive discount and combines with category and the other filters. Minimum and maximum prices are inclusive and apply to the rounded effective UAH unit price. A range whose minimum exceeds its maximum returns an empty result.

Selecting a category loads its definitions with `IsFilterable = true` in sort-order, name and ID order. The catalog applies only query keys whose definition and data type match that metadata. Text choices are distinct values from non-archived products in the selected category, including unavailable products. The choices stay stable as other filters change. Text choices use exact stored values and combine with OR within a definition. Number bounds are inclusive and can be used individually. Boolean Yes and No require a stored true and false, respectively. Any applies no predicate. A missing value fails an active specification filter. Different definitions combine with AND, using one SQL `EXISTS` predicate per active definition.

## Query string

The sidebar starts at page 1 when submitted. Pagination rebuilds links from the applied filters, preserving repeated Text parameters and encoding special characters. The header's global search starts a fresh catalog query. Use the sidebar search to refine a filtered catalog.

| Parameter | Values |
| --- | --- |
| `categoryId`, `brandId` | Positive integer IDs. An absent ID means any. A valid ID that matches no products returns zero results. |
| `searchString` | Trimmed substring matched case-insensitively against product name, SKU or brand name. |
| `minPrice`, `maxPrice` | Nonnegative decimals with a dot, in UAH. Either bound can be omitted. |
| `available` | `true`, `false` or omitted for any. |
| `showSales` | `true` for products with a discount. |
| `sort` | Blank for default, `price-asc`, `price-desc`, `name-asc`, `name-desc`. |
| `text.<id>` | One parameter per selected value for the Text definition ID. |
| `min.<id>`, `max.<id>` | Inclusive decimal bounds for the Number definition ID. |
| `bool.<id>` | `true`, `false` or omitted for any, for the Boolean definition ID. |
| `page` | One-based integer. Invalid, zero, negative and overflowing values use page 1. A valid page above the last page uses the last page. |

Blank and malformed numeric or Boolean filters are ignored. Technical keys for other categories, non-filterable definitions or mismatched types are ignored. With no category, only the base filters apply.

## Price, search and ordering

`ProductPricingService.QueryPrices` projects the base price times the remainder of the discount percentage times the exact decimal factor `0.01`. Multiplication keeps all four fractional digits of the intermediate result, including on values near the `numeric(18,2)` column limit. Npgsql translates `Math.Round(decimal, 2)` in the projection to PostgreSQL's numeric `round(value, 2)`. PostgreSQL numeric midpoint rounding matches Phase 1C's `Money.Round` away from zero. The calculated column is used for comparisons, ordering and display. The .NET pricing service still prices Details, cart and checkout. PostgreSQL tests compare the SQL result directly with that service, including exact inclusive bounds and midpoint and near-midpoint cases.

Search uses PostgreSQL `ILIKE` with literal percent, underscore and backslash escaped. Products with missing SKU or brand can still match by name. Name ordering follows the database collation. Default ordering uses product ID ascending. Every named sort uses ID ascending to break ties. PostgreSQL performs ordering and returns 12 products per page with offset and limit. An empty result has no pager.

## Comparison

The public `ComparisonController` uses the existing session store under `Catalog.Comparison`. The session contains up to four distinct product IDs in add order. Add, Remove and Clear are antiforgery-protected POST actions. Add preserves the local catalog or Details URL when it was invoked from one of those pages. Logout clears the comparison key along with the existing cart and checkout keys.

The service reloads current product data and uses the first surviving product's current category. Missing, archived or out-of-category selections are omitted. The next Add persists the surviving selection before applying the new request. GET is read-only. If an omitted product is restored or moved back before the selection is updated, it can appear again. Unavailable products can be compared and show their availability explicitly.

The table shows Brand, SKU, effective price and availability, then the category's `IsComparable` definitions ordered by sort order, name and ID. It displays units and uses an em dash for missing values. Stored false displays as No. The metadata and selected typed values are loaded in batches. There is no comparison database table.

## Demo data

`phase-2b-demo.sql` is an explicit PostgreSQL script for a disposable demo database or restored copy that already has the Phase 2A schema. It adds 26 synthetic products, four brands, and eight categories prefixed with `Demo - `. The 24 definitions exercise Text, Number and Boolean filters and comparisons. The fixtures include availability differences, discounts and an intentionally missing Boolean. Demo cards use the standard image placeholder. The script has no startup or deployment hook.

Run from the repository root. Substitute the connection target for your disposable database and use your usual PostgreSQL authentication mechanism. The transaction and stop-on-error options are required.

```powershell
$phase2bPsql = 'C:/Program Files/PostgreSQL/16/bin/psql.exe'
& $phase2bPsql -X --dbname 'host=127.0.0.1 port=5432 dbname=sodal_phase2b_demo user=demo_operator' --single-transaction --set ON_ERROR_STOP=1 --file docs/phase-2b-demo.sql
```

The script locks the category and definition tables against concurrent writes while resolving references. It aborts if a demo category name is ambiguous or an existing demo definition has an incompatible type or unit. It reuses the Phase 2A normalized unique keys for brands, category-scoped definitions and SKUs. It inserts specifications only for newly inserted products. Reserved demo SKUs that are already present keep their prices, specifications, category and archive state. Run the script on a freshly migrated database for a predictable demo.

## Performance and limitations

The catalog uses projected lookups for categories and brands, one category metadata query and one distinct Text options query when needed. It does not use Includes or per-product lookups. Availability, search, effective price, technical predicates, ordering and pagination run in SQL. Comparison has a bounded product query plus batched rows and values.

Substring search and calculated price ordering can scan or sort matching rows with the current indexes. Text choices are not faceted counts and there is no cross-category technical filter. PostgreSQL collation controls case matching and name ordering. Search has no stemming, accent folding or transliteration. Count and page queries can observe catalog edits between statements. Comparison uses the existing in-memory ASP.NET Core session with its 30-minute idle timeout and last-write-wins behavior for concurrent mutations. There are no inventory counts or reservations, payment integrations, email, invoices, reviews, wishlists, recommendations, distributed cache, external search or project-wide design changes in this phase.

## Automated and runtime validation

Run the guarded PostgreSQL test setup in [Phase 2A](phase-2a.md#reproduce-the-isolated-postgresql-tests). Its `SODAL_TEST_CONNECTION` must point to the dedicated disposable test database. Keep that database separate from the demo database. The seed test executes the real script twice under a rolled-back test transaction.

```powershell
dotnet restore SodaL-coursework.sln
dotnet build SodaL-coursework.sln
dotnet test SodaL-coursework.sln
git diff --check
git status
git diff --stat
```

Restore and build succeeded with zero warnings and errors. The full PostgreSQL-enabled suite passed 101 tests, including 95 prior tests and six new integration tests covering effective prices, combined and scoped specification filters, archived exclusion, search, sort and pagination, comparison and demo idempotency. With no test connection the PostgreSQL cases are skipped. EF reported no pending model changes.

On a separate disposable PostgreSQL database, the documented psql invocation inserted the demo fixtures on the first run and zero persistent rows on the second. HTTP smoke verification covered form and pager rendering, comparison add/duplicate/category/limit/remove/clear, antiforgery rejection, legacy Details and cart, discounted guest checkout, a checkout retry, and confirmation isolation between sessions. Browser visual acceptance and testing against the user's restored data remain manual.

The existing authorization is Admin-only for catalog administration and Admin-or-Manager for order management. The Phase 2B brief described Admin as catalog-management only. The repository's existing order permissions were preserved to avoid a role regression.

## Manual acceptance checklist

1. Restore a disposable database copy or create an empty disposable database. Follow [Phase 2A](phase-2a.md) to bring it to `20261107212804_HardwareCatalogFoundation`. Set `ConnectionStrings__DefaultConnection` to that disposable target before starting the app.
2. Run the documented demo command twice. Verify 26 products with SKUs starting `P2B-DEMO-`, eight `Demo - ` categories, four demo brands, 24 demo definitions and 77 specification values. If a legacy product is present, check that it retains its data. The second run should insert zero persistent rows.
3. Open the catalog. Apply **Demo - Graphics Cards** using the sidebar. Check that the five demo cards display prices, availability, Details and comparison actions, and that **Cygnus Peak 16** has a disabled cart button. Apply **Demo Aster** as the brand. Expect **Aster Arc 8** and **Aster Arc 12**. Clear the brand and choose unavailable. Expect only **Cygnus Peak 16**.
4. In that category, set availability to available, choose **GDDR6** and **GDDR7**, enter VRAM **12** to **16**, and set **Dual BIOS** to No. Expect only **Boreal Nova 12**. Set Dual BIOS to Any. Expect **Aster Arc 12** and **Boreal Nova 12**. Reset the sidebar. Check that the technical controls disappear until a category is reapplied. Switch to **Demo - Processors** and check that its definitions replace the graphics-card controls.
5. Search for `boreal nova`, `p2b-demo-gpu-03` and `demo boreal` separately. Expect the name, SKU and brand matches respectively. Narrow the brand search to graphics cards with the sidebar and expect only **Boreal Nova 12**. In graphics cards, check both name directions and both price directions. For price ascending, expect Aster Arc 8, Aster Arc 12, Boreal Nova 12, Cygnus Peak 16, then Delta Edge 16. Check the default order is stable across refreshes.
6. Reset, search `P2B-DEMO-MOU-01` and set both price bounds to `5.01`. Expect **Cygnus Pointer Mini**, with base price 10.01 and discount 50%. Clear the lower bound and change the upper bound to `5.00`. Expect zero results. Try the sale-only checkbox and verify the full-price demo cards are excluded.
7. Open `/?searchString=P2B-DEMO&sort=price-asc` and follow Next and Previous. Expect 12, 12 and 2 cards over the three pages and preservation of search and sort. Add `available=true` and expect 12 and 10 cards, with availability preserved in pager links. Try `page=0`, `page=-5`, `page=bogus` and `page=2147483648` for page 1. Try `page=99999` for the last page.
8. Reset and add **Aster Arc 8** and **Delta Edge 16** to comparison. Add Aster Arc 8 again, then try adding **Aster Core 6** from Processors. Expect rejection in each case and the original two columns. Add **Cygnus Peak 16** and **Boreal Nova 12**, then try **Aster Arc 12** as a fifth. Expect four columns and a limit message. Verify Brand, SKU, effective price, availability, Memory Type, VRAM with GB and Dual BIOS. Delta's Dual BIOS should show an em dash. Remove one product, then clear. A separate browser session should start empty.
9. Add Aster Arc 8 again. As Admin, archive it. Check it disappears from the public list and comparison and that its Details returns 404 for a guest. Rerun the demo script and confirm it stays archived. Restore it through Admin and verify the card, Details and cart eligibility return.
10. As Admin, create an available product named **Legacy Checkout Test** with a blank Brand, SKU and specifications, price `1234.00` and discount `35`. As a guest, find it by name, open Details and add it to the cart. Verify `802.10` through checkout and confirmation, using dummy payment fields. Resubmit the same request with the same checkout token and verify one order with the same confirmation. In a different guest session the confirmation URL should return 404.
11. Reprice and rename the test product in Admin. Open the saved order and confirm the original name, unit price, quantity and total are retained. As Manager verify order access and denial of catalog administration. As Admin verify catalog access and existing order access. As a guest verify staff pages are challenged and a comparison POST without antiforgery fails with 400.
12. Run the validation commands and review the working tree. Phase 2B requires no database migration.

## File manifest

| Area | Modified files | Added files |
| --- | --- | --- |
| Catalog | `Controllers/HomeController.cs`, `Services/CatalogSpecifications.cs`, `Services/ProductPricingService.cs`, `Views/Home/Index.cshtml`, `Views/Home/Details.cshtml` | `Services/CatalogQueryService.cs`, `ViewModels/CatalogQuery.cs`, `ViewModels/CatalogPage.cs` |
| Comparison and wiring | `Program.cs`, `Areas/Identity/Pages/Account/Logout.cshtml.cs` | `Controllers/ComparisonController.cs`, `Extensions/ComparisonSession.cs`, `Services/ComparisonService.cs`, `ViewModels/ComparisonPage.cs`, `Views/Comparison/Index.cshtml`, `Views/Shared/_ComparisonMessage.cshtml` |
| Tests | `SodalShop.Tests/CatalogPostgresTests.cs`, `SodalShop.Tests/SodalShop.Tests.csproj` | `SodalShop.Tests/PublicCatalogPostgresTests.cs` |
| Documentation and fixtures | | `docs/phase-2b.md`, `docs/phase-2b-demo.sql` |

App paths are relative to `SodaL-coursework/`.
