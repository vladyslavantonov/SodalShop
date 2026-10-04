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

            var productsQuery = _context.Products.AsQueryable();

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

        public IActionResult Privacy()
        {
            return View();
        }
    }
}