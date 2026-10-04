using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SodaL_coursework.Data;
using SodaL_coursework.Extensions;
using SodaL_coursework.Models;
using SodaL_coursework.ViewModels;
using SodaL_coursework.Security;
using SodaL_coursework.Services;
using Npgsql;

namespace SodaL_coursework.Controllers;

public class OrdersController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<IdentityUser> _users;
    private readonly CartPricingService _cartPricing;
    private readonly ProductPricingService _pricing;
    public OrdersController(ApplicationDbContext context, UserManager<IdentityUser> users,
        CartPricingService cartPricing, ProductPricingService pricing)
    {
        _context = context;
        _users = users;
        _cartPricing = cartPricing;
        _pricing = pricing;
    }

    [HttpGet]
    public async Task<IActionResult> Checkout()
    {
        var cart = ReadCart();
        if (cart.Count == 0) return RedirectToAction("Index", "Home");
        var userId = CurrentUserId();
        if (User.Identity?.IsAuthenticated == true && userId == null) return Challenge();
        var attempts = ReadAttempts();
        var fingerprint = CurrentFingerprint(cart);
        var attempt = attempts.LastOrDefault(a => a.UserId == userId && a.CartFingerprint == fingerprint);
        if (attempt == null || await _context.Orders.AnyAsync(o => o.CheckoutToken == attempt.Token))
        {
            attempt = CheckoutSession.Issue(cart, userId, HttpContext.Session.GetString(CartSession.RevisionKey));
            attempts.Add(attempt);
            HttpContext.Session.Set(CheckoutSession.Key, attempts.TakeLast(CheckoutSession.MaximumAttempts).ToList());
        }
        await LoadCartViewAsync(cart);
        return View(new CheckoutInput { CheckoutToken = attempt.Token });
    }

    [HttpPost]
    public async Task<IActionResult> Checkout(CheckoutInput input)
    {
        var userId = CurrentUserId();
        if (User.Identity?.IsAuthenticated == true && string.IsNullOrEmpty(userId)) return Challenge();
        var attempt = ReadAttempts().FirstOrDefault(a => a.Token == input.CheckoutToken && a.UserId == userId);
        if (attempt == null) return BadRequest("Сесія оформлення завершилась. Відкрийте оформлення з кошика ще раз.");

        // Resolve a retry before checking the now-cleared cart or repeated form fields.
        var existing = await _context.Orders.AsNoTracking().SingleOrDefaultAsync(o => o.CheckoutToken == attempt.Token);
        if (existing != null) return ConfirmationRedirect(existing, attempt);

        var cart = ReadCart();
        if (cart.Count == 0 || CurrentFingerprint(cart) != attempt.CartFingerprint)
            return BadRequest("Кошик змінився. Відкрийте оформлення з кошика ще раз.");
        if (!ModelState.IsValid)
        {
            await LoadCartViewAsync(cart);
            return View(input);
        }

        // Lock only the catalog rows read for this checkout, until the atomic order write commits.
        // This keeps prices/names/archival consistent without introducing inventory reservations.
        await using var transaction = await _context.Database.BeginTransactionAsync();
        var ids = cart.Select(i => i.ProductId).Distinct().ToArray();
        var products = await _context.Products.FromSql($"SELECT * FROM \"Products\" WHERE \"Id\" = ANY({ids}) FOR SHARE")
            .AsNoTracking().ToDictionaryAsync(p => p.Id);
        if (cart.Any(i => i.Quantity < 1 || i.Quantity > CartSession.MaximumQuantity
            || !products.TryGetValue(i.ProductId, out var p) || p.IsArchived || !p.IsAvailable)
            || ids.Length != cart.Count)
        {
            await transaction.RollbackAsync();
            ModelState.AddModelError(string.Empty, "Перевірте кошик: товар недоступний або кількість некоректна.");
            await LoadCartViewAsync(cart);
            return View(input);
        }

        var order = new Order
        {
            CustomerName = input.CustomerName.Trim(), PhoneNumber = input.PhoneNumber.Trim(),
            Address = input.Address.Trim(), CreatedAt = DateTime.UtcNow, Status = OrderStatus.New,
            UserId = userId, CheckoutToken = attempt.Token,
            Items = cart.Select(i => new OrderItem
            {
                ProductId = i.ProductId, Quantity = i.Quantity,
                ProductNameSnapshot = products[i.ProductId].Name,
                PriceAtTimeOfOrder = _pricing.GetUnitPrice(products[i.ProductId])
            }).ToList()
        };
        order.TotalAmount = Money.OrderTotal(order.Items);
        _context.Orders.Add(order);
        try
        {
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "IX_Orders_CheckoutToken" })
        {
            await transaction.RollbackAsync();
            _context.ChangeTracker.Clear();
            // PostgreSQL uniqueness makes a concurrent duplicate wait for the winner to commit.
            var winner = await _context.Orders.AsNoTracking().SingleAsync(o => o.CheckoutToken == attempt.Token);
            return ConfirmationRedirect(winner, attempt);
        }
        return ConfirmationRedirect(order, attempt);
    }

    [HttpGet]
    public async Task<IActionResult> OrderConfirmation(int id)
    {
        var order = await _context.Orders.AsNoTracking().Include(o => o.Items).SingleOrDefaultAsync(o => o.Id == id);
        if (order == null) return NotFound();
        var authenticated = User.Identity?.IsAuthenticated == true;
        var staff = User.IsInRole(AppRoles.Admin) || User.IsInRole(AppRoles.Manager);
        var owns = authenticated && CurrentUserId() is { } userId && order.UserId == userId;
        var guestProof = !authenticated && order.UserId == null && order.CheckoutToken != null
            && ReadAttempts().Any(a => a.UserId == null && a.Token == order.CheckoutToken);
        if (!staff && !owns && !guestProof) return NotFound();
        return View(order);
    }

    private IActionResult ConfirmationRedirect(Order order, CheckoutAttempt attempt)
    {
        if (order.UserId != attempt.UserId) return NotFound();
        // Do not erase a newer/different cart when an older successful request is retried.
        if (CurrentFingerprint(ReadCart()) == attempt.CartFingerprint)
        {
            HttpContext.Session.Remove(CartSession.Key);
            HttpContext.Session.Remove(CartSession.RevisionKey);
        }
        return RedirectToAction(nameof(OrderConfirmation), new { id = order.Id });
    }

    private string? CurrentUserId() => User.Identity?.IsAuthenticated == true ? _users.GetUserId(User) : null;
    private string CurrentFingerprint(List<CartItem> cart) =>
        CheckoutSession.Fingerprint(cart, HttpContext.Session.GetString(CartSession.RevisionKey));
    private List<CheckoutAttempt> ReadAttempts() => HttpContext.Session.Get<List<CheckoutAttempt>>(CheckoutSession.Key) ?? new();
    private List<CartItem> ReadCart() => HttpContext.Session.Get<List<CartItem>>(CartSession.Key) ?? new();
    private async Task LoadCartViewAsync(List<CartItem> cart)
    {
        var current = await _cartPricing.RefreshAsync(cart);
        ViewBag.Total = current.Sum(i => i.Total);
        ViewBag.CartItems = current;
        if (current.Any(i => !i.IsPurchasable))
            ModelState.AddModelError(string.Empty, "Кошик містить недоступний товар. Поверніться до кошика та видаліть його.");
    }
}
