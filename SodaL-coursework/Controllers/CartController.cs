using Microsoft.AspNetCore.Mvc;
using SodaL_coursework.Data;
using SodaL_coursework.Extensions;
using SodaL_coursework.Models;
using SodaL_coursework.Services;

namespace SodaL_coursework.Controllers;

public class CartController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly CartPricingService _cartPricing;
    private readonly ProductPricingService _pricing;
    public CartController(ApplicationDbContext context, CartPricingService cartPricing, ProductPricingService pricing)
    {
        _context = context;
        _cartPricing = cartPricing;
        _pricing = pricing;
    }
    private List<CartItem> ReadCart() => HttpContext.Session.Get<List<CartItem>>(CartSession.Key) ?? new();

    [HttpGet]
    public async Task<IActionResult> Index() => View(await _cartPricing.RefreshAsync(ReadCart()));

    [HttpPost]
    public async Task<IActionResult> Add(int id)
    {
        if (!ModelState.IsValid || id <= 0) return BadRequest("Некоректний код товару.");
        var product = await _context.Products.FindAsync(id);
        if (product == null || !product.IsAvailable || product.IsArchived) return BadRequest("Товар недоступний.");
        var cart = ReadCart();
        var item = cart.FirstOrDefault(i => i.ProductId == id);
        if (item != null)
        {
            if (item.Quantity < 1 || item.Quantity >= CartSession.MaximumQuantity)
                return BadRequest($"Максимальна кількість: {CartSession.MaximumQuantity}.");
            item.Quantity++;
        }
        else
        {
            cart.Add(new CartItem { ProductId = product.Id, ProductName = product.Name,
                Price = _pricing.GetUnitPrice(product), ImageUrl = product.ImageUrl, Quantity = 1 });
        }
        CartSession.Write(HttpContext.Session, cart);
        return Ok(new { count = cart.Sum(i => i.Quantity), message = "Товар успішно додано!" });
    }

    [HttpPost]
    public async Task<IActionResult> UpdateQuantity(int id, int quantity)
    {
        var cart = ReadCart();
        var item = cart.FirstOrDefault(i => i.ProductId == id);
        var product = id > 0 ? _context.Products.Find(id) : null;
        if (!ModelState.IsValid || quantity < 1 || quantity > CartSession.MaximumQuantity)
            ModelState.AddModelError(string.Empty, $"Кількість має бути від 1 до {CartSession.MaximumQuantity}.");
        if (item == null || product == null || !product.IsAvailable || product.IsArchived)
            ModelState.AddModelError(string.Empty, "Товар відсутній у кошику або недоступний.");
        if (!ModelState.IsValid) return View(nameof(Index), await _cartPricing.RefreshAsync(cart));
        if (item != null) item.Quantity = quantity;
        CartSession.Write(HttpContext.Session, cart);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Remove(int id)
    {
        var cart = ReadCart();
        var item = cart.FirstOrDefault(i => i.ProductId == id);
        if (!ModelState.IsValid || id <= 0 || item == null)
        {
            ModelState.AddModelError(string.Empty, "Товар не знайдено у кошику.");
            return View(nameof(Index), await _cartPricing.RefreshAsync(cart));
        }
        // Deleted/unavailable products must still be removable from an old cart.
        cart.Remove(item);
        CartSession.Write(HttpContext.Session, cart);
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public IActionResult GetCartCount() => Ok(ReadCart().Sum(i => i.Quantity));
}
