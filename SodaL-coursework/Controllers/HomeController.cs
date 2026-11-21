using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SodaL_coursework.Data;
using SodaL_coursework.Models;
using SodaL_coursework.Services;
using System.Diagnostics;

namespace SodaL_coursework.Controllers
{
    public class HomeController(ApplicationDbContext context, CatalogQueryService catalog) : Controller
    {
        [HttpGet]
        public async Task<IActionResult> Index(CancellationToken cancellationToken) =>
            View(await catalog.BrowseAsync(Request.Query, cancellationToken));

        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var product = await context.Products.AsNoTracking()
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
