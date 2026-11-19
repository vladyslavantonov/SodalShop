using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SodaL_coursework.Data;
using SodaL_coursework.Models;
using System.Diagnostics;

namespace SodaL_coursework.Controllers
{
    public class HomeController : Controller
    {
        private readonly ApplicationDbContext _context;

        public HomeController(ApplicationDbContext context)
        {
            _context = context;
        }

        public IActionResult Index(int? categoryId, string searchString, bool showSales = false)
        {
            ViewBag.Categories = _context.Categories.ToList();

            var productsQuery = _context.Products.Where(p => !p.IsArchived);

            // 1. Фільтр: Акції (якщо натиснули кнопку на банері)
            if (showSales)
            {
                productsQuery = productsQuery.Where(p => p.DiscountPercent > 0);
                ViewBag.CurrentCategory = "Акційні товари 🔥";
            }
            // 2. Фільтр: Категорія
            else if (categoryId.HasValue)
            {
                productsQuery = productsQuery.Where(p => p.CategoryId == categoryId.Value);
                var cat = _context.Categories.FirstOrDefault(c => c.Id == categoryId);
                ViewBag.CurrentCategory = cat?.Name;
            }
            else
            {
                ViewBag.CurrentCategory = "Всі товари";
            }

            // 3. Фільтр: Пошук
            if (!string.IsNullOrEmpty(searchString))
            {
                productsQuery = productsQuery.Where(p => p.Name.ToLower().Contains(searchString.ToLower()));
            }

            return View(productsQuery.ToList());
        }

        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var product = await _context.Products.AsNoTracking()
                .Include(p => p.Brand).Include(p => p.Category)
                .Include(p => p.AttributeValues).ThenInclude(v => v.AttributeDefinition)
                .SingleOrDefaultAsync(p => p.Id == id);
            if (product == null || (product.IsArchived && !User.IsInRole(Security.AppRoles.Admin))) return NotFound();
            return View(product);
        }

        public IActionResult Privacy()
        {
            return View();
        }

        // Exception handling re-executes the request with its original HTTP method.
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            Response.StatusCode = StatusCodes.Status500InternalServerError;
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
