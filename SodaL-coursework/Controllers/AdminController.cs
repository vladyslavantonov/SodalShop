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
public partial class AdminController : Controller
{
    private readonly ApplicationDbContext _context;
    public AdminController(ApplicationDbContext context) => _context = context;

    [HttpGet, Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Index() => View(await _context.Products.AsNoTracking()
        .Include(p => p.Category).Include(p => p.Brand).OrderBy(p => p.Id).ToListAsync());

    [HttpGet, Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Create()
    {
        var input = new ProductInput();
        await LoadProductFormAsync(input);
        return View(input);
    }

    [HttpPost, Authorize(Roles = AppRoles.Admin)]
    public Task<IActionResult> Create(ProductInput input, string? command) => SaveProductAsync(null, input, command);

    [HttpGet, Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Edit(int id)
    {
        var product = await _context.Products.AsNoTracking().Include(p => p.AttributeValues).SingleOrDefaultAsync(p => p.Id == id);
        if (product == null) return NotFound();
        var input = new ProductInput
        {
            Name = product.Name, Description = product.Description, Price = product.Price,
            ImageUrl = product.ImageUrl, DiscountPercent = product.DiscountPercent, CategoryId = product.CategoryId,
            BrandId = product.BrandId, SKU = product.SKU, IsAvailable = product.IsAvailable,
            Specifications = product.AttributeValues.Select(v => new SpecificationInput
            { AttributeDefinitionId = v.AttributeDefinitionId, Value = CatalogSpecifications.Format(v) }).ToList()
        };
        await LoadProductFormAsync(input);
        return View(input);
    }

    [HttpPost, Authorize(Roles = AppRoles.Admin)]
    public Task<IActionResult> Edit([FromRoute] int id, ProductInput input, string? command) => SaveProductAsync(id, input, command);

    private async Task<IActionResult> SaveProductAsync(int? id, ProductInput input, string? command)
    {
        if (id is <= 0) return BadRequest();
        var view = id.HasValue ? nameof(Edit) : nameof(Create);
        if (command == "LoadSpecifications")
        {
            if (id.HasValue && !await _context.Products.AnyAsync(p => p.Id == id)) return NotFound();
            // Explicit reload discards entered specifications only, and never persists the form.
            ModelState.Clear();
            input.Specifications.Clear();
            await LoadProductFormAsync(input);
            return View(view, input);
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();
        Product product;
        if (id.HasValue)
        {
            var existing = await _context.Products.FromSql($"SELECT * FROM \"Products\" WHERE \"Id\" = {id.Value} FOR UPDATE")
                .SingleOrDefaultAsync();
            if (existing == null) return NotFound();
            product = existing;
            await _context.Entry(product).Collection(p => p.AttributeValues).LoadAsync();
        }
        else product = new Product();

        await ValidateCategoryAsync(input.CategoryId);
        if (input.BrandId.HasValue && !await _context.Brands.AnyAsync(b => b.Id == input.BrandId))
            ModelState.AddModelError(nameof(input.BrandId), "Оберіть існуючий бренд.");
        var sku = CatalogSpecifications.OptionalText(input.SKU);
        if (sku != null && await _context.Products.AnyAsync(p => p.Id != (id ?? 0)
            && EF.Property<string>(p, "NormalizedSKU") == sku.ToLower()))
            ModelState.AddModelError(nameof(input.SKU), "Товар із таким SKU вже існує.");

        // Hold shared definition locks until save commits. A used definition cannot change type concurrently.
        var definitions = await _context.AttributeDefinitions.FromSql(
            $"SELECT * FROM \"AttributeDefinitions\" WHERE \"CategoryId\" = {input.CategoryId} ORDER BY \"Id\" FOR SHARE")
            .AsNoTracking().ToListAsync();
        var specificationErrors = CatalogSpecifications.Parse(input.CategoryId, definitions, input.Specifications, out var values);
        foreach (var error in specificationErrors)
            ModelState.AddModelError(error.Key, error.Message);
        if (!ModelState.IsValid)
        {
            await LoadProductFormAsync(input);
            return View(view, input);
        }

        ApplyInput(product, input);
        CatalogSpecifications.Apply(product, input.CategoryId, values);
        if (!id.HasValue) _context.Products.Add(product);
        try
        {
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
            return RedirectToAction(nameof(Index));
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.ForeignKeyViolation })
        {
            await transaction.RollbackAsync();
            _context.ChangeTracker.Clear();
            ModelState.AddModelError(string.Empty, "SKU вже зайнято або бренд/категорію змінено іншим адміністратором. Перевірте поля.");
            await LoadProductFormAsync(input);
            return View(view, input);
        }
    }

    private async Task LoadProductFormAsync(ProductInput input)
    {
        ViewBag.Categories = new SelectList(await _context.Categories.AsNoTracking().OrderBy(c => c.Name).ToListAsync(), "Id", "Name", input.CategoryId);
        ViewBag.Brands = new SelectList(await _context.Brands.AsNoTracking().OrderBy(b => b.Name).ToListAsync(), "Id", "Name", input.BrandId);
        var definitions = await _context.AttributeDefinitions.AsNoTracking().Where(d => d.CategoryId == input.CategoryId)
            .OrderBy(d => d.SortOrder).ThenBy(d => d.Name).ThenBy(d => d.Id).ToListAsync();
        // Keep posted row order on validation errors so ModelState keys still identify the correct fields.
        foreach (var row in input.Specifications)
        {
            var definition = definitions.SingleOrDefault(d => d.Id == row.AttributeDefinitionId);
            row.Name = definition?.Name ?? "Несумісна характеристика — завантажте характеристики категорії";
            row.Unit = definition?.Unit;
            row.DataType = definition?.DataType ?? AttributeDataType.Text;
        }
        foreach (var definition in definitions.Where(d => !input.Specifications.Any(v => v.AttributeDefinitionId == d.Id)))
            input.Specifications.Add(new SpecificationInput { AttributeDefinitionId = definition.Id,
                Name = definition.Name, DataType = definition.DataType, Unit = definition.Unit });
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
        if (await _context.Products.AnyAsync(p => p.CategoryId == id)
            || await _context.AttributeDefinitions.AnyAsync(d => d.CategoryId == id))
            return await CategoryDeletionErrorAsync();
        _context.Categories.Remove(category);
        try { await _context.SaveChangesAsync(); }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.ForeignKeyViolation })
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
        ModelState.AddModelError(string.Empty, "Категорію не можна видалити: вона містить товари (включно з архівними) або визначення характеристик.");
        await LoadCategoryListAsync();
        return View(nameof(Categories), new CategoryInput());
    }

    private async Task LoadCategoryListAsync() => ViewBag.CategoryList = await _context.Categories.AsNoTracking().OrderBy(c => c.Name).ToListAsync();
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
        product.BrandId = input.BrandId;
        product.SKU = CatalogSpecifications.OptionalText(input.SKU);
        product.IsAvailable = input.IsAvailable;
    }
}
