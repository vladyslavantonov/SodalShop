using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SodaL_coursework.Data;
using SodaL_coursework.Models;
using SodaL_coursework.Security;
using SodaL_coursework.ViewModels;
using Npgsql;
using SodaL_coursework.Services;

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
        product.IsArchived = true;
        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Restore(int id)
    {
        if (!ModelState.IsValid || id <= 0) return BadRequest();
        var product = await _context.Products.FindAsync(id);
        if (product == null) return NotFound();
        product.IsArchived = false;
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
        if (await _context.Products.AnyAsync(p => p.CategoryId == id))
            return await CategoryDeletionErrorAsync();
        _context.Categories.Remove(category);
        try { await _context.SaveChangesAsync(); }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.ForeignKeyViolation, ConstraintName: "FK_Products_Categories_CategoryId" })
        {
            // A product may have been added after the initial check. The FK is the final guard.
            _context.Entry(category).State = EntityState.Unchanged;
            return await CategoryDeletionErrorAsync();
        }
        return RedirectToAction(nameof(Categories));
    }

    [HttpGet, Authorize(Roles = AppRoles.OrderStaff)]
    public IActionResult Orders() => View(_context.Orders.AsNoTracking().Include(o => o.Items)
        .OrderByDescending(o => o.CreatedAt).ToList());

    [HttpPost, Authorize(Roles = AppRoles.OrderStaff)]
    public Task<IActionResult> CompleteOrder(int id) => TransitionOrderAsync(id, OrderStatus.Completed);

    [HttpPost, Authorize(Roles = AppRoles.OrderStaff)]
    public Task<IActionResult> ChangeOrderStatus(int id, string status) => TransitionOrderAsync(id, status);

    private async Task<IActionResult> TransitionOrderAsync(int id, string status)
    {
        if (!ModelState.IsValid || id <= 0) return BadRequest();
        var order = await _context.Orders.FindAsync(id);
        if (order == null) return NotFound();
        if (!OrderStatus.CanTransition(order.Status, status))
        {
            TempData["OrderError"] = "Цей перехід статусу замовлення недоступний.";
            return RedirectToAction(nameof(Orders));
        }
        order.Status = status;
        try { await _context.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException)
        {
            TempData["OrderError"] = "Статус уже змінено іншим працівником. Оновіть сторінку.";
        }
        return RedirectToAction(nameof(Orders));
    }

    private async Task<IActionResult> CategoryDeletionErrorAsync()
    {
        ModelState.AddModelError(string.Empty, "Категорію не можна видалити: вона містить товари, включно з архівними.");
        await LoadCategoryListAsync();
        return View(nameof(Categories), new CategoryInput());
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
        product.Price = Money.Round(input.Price);
        product.DiscountPercent = input.DiscountPercent;
        product.ImageUrl = input.ImageUrl?.Trim();
        product.CategoryId = input.CategoryId;
    }
}
