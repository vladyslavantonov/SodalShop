# Phase 1C: pricing and order integrity

## Scope and pricing

The application remains a single MVC application using UAH, Identity and PostgreSQL. No inventory, hardware catalog, real payment, email or UI redesign was introduced.

ProductPricingService is the only discount implementation: decimal base price × (100 − discount percentage) / 100. Money.Round uses two decimal places and MidpointRounding.AwayFromZero. Round the effective unit price first, multiply that same unit price by quantity, then sum the rounded line totals. Product edits round the submitted base price to cents before saving. Monetary columns are numeric(18,2), allowing 16 digits before the decimal point. Phase 1B product input bounds and cart quantity limit 1–100 remain.

Examples: 1234.00 less 35% = 802.10; 1.00 less 99% = 0.01; 10.01 less 50% = 5.01 per unit, or 15.03 for three units.

CartPricingService reloads current product name/image/price/discount/availability/archive state for cart and checkout displays. Session stores product IDs and quantities plus nonauthoritative display cache. Unknown products remain removable and are shown with zero price and an unavailable message. GET display does not rewrite the session cart. Checkout does not accept items, prices or totals from the browser/session cache: it reloads products independently and builds new historical lines and their total from the pricing service. The final price is the current price at submission, which can differ from an earlier page display.

## Checkout, confirmation and transactions

Checkout GET issues/reuses a cryptographically random 256-bit token bound in server session to the current user (or guest), product/quantity fingerprint and cart revision. Every cart mutation creates a new revision, so even rebuilding the same cart invalidates an old pending checkout. Up to 20 issued attempts are retained within the existing session lifetime.

Order.CheckoutToken is nullable for legacy orders and has a unique PostgreSQL index. POST must present a token previously issued to that session/identity. A successful retry resolves the existing order before reading the cleared cart or repeated customer fields. A concurrent duplicate is resolved after PostgreSQL rejects the duplicate unique token. A retry cannot clear a newer cart revision. Expired/evicted session proofs are rejected rather than creating another order. This protects duplicate requests with the same checkout token; it is not deduplication of separate intentional purchases with different tokens.

Checkout reads/locks the relevant product rows FOR SHARE inside a database transaction, checks existence/archive/availability/quantity, and constructs OrderItems with current product-name snapshots and effective unit prices. Those shared locks prevent concurrent price/name/archive updates until this checkout commits. They are catalog consistency locks, not stock reservations. Order, lines, total and token are committed together. Validation failures roll back without creating a partial order and retain the cart.

Order.TotalAmount is computed with Money.OrderTotal from the exact line prices/quantities that are persisted. numeric(18,2) does not round those already rounded unit prices again. Existing endpoint behavior exposes no order-line/total editing. The database checks enforce nonnegative amounts; the aggregate equality is enforced by order construction, not a cross-table database trigger. Future line editing must maintain/revalidate the aggregate invariant.

Confirmation loads a real order and its historical lines. Authenticated access requires matching Identity user ID or Admin/Manager. Guests require an issued session proof matching the order's token and guest ownership; guessing an ID or using another session returns 404. No guest access token appears in the URL. Guest access is temporary and ends with proof expiry/logout. Logout clears cart, revision and checkout-attempt keys only.

## History, deletion and statuses

OrderItem.ProductNameSnapshot and PriceAtTimeOfOrder are independent of later catalog edits. Existing name snapshots are backfilled from the product name at migration time: the original name before any past rename cannot be recovered. Historical prices/totals are preserved, not repriced with current discounts.

Admin product removal sets IsArchived, without changing IsAvailable or physically deleting a row. An Admin-only POST restores the archive flag. Public catalog excludes archived products; cart add/update and checkout reject them. Category deletion refuses any category containing products, including archived products, and also catches an FK race. Product→OrderItems and Category→Products now use Restrict. Orders→AspNetUsers also uses Restrict. Order→OrderItems keeps its original cascade for a deliberately deleted order; no order deletion endpoint exists.

Canonical OrderStatus values and Ukrainian labels are centralized:

| From | Allowed targets |
| --- | --- |
| New | Processing, Completed, Cancelled |
| Processing | Completed, Cancelled |
| Completed / Cancelled | None |

Direct New→Completed preserves the legacy fulfillment action. Invalid/same/backward transitions are rejected. Status is an EF concurrency token, so stale staff updates do not overwrite a more recent transition. No payment statuses were added. All order actions remain Admin-or-Manager; catalog actions remain Admin-only.

