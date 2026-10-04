# Phase 1B: security and core correctness

## Database and configuration

Normal startup does not call Database.Migrate, EnsureCreated, or expose a development migration endpoint. It requires a nonblank ConnectionStrings:DefaultConnection in User Secrets (Development) or ConnectionStrings__DefaultConnection in the deployment environment. Never commit or log the value.

Schema changes are an explicit operator step, separate from starting the web app. After reviewing migrations and taking a backup, an operator can run the following from the repository root with matching EF Core 10 tooling and the intended environment/configuration:

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet ef database update --project SodaL-coursework/SodaL-coursework.csproj --startup-project SodaL-coursework/SodaL-coursework.csproj
```

This command was NOT run for Phase 1B. Existing migrations and database mappings are unchanged. The verified existing database requires no new migration for this phase.

## Roles and provisioning

On the next manual startup, IdentityInitializer creates missing Customer, Manager, and Admin records through RoleManager. It backfills Customer only for users who lack all application roles. Existing staff roles are retained. Initialization failures stop startup; missing/ambiguous bootstrap accounts only generate a warning. Startup requires an already migrated, reachable database.

Admin can use all existing administrative actions. Manager can use Admin/Orders and POST Admin/CompleteOrder only. Customer and guests cannot use administrative actions. Guest catalog/cart/checkout access remains supported. Authorization uses centralized AppRoles constants, never a username.

To provision the initial administrator:

1. Start without BootstrapAdmin:Email and register the intended account normally if it does not already exist.
2. Verify ownership of that existing account before configuring it. Email confirmation remains disabled in this phase.
3. Set BootstrapAdmin:Email through User Secrets for this project, or BootstrapAdmin__Email in the deployment environment. No actual value is stored in this repository or logged.
4. Restart manually. Exactly one matching existing user receives Admin; no account or password is created by bootstrap.
5. Remove the bootstrap setting after provisioning. Keeping it enabled will re-grant Admin on future starts if that role is removed. Do not leave a missing/unclaimed email configured.
6. Sign out and sign back in to obtain a cookie with current role claims. Pre-existing sessions may retain their old claims until refreshed.

There is deliberately no user/role administration UI yet. Manager test accounts must be provisioned through trusted Identity administration using UserManager.AddToRoleAsync and AppRoles.Manager, never public request fields.

Only the local Register Razor Page is customized. It validates email/password, creates the user and Customer membership in one database transaction, and signs in after commit. Role assignment failure rolls back account creation. Other Identity pages remain packaged UI. No external authentication provider is configured; a future external-login implementation must also assign the normal role.

## Input and request security

- Product create/edit use ProductInput with the same allowed fields. Edit selects its existing entity by route ID and preserves unexposed fields such as IsAvailable. Price is 0–1,000,000,000; discount 0–100; name 200 characters; description 10,000; category must exist. Image URLs are optional, at most 2,048 characters, absolute HTTP(S), with no URL credentials.
- Category creation uses CategoryInput: required non-whitespace name, at most 100 characters, optional validated image URL. Trimmed/case-insensitive duplicate checking prevents ordinary duplicates, but is not concurrency-safe without a future database constraint. No category edit workflow was introduced.
- CheckoutInput contains only customer name (required, max 50), phone (required, 7–30 characters, Phone validation), and address (required, 5–200). International names/addresses are not character-blacklisted. Server constructs order identity, user ID, timestamps, status, totals and items. Existing cart prices/status strings are retained.
- Authenticated new orders store UserManager.GetUserId(User). Guest UserId is null. Old values are untouched.
- Cart mutations validate product IDs and quantities 1–100; add/update reject unavailable products. Checkout rechecks availability and quantities, without repricing or inventory locking. Remove uses POST and permits removal of stale products already in the cart.
- MVC has a global AutoValidateAntiforgeryToken filter. Razor form tag helpers emit tokens; cart AJAX sends the layout token in X-CSRF-TOKEN. Razor Pages retain automatic antiforgery validation. No bypass was introduced.
- The production /Home/Error endpoint returns a generic 500 response with a request ID, no stack trace, and no caching. Development retains developer diagnostics. Form validation and cart errors are visible to the user.

## Manual verification (not executed against the real database by Codex)

Use a disposable copy for data-changing tests, particularly deletion tests: legacy cascading deletion is intentionally unchanged.

1. Start without DefaultConnection: verify a clear configuration error without credentials. Restore the User Secret before other tests.
2. Start twice: verify only one record for each application role, unchanged migration history/schema, and no duplicate memberships. Check that an existing staff member is not downgraded. Missing or ambiguous bootstrap email must grant nobody Admin and log no email value.
3. Register a normal user (including the formerly special admin username if available): verify Customer only. Submit extra Roles/Admin/Id fields: they must be ignored. Invalid password/confirmation shows errors; an external returnUrl must not redirect externally.
4. Provision an existing trusted Admin by configuration, then remove the setting and re-login. Verify access to catalog/categories/orders. Confirm no default password/account was created.
5. Re-login as Manager: orders GET and completion POST work; product/category GET and POST are forbidden, even with a valid antiforgery token. Customer gets forbidden/access-denied; guests are challenged to log in. Navigation reflects these permissions.
6. For each MVC POST (cart add/update/remove, product create/edit/delete, category add/delete, order complete, checkout), omit or corrupt the token: expect rejection and no change. Normal forms and token-bearing AJAX succeed. Register without its token also fails.
7. GET each mutation URL, especially Cart/Remove: expect 405 or a safe display action (Create/Edit/Checkout GET must only display), with no mutation. Logout is POST.
8. Bypass HTML/JS validation: negative price, discount -1/101, blank/overlong fields, invalid category, javascript:/file:/relative or credential-bearing image URLs must be rejected. Valid discount 0/100 and HTTP(S) images work. Duplicate category differing only in case/outer whitespace shows an error.
9. Submit forged product Id/IsAvailable/Category navigation fields. Edit must use the route ID and change only exposed fields. Availability must remain unchanged.
10. Set cart quantities to 0/-1/101/noninteger; add the 101st unit; use nonexistent/unavailable IDs: reject without changing the cart. Remove an old deleted/unavailable cart item successfully. Verify visible errors and AJAX success feedback.
11. Guest and authenticated checkout: forge Id/UserId/Items/TotalAmount/CreatedAt/Status fields. Stored values must come solely from server construction and cart. Guest UserId is null; authenticated UserId equals AspNetUsers.Id. Historical orders are unchanged.
12. Test international names (e.g. accented letters and apostrophes), normal address punctuation, international phones, blank fields and length boundaries with JavaScript disabled. Errors retain entered fields and cart summary. The legacy card UI is only a simulation; use dummy data.
13. On a disposable instance in Production, exercise /Home/Error and a controlled failed request: generic 500/request ID, no stack trace. In Development, developer diagnostics remain available. Verify a POST failure does not become an error-handler routing failure.
14. Build and run the normal catalog, cart, checkout, login/logout and admin flows. Expect the known discount/cart discrepancy to remain until Phase 1C.

## Explicitly deferred

Pricing consistency/repricing, cascade-delete redesign, order snapshots, stable legacy-user reconciliation/FK, genuine confirmation/ownership flow, checkout idempotency/concurrency, order-status redesign, stock, real payment/email, deployment cookie/proxy hardening, rate limiting, frontend dependency upgrades, and a full integration/security regression suite. Category duplicate checks can race. Session carts remain memory-backed. Authentication cookie role changes require refresh/re-login.
