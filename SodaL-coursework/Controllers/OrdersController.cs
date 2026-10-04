using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SodaL_coursework.Data;
using SodaL_coursework.Extensions;
using SodaL_coursework.Models;
using SodaL_coursework.ViewModels;

namespace SodaL_coursework.Controllers;

public class OrdersController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<IdentityUser> _users;
    public OrdersController(ApplicationDbContext context, UserManager<IdentityUser> users)
    {
        _context = context;
        _users = users;
    }

    [HttpGet]
    public IActionResult Checkout()
    {
        var cart = ReadCart();
        if (cart.Count == 0) return RedirectToAction("Index", "Home");
        LoadCartView(cart);
        return View(new CheckoutInput());
    }

    [HttpPost]
    public async Task<IActionResult> Checkout(CheckoutInput input)
    {
        var cart = ReadCart();
        if (cart.Count == 0) return RedirectToAction("Index", "Home");
        var ids = cart.Select(i => i.ProductId).ToList();
        var availableIds = await _context.Products.Where(p => ids.Contains(p.Id) && p.IsAvailable)
            .Select(p => p.Id).ToListAsync();
        if (cart.Any(i => i.Quantity < 1 || i.Quantity > CartSession.MaximumQuantity || !availableIds.Contains(i.ProductId)))
            ModelState.AddModelError(string.Empty, "Перевірте кошик: товар недоступний або кількість некоректна.");

        var userId = User.Identity?.IsAuthenticated == true ? _users.GetUserId(User) : null;
        if (User.Identity?.IsAuthenticated == true && string.IsNullOrEmpty(userId)) return Challenge();
        if (!ModelState.IsValid)
        {
            LoadCartView(cart);
            return View(input);
        }
        var order = new Order
        {
            CustomerName = input.CustomerName.Trim(), PhoneNumber = input.PhoneNumber.Trim(),
            Address = input.Address.Trim(), CreatedAt = DateTime.UtcNow, Status = "Нове",
            UserId = userId, TotalAmount = cart.Sum(i => i.Total),
            Items = cart.Select(i => new OrderItem
            {
                ProductId = i.ProductId, Quantity = i.Quantity, PriceAtTimeOfOrder = i.Price
            }).ToList()
        };
        _context.Orders.Add(order);
        await _context.SaveChangesAsync();
        HttpContext.Session.Remove(CartSession.Key);
        return RedirectToAction(nameof(OrderConfirmation), new { id = order.Id });
    }

    [HttpGet]
    public IActionResult OrderConfirmation(int id) => View(id);
    private List<CartItem> ReadCart() => HttpContext.Session.Get<List<CartItem>>(CartSession.Key) ?? new();
    private void LoadCartView(List<CartItem> cart)
    {
        ViewBag.Total = cart.Sum(i => i.Total);
        ViewBag.CartItems = cart;
    }
}
