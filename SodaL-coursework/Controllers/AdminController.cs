using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering; // Потрібно для випадаючих списків
using Microsoft.EntityFrameworkCore;
using SodaL_coursework.Data;
using SodaL_coursework.Models;

namespace SodaL_coursework.Controllers
{
    [Authorize]
    public class AdminController : Controller
    {
        private readonly ApplicationDbContext _context;

        public AdminController(ApplicationDbContext context)
        {
            _context = context;
        }
        public override void OnActionExecuting(Microsoft.AspNetCore.Mvc.Filters.ActionExecutingContext context)
        {
            base.OnActionExecuting(context);

            // ПЕРЕВІРКА: Якщо пошта НЕ admin@sodal.com -> викидаємо на головну
            if (User.Identity?.Name != "admin@sodal.com")
            {
                context.Result = new RedirectToActionResult("Index", "Home", null);
            }
        }
        // --- ТОВАРИ ---

        // 1. Список товарів
        public IActionResult Index()
        {
            // Підвантажуємо категорію, щоб показувати її назву в таблиці
            var products = _context.Products.Include(p => p.Category).ToList();
            return View(products);
        }

        // 2. Форма додавання товару
        public IActionResult Create()
        {
            // Передаємо список категорій у View для випадаючого списку
            ViewBag.Categories = new SelectList(_context.Categories, "Id", "Name");
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> Create(Product product)
        {
            // Валідація моделі може лаятися на навігаційну властивість Category, тому приберемо її з перевірки
            ModelState.Remove("Category");

            if (ModelState.IsValid)
            {
                _context.Products.Add(product);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }

            // Якщо помилка - знову завантажуємо список категорій
            ViewBag.Categories = new SelectList(_context.Categories, "Id", "Name");
            return View(product);
        }

        // GET: Редагування
        public async Task<IActionResult> Edit(int id)
        {
            var product = await _context.Products.FindAsync(id);
            if (product == null) return NotFound();

            ViewBag.Categories = new SelectList(_context.Categories, "Id", "Name", product.CategoryId);
            return View(product);
        }

        // POST: Збереження змін
        [HttpPost]
        public async Task<IActionResult> Edit(int id, Product product)
        {
            if (id != product.Id) return NotFound();

            // Прибираємо валідацію категорії, бо вона може підтягуватись як null
            ModelState.Remove("Category");

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(product);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!_context.Products.Any(e => e.Id == product.Id)) return NotFound();
                    else throw;
                }
                return RedirectToAction(nameof(Index));
            }
            ViewBag.Categories = new SelectList(_context.Categories, "Id", "Name", product.CategoryId);
            return View(product);
        }

        // 3. Видалення товару
        [HttpPost]
        public async Task<IActionResult> Delete(int id)
        {
            var product = await _context.Products.FindAsync(id);
            if (product != null)
            {
                _context.Products.Remove(product);
                await _context.SaveChangesAsync();
            }
            return RedirectToAction(nameof(Index));
        }

        // --- КАТЕГОРІЇ ---

        // 4. Сторінка управління категоріями
        public IActionResult Categories()
        {
            var categories = _context.Categories.ToList();
            return View(categories);
        }

        // 5. Додавання категорії
        [HttpPost]
        public async Task<IActionResult> AddCategory(string name, string iconUrl)
        {
            if (!string.IsNullOrWhiteSpace(name))
            {
                _context.Categories.Add(new Category { Name = name, IconUrl = iconUrl });
                await _context.SaveChangesAsync();
            }
            return RedirectToAction(nameof(Categories));
        }

        [HttpPost]
        public async Task<IActionResult> CompleteOrder(int id)
        {
            var order = await _context.Orders.FindAsync(id);
            if (order != null)
            {
                order.Status = "Completed"; // Змінюємо статус
                await _context.SaveChangesAsync();
            }
            return RedirectToAction(nameof(Orders)); // Оновлюємо сторінку
        }

        // 6. Видалення категорії
        [HttpPost]
        public async Task<IActionResult> DeleteCategory(int id)
        {
            var category = await _context.Categories.FindAsync(id);
            if (category != null)
            {
                _context.Categories.Remove(category);
                await _context.SaveChangesAsync();
            }
            return RedirectToAction(nameof(Categories));
        }

        // --- ЗАМОВЛЕННЯ ---

        public IActionResult Orders()
        {
            var orders = _context.Orders
                .Include(o => o.Items)
                .ThenInclude(i => i.Product)
                .OrderByDescending(o => o.CreatedAt)
                .ToList();
            return View(orders);
        }
    }
}