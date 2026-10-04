using Microsoft.AspNetCore.Mvc;
using SodaL_coursework.Data;
using SodaL_coursework.Extensions; // Переконайся, що цей namespace правильний
using SodaL_coursework.Models;

namespace SodaL_coursework.Controllers
{
    public class CartController : Controller
    {
        private readonly ApplicationDbContext _context;
        private const string CartSessionKey = "Cart";

        public CartController(ApplicationDbContext context)
        {
            _context = context;
        }

        // 1. Показати кошик
        public IActionResult Index()
        {
            var cart = HttpContext.Session.Get<List<CartItem>>(CartSessionKey) ?? new List<CartItem>();
            return View(cart);
        }

        // 2. Додавання (AJAX) - те, що ми вже зробили
        [HttpPost]
        public IActionResult Add(int id)
        {
            var product = _context.Products.Find(id);
            if (product == null) return NotFound();

            var cart = HttpContext.Session.Get<List<CartItem>>(CartSessionKey) ?? new List<CartItem>();
            var existingItem = cart.FirstOrDefault(x => x.ProductId == id);

            if (existingItem != null)
            {
                existingItem.Quantity++;
            }
            else
            {
                cart.Add(new CartItem
                {
                    ProductId = product.Id,
                    ProductName = product.Name,
                    Price = product.Price,
                    ImageUrl = product.ImageUrl,
                    Quantity = 1
                });
            }

            HttpContext.Session.Set(CartSessionKey, cart);
            return Ok(new { count = cart.Sum(x => x.Quantity), message = "Товар успішно додано!" });
        }

        // 3. Зміна кількості (+/- у самому кошику)
        [HttpPost]
        public IActionResult UpdateQuantity(int id, int quantity)
        {
            var cart = HttpContext.Session.Get<List<CartItem>>(CartSessionKey) ?? new List<CartItem>();
            var item = cart.FirstOrDefault(x => x.ProductId == id);

            if (item != null)
            {
                if (quantity > 0)
                {
                    item.Quantity = quantity;
                }
                else
                {
                    // Якщо користувач ввів 0 або менше - видаляємо товар
                    cart.Remove(item);
                }
                HttpContext.Session.Set(CartSessionKey, cart);
            }
            return RedirectToAction(nameof(Index));
        }

        // 4. Видалити товар повністю
        public IActionResult Remove(int id)
        {
            var cart = HttpContext.Session.Get<List<CartItem>>(CartSessionKey) ?? new List<CartItem>();
            var item = cart.FirstOrDefault(x => x.ProductId == id);

            if (item != null)
            {
                cart.Remove(item);
                HttpContext.Session.Set(CartSessionKey, cart);
            }
            return RedirectToAction(nameof(Index));
        }

        // 5. Отримати кількість (для Header)
        [HttpGet]
        public IActionResult GetCartCount()
        {
            var cart = HttpContext.Session.Get<List<CartItem>>(CartSessionKey) ?? new List<CartItem>();
            return Ok(cart.Sum(x => x.Quantity));
        }
    }
}