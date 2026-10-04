using Microsoft.AspNetCore.Mvc;
using SodaL_coursework.Data;
using SodaL_coursework.Extensions;
using SodaL_coursework.Models;

namespace SodaL_coursework.Controllers
{
    public class OrdersController : Controller
    {
        private readonly ApplicationDbContext _context;
        private const string CartSessionKey = "Cart";

        public OrdersController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: /Orders/Checkout
        public IActionResult Checkout()
        {
            // Отримуємо кошик
            var cart = HttpContext.Session.Get<List<CartItem>>(CartSessionKey) ?? new List<CartItem>();

            if (cart.Count == 0)
            {
                return RedirectToAction("Index", "Home");
            }

            // Передаємо суму в ViewBag, щоб показати на сторінці
            ViewBag.Total = cart.Sum(x => x.Total);
            ViewBag.CartItems = cart;

            return View(new Order()); // Повертаємо порожню модель для форми
        }

        // POST: /Orders/Checkout
        [HttpPost]
        public async Task<IActionResult> Checkout(Order order)
        {
            var cart = HttpContext.Session.Get<List<CartItem>>(CartSessionKey) ?? new List<CartItem>();

            if (cart.Count == 0)
            {
                return RedirectToAction("Index", "Home");
            }

            // Валідація (чи заповнені поля)
            if (ModelState.IsValid)
            {
                // 1. Заповнюємо деталі замовлення
                order.CreatedAt = DateTime.UtcNow;
                order.Status = "Нове";
                order.TotalAmount = cart.Sum(x => x.Total);
                if (User.Identity.IsAuthenticated)
                {
                    order.UserId = User.Identity.Name;
                }

                // 2. Переносимо товари з кошика в замовлення
                foreach (var item in cart)
                {
                    var orderItem = new OrderItem
                    {
                        ProductId = item.ProductId,
                        Quantity = item.Quantity,
                        PriceAtTimeOfOrder = item.Price,
                        // Product підтягнеться автоматично EF Core
                    };
                    order.Items.Add(orderItem);
                }

                // 3. Зберігаємо в БД
                _context.Orders.Add(order);
                await _context.SaveChangesAsync();

                // 4. Очищаємо кошик
                HttpContext.Session.Remove(CartSessionKey);

                // 5. Переходимо на сторінку успіху
                return RedirectToAction("OrderConfirmation", new { id = order.Id });
            }

            // Якщо помилка валідації - повертаємо на ту ж сторінку
            ViewBag.Total = cart.Sum(x => x.Total);
            ViewBag.CartItems = cart;
            return View(order);
        }

        public IActionResult OrderConfirmation(int id)
        {
            return View(id);
        }
    }
}