## Migration

New migration: 20261004210425_PricingAndOrderIntegrity, plus its designer and updated model snapshot. All five applied legacy migrations/designers are unchanged.

Changes: IsArchived default false; required product-name snapshot backfill; three monetary precision changes; nullable unique checkout token; LegacyUserReference; nullable user FK/index; safe catalog delete FKs; checks for product price/discount, line quantity/price, order total and canonical status.

The migration takes table locks and validates data before schema/data changes. It aborts on unknown statuses, negative/out-of-range/non-cent money, invalid discounts/quantities, mismatched historical order totals, or missing products needed for snapshots. It does not silently round/reprice historical money, adjust old totals, delete rows or guess unknown statuses. PostgreSQL transaction rollback leaves the old schema/history intact on a guard failure. Stop and review the affected rows if it fails.

Legacy status mapping: New→New, Нове→New, Completed→Completed, Processing→Processing, Cancelled→Cancelled. Every other value stops migration.

Legacy UserId mapping:

1. Exact existing AspNetUsers.Id matches take precedence and remain unchanged.
2. For other non-null references, preserve the exact original in LegacyUserReference.
3. Convert to an ID only if case-insensitive email OR username matches exactly one user across both fields.
4. Ambiguous/unmatched references retain their original text in LegacyUserReference and receive null UserId; this does not grant guest access without a matching session proof.
5. Existing null guests remain null. No user/account is created. Manual reconciliation of preserved references is still required where ownership cannot be established.

Down restores preserved original UserId references before dropping the preservation field and reverts the structural changes. It necessarily loses new snapshot/token/archive metadata and does not recover pre-normalization spelling of Нове. It restores legacy cascade behavior. Prefer forward fixes or restoring a backup over downgrading a live store.

The generated incremental SQL is phase-1c-upgrade.sql. It expects FifthPostgres as the current database migration and is not an idempotent script. No migration has been applied to the main sodal_coursework database by Codex.

## Tooling safety

Repository-local dotnet-ef is pinned to 10.0.12 in dotnet-tools.json. ApplicationDbContextFactory bypasses Program.cs/Identity initialization for EF tooling. Without SODAL_EF_CONNECTION, it uses an intentionally unusable loopback port 1 for offline model/SQL operations. It does not read User Secrets or silently use the main database. An actual database command requires an explicit SODAL_EF_CONNECTION value supplied securely, or an explicit EF connection override. Runtime web configuration remains ConnectionStrings:DefaultConnection in User Secrets/environment.

Identity login/token key lengths stay at the applied 128-character schema. No unrelated Identity schema changes were included.

## Automated verification performed

- Solution restore/build: success, zero compiler warnings/errors.
- 15 xUnit tests: discount regressions, midpoint rounding, unit-before-line rounding, totals, invalid monetary inputs/quantities, all canonical transitions, checkout token binding/revisions.
- EF pending-model check: none. Forward/reverse SQL generated and inspected.
- Separate PostgreSQL 16 cluster on loopback port 55433: legacy schema created; unknown status, non-cent price and inconsistent total guard failures verified with transaction rollback; valid upgrade succeeded.
- Synthetic fixture checks: ID/email/username reconciliation, ambiguous/unmatched preservation, name backfill, six check constraints, unique token, product/category/user FK deletion protection, historical line preservation after archive/rename/reprice.
- Temporary controller harness against that disposable database: concurrent guest checkout creates one order and returns it to both callers; retry after cart clearing; current discounted prices/totals; archived checkout rejection without partial order/cart loss; guest/owner/other-user/staff confirmation; authenticated stable user ID; stale status concurrency rejection.
- Down succeeded on a separate disposable clone. Temporary harness/fixtures are verification artifacts, not a committed integration-test framework. The 15 pure tests remain in the solution. No main database connection or web application startup occurred.

## Manual deployment and runtime checklist

First test a backup restored into a disposable PostgreSQL 16 database. Stop application traffic during migration. Keep an untouched backup of the main database and migration history.

From the repository root:

```powershell
dotnet tool restore
dotnet restore SodaL-coursework.sln
dotnet build SodaL-coursework.sln --no-restore
dotnet test SodaL-coursework.sln --no-build --no-restore

# Enter ONLY the disposable copy's connection string; it is not printed or stored in command history.
$phase1cConnection = Read-Host 'Disposable-copy connection string' -AsSecureString
$env:SODAL_EF_CONNECTION = [System.Net.NetworkCredential]::new('', $phase1cConnection).Password
dotnet tool run dotnet-ef database update 20261004210425_PricingAndOrderIntegrity --project SodaL-coursework/SodaL-coursework.csproj --startup-project SodaL-coursework/SodaL-coursework.csproj --no-build
```

