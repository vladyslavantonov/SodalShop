using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SodaL_coursework.Data;
using SodaL_coursework.Models;
using SodaL_coursework.Security;
using SodaL_coursework.ViewModels;

namespace SodaL_coursework.Controllers;

[Authorize]
public class AdminController : Controller
{
    private readonly ApplicationDbContext _context;
    public AdminController(ApplicationDbContext context) => _context = context;

    [HttpGet, Authorize(Roles = AppRoles.Admin)]
    public IActionResult Index() => View(_context.Products.Include(p => p.Category).ToList());

    [HttpGet, Authorize(Roles = AppRoles.Admin)]
    public IActionResult Create()
    {
        LoadCategories();
        return View(new ProductInput());
    }

    [HttpPost, Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Create(ProductInput input)
    {
        await ValidateCategoryAsync(input.CategoryId);
        if (!ModelState.IsValid)
        {
            LoadCategories(input.CategoryId);
            return View(input);
        }
        var product = new Product();
        ApplyInput(product, input);
        _context.Products.Add(product);
        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpGet, Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Edit(int id)
    {
        var product = await _context.Products.FindAsync(id);
        if (product == null) return NotFound();
        LoadCategories(product.CategoryId);
        return View(new ProductInput
        {
            Name = product.Name, Description = product.Description, Price = product.Price,
            ImageUrl = product.ImageUrl, DiscountPercent = product.DiscountPercent, CategoryId = product.CategoryId
        });
    }

    [HttpPost, Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Edit([FromRoute] int id, ProductInput input)
    {
        if (id <= 0) return BadRequest();
        var product = await _context.Products.FindAsync(id);
        if (product == null) return NotFound();
        await ValidateCategoryAsync(input.CategoryId);
        if (!ModelState.IsValid)
        {
            LoadCategories(input.CategoryId);
            return View(input);
        }
        // Update only editable fields on the existing entity, preserving availability.
        ApplyInput(product, input);
        try { await _context.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException)
        {
            if (!await _context.Products.AnyAsync(p => p.Id == id)) return NotFound();
            throw;
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Delete(int id)
    {
        if (!ModelState.IsValid || id <= 0) return BadRequest();
        var product = await _context.Products.FindAsync(id);
        if (product == null) return NotFound();
        _context.Products.Remove(product);
        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpGet, Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Categories()
    {
        await LoadCategoryListAsync();
        return View(new CategoryInput());
    }

    [HttpPost, Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> AddCategory(CategoryInput input)
    {
        var name = input.Name?.Trim() ?? string.Empty;
        if (await _context.Categories.AnyAsync(c => c.Name.Trim().ToUpper() == name.ToUpper()))
            ModelState.AddModelError(nameof(input.Name), "Категорія з такою назвою вже існує.");
        if (!ModelState.IsValid)
        {
            await LoadCategoryListAsync();
            return View(nameof(Categories), input);
        }
        _context.Categories.Add(new Category { Name = name, IconUrl = input.IconUrl?.Trim() });
        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Categories));
    }

    [HttpPost, Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> DeleteCategory(int id)
    {
        if (!ModelState.IsValid || id <= 0) return BadRequest();
        var category = await _context.Categories.FindAsync(id);
        if (category == null) return NotFound();
        _context.Categories.Remove(category);
        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Categories));
    }

    [HttpGet, Authorize(Roles = AppRoles.OrderStaff)]
    public IActionResult Orders() => View(_context.Orders.Include(o => o.Items)
        .ThenInclude(i => i.Product).OrderByDescending(o => o.CreatedAt).ToList());

    [HttpPost, Authorize(Roles = AppRoles.OrderStaff)]
    public async Task<IActionResult> CompleteOrder(int id)
    {
        if (!ModelState.IsValid || id <= 0) return BadRequest();
        var order = await _context.Orders.FindAsync(id);
        if (order == null) return NotFound();
        order.Status = "Completed";
        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Orders));
    }

    private void LoadCategories(int? selected = null) =>
        ViewBag.Categories = new SelectList(_context.Categories, "Id", "Name", selected);
    private async Task LoadCategoryListAsync() => ViewBag.CategoryList = await _context.Categories.ToListAsync();
    private async Task ValidateCategoryAsync(int id)
    {
        if (!await _context.Categories.AnyAsync(c => c.Id == id))
            ModelState.AddModelError(nameof(ProductInput.CategoryId), "Оберіть існуючу категорію.");
    }
    private static void ApplyInput(Product product, ProductInput input)
    {
        product.Name = input.Name.Trim();
        product.Description = input.Description.Trim();
        product.Price = input.Price;
        product.DiscountPercent = input.DiscountPercent;
        product.ImageUrl = input.ImageUrl?.Trim();
        product.CategoryId = input.CategoryId;
    }
}
