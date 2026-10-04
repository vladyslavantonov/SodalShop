using Microsoft.AspNetCore.Mvc;
using SodaL_coursework.Data;
using SodaL_coursework.Extensions;
using SodaL_coursework.Models;

namespace SodaL_coursework.Controllers;

public class CartController : Controller
{
    private readonly ApplicationDbContext _context;
    public CartController(ApplicationDbContext context) => _context = context;
    private List<CartItem> ReadCart() => HttpContext.Session.Get<List<CartItem>>(CartSession.Key) ?? new();

    [HttpGet]
    public IActionResult Index() => View(ReadCart());

    [HttpPost]
    public IActionResult Add(int id)
    {
        if (!ModelState.IsValid || id <= 0) return BadRequest("Некоректний код товару.");
        var product = _context.Products.Find(id);
        if (product == null || !product.IsAvailable) return BadRequest("Товар недоступний.");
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
                Price = product.Price, ImageUrl = product.ImageUrl, Quantity = 1 });
        }
        HttpContext.Session.Set(CartSession.Key, cart);
        return Ok(new { count = cart.Sum(i => i.Quantity), message = "Товар успішно додано!" });
    }

    [HttpPost]
    public IActionResult UpdateQuantity(int id, int quantity)
    {
        var cart = ReadCart();
        var item = cart.FirstOrDefault(i => i.ProductId == id);
        var product = id > 0 ? _context.Products.Find(id) : null;
        if (!ModelState.IsValid || quantity < 1 || quantity > CartSession.MaximumQuantity)
            ModelState.AddModelError(string.Empty, $"Кількість має бути від 1 до {CartSession.MaximumQuantity}.");
        if (item == null || product == null || !product.IsAvailable)
            ModelState.AddModelError(string.Empty, "Товар відсутній у кошику або недоступний.");
        if (!ModelState.IsValid) return View(nameof(Index), cart);
        if (item != null) item.Quantity = quantity;
        HttpContext.Session.Set(CartSession.Key, cart);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public IActionResult Remove(int id)
    {
        var cart = ReadCart();
        var item = cart.FirstOrDefault(i => i.ProductId == id);
        if (!ModelState.IsValid || id <= 0 || item == null)
        {
            ModelState.AddModelError(string.Empty, "Товар не знайдено у кошику.");
            return View(nameof(Index), cart);
        }
        // Deleted/unavailable products must still be removable from an old cart.
        cart.Remove(item);
        HttpContext.Session.Set(CartSession.Key, cart);
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public IActionResult GetCartCount() => Ok(ReadCart().Sum(i => i.Quantity));
}