If a guard stops migration, stop there. Use your SQL client on the disposable copy to inspect distinct statuses, non-cent/negative monetary values, quantity/discount bounds and orders whose totals differ from their lines. Agree a data-preserving correction/mapping before retrying; do not bypass guards. Review LegacyUserReference rows after success. The migration was tested on synthetic fixtures, not your actual historical data.

Verify order/line counts and old amounts are unchanged; check the new history entry, snapshot backfill, retained user references and Restrict FKs. These read-only checks help:

```sql
SELECT "Status", count(*) FROM "Orders" GROUP BY "Status";
SELECT o."Id" FROM "Orders" o
WHERE o."TotalAmount" <> COALESCE((SELECT sum(i."PriceAtTimeOfOrder" * i."Quantity") FROM "OrderItems" i WHERE i."OrderId" = o."Id"), 0);
SELECT "Id" FROM "Orders" WHERE "UserId" IS NULL AND "LegacyUserReference" IS NOT NULL;
SELECT count(*) FROM "OrderItems" WHERE "ProductNameSnapshot" = '';
```

Start the web app manually against that same disposable copy by overriding its runtime connection for this terminal:

```powershell
$env:ConnectionStrings__DefaultConnection = $env:SODAL_EF_CONNECTION
dotnet run --project SodaL-coursework/SodaL-coursework.csproj --no-build
# After stopping the app:
Remove-Item Env:SODAL_EF_CONNECTION
Remove-Item Env:ConnectionStrings__DefaultConnection
Remove-Variable phase1cConnection
```

Runtime checks:

1. Re-login as Customer, Manager and Admin. Customers cannot use staff actions; Managers can view/transition orders but cannot manage catalog; Admin can do both. New POSTs reject missing/bad antiforgery tokens; GET cannot mutate.
2. Set price 1234.00/discount 35 and price 1.00/discount 99. Confirm unit prices 802.10/0.01 in catalog/cart/checkout and saved lines. Check quantities 1, 2, 3 and 100 and persisted line/total equality. Check midpoint 10.01/50→5.01.
3. Change price/discount after adding to cart. Refresh cart/checkout: current price replaces cached price. Change again immediately before POST: persisted price uses submission-time state. No forged price/total/items fields affect the order.
4. Submit the same form twice, concurrently and as a later retry. Verify one order with one token and the same confirmation. Rebuild the same cart afterward, retry the old request and verify the newer cart remains. Intentionally new checkout gets a new token/order. Change cart after opening checkout: old pending form is rejected.
5. Archive/unavailable/delete a test product after it is in cart: checkout rejects the whole order, retains the cart, and explains how to remove the item. Archived products are absent publicly and cannot be added; Admin restore works.
6. Rename/reprice/archive products from an existing order. Both staff details and confirmation keep historical names/prices/lines. Category deletion with any products, including archived ones, is blocked; empty category deletion succeeds. Raw product deletion with historical lines fails via FK.
7. Exercise New→Processing→Completed, New→Completed and cancellation paths. Completed/Cancelled cannot return to New. Forged statuses are rejected. Two staff sessions updating the same original status cannot overwrite each other silently.
8. Confirm real order ownership: owner and staff allowed; another user/guest session, nonexistent order and guessed IDs denied. Guest creator can view with its session proof; expired/logged-out proof cannot. Historical unmatched users require manual ownership reconciliation.
9. Logout/login in the same browser: cart and checkout proofs do not transfer accounts. Correct checkout validation errors and resubmit; ensure Phase 1B UX still works. Payment simulation uses dummy data only and remains unchanged.
10. Compare migration history/data and review the full diff before any deployment to the main database. Apply there only as an explicit operator action after backup and successful copy testing.

## Deferred

Hardware catalog/specifications/brands/SKU/filtering/comparison, inventory/reservations, real payments, notifications/PDF/shipping and UI redesign remain out of scope. Other later work includes durable carts/session infrastructure, email confirmation, user administration, manual ownership reconciliation, authoritative reconstruction of already-lost historical names/lines, and a retained broader HTTP/database integration suite. No aggregate-total database trigger or order-line-editing workflow was introduced.
