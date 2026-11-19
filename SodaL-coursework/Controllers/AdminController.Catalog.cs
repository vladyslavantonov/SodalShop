using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SodaL_coursework.Models;
using SodaL_coursework.Security;
using SodaL_coursework.Services;
using SodaL_coursework.ViewModels;

namespace SodaL_coursework.Controllers;

public partial class AdminController
{
    [HttpGet, Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Brands()
    {
        await LoadBrandsAsync();
        return View(new BrandInput());
    }

    [HttpPost, Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> AddBrand(BrandInput input)
    {
        await ValidateBrandAsync(input, 0);
        if (ModelState.IsValid)
        {
            _context.Brands.Add(new Brand { Name = input.Name.Trim() });
            if (await SaveCatalogAsync()) return RedirectToAction(nameof(Brands));
        }
        await LoadBrandsAsync();
        return View(nameof(Brands), input);
    }

    [HttpGet, Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> EditBrand(int id)
    {
        var brand = await _context.Brands.AsNoTracking().SingleOrDefaultAsync(b => b.Id == id);
        return brand == null ? NotFound() : View(new BrandInput { Name = brand.Name });
    }

    [HttpPost, Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> EditBrand([FromRoute] int id, BrandInput input)
    {
        var brand = await _context.Brands.FindAsync(id);
        if (brand == null) return NotFound();
        await ValidateBrandAsync(input, id);
        if (ModelState.IsValid)
        {
            brand.Name = input.Name.Trim();
            if (await SaveCatalogAsync()) return RedirectToAction(nameof(Brands));
        }
        return View(input);
    }

    [HttpPost, Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> DeleteBrand(int id)
    {
        if (!ModelState.IsValid || id <= 0) return BadRequest();
        var brand = await _context.Brands.FindAsync(id);
        if (brand == null) return NotFound();
        if (await _context.Products.AnyAsync(p => p.BrandId == id))
            ModelState.AddModelError(string.Empty, "Бренд містить товари, включно з архівними. Видалення заборонено.");
        else
        {
            _context.Brands.Remove(brand);
            if (await SaveCatalogAsync()) return RedirectToAction(nameof(Brands));
        }
        await LoadBrandsAsync();
        return View(nameof(Brands), new BrandInput());
    }

    [HttpGet, Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> AttributeDefinitions(int categoryId)
    {
        if (!await LoadDefinitionsAsync(categoryId)) return NotFound();
        return View(new AttributeDefinitionInput());
    }

    [HttpPost, Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> AddAttributeDefinition(int categoryId, AttributeDefinitionInput input)
    {
        if (!await LoadDefinitionsAsync(categoryId)) return NotFound();
        await ValidateDefinitionAsync(categoryId, input, 0);
        if (ModelState.IsValid)
        {
            var definition = new AttributeDefinition { CategoryId = categoryId };
            ApplyDefinition(definition, input);
            _context.AttributeDefinitions.Add(definition);
            if (await SaveCatalogAsync()) return RedirectToAction(nameof(AttributeDefinitions), new { categoryId });
        }
        return View(nameof(AttributeDefinitions), input);
    }

    [HttpGet, Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> EditAttributeDefinition(int id)
    {
        var definition = await _context.AttributeDefinitions.AsNoTracking().SingleOrDefaultAsync(d => d.Id == id);
        if (definition == null) return NotFound();
        await LoadDefinitionsAsync(definition.CategoryId);
        return View(new AttributeDefinitionInput { Name = definition.Name, DataType = definition.DataType,
            Unit = definition.Unit, IsFilterable = definition.IsFilterable,
            IsComparable = definition.IsComparable, SortOrder = definition.SortOrder });
    }

    [HttpPost, Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> EditAttributeDefinition([FromRoute] int id, AttributeDefinitionInput input)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();
        // Serialize type changes with product specification writes, which take FOR SHARE.
        var definition = await _context.AttributeDefinitions.FromSql(
            $"SELECT * FROM \"AttributeDefinitions\" WHERE \"Id\" = {id} FOR UPDATE").SingleOrDefaultAsync();
        if (definition == null) return NotFound();
        await LoadDefinitionsAsync(definition.CategoryId);
        await ValidateDefinitionAsync(definition.CategoryId, input, id);
        if (definition.DataType != input.DataType && await _context.ProductAttributeValues.AnyAsync(v => v.AttributeDefinitionId == id))
            ModelState.AddModelError(nameof(input.DataType), "Тип використаної характеристики змінити не можна. Спочатку явно видаліть її значення з товарів.");
        if (ModelState.IsValid)
        {
            ApplyDefinition(definition, input);
            if (await SaveCatalogAsync())
            {
                await transaction.CommitAsync();
                return RedirectToAction(nameof(AttributeDefinitions), new { categoryId = definition.CategoryId });
            }
        }
        return View(input);
    }

    [HttpPost, Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> DeleteAttributeDefinition(int id)
    {
        if (!ModelState.IsValid || id <= 0) return BadRequest();
        var definition = await _context.AttributeDefinitions.FindAsync(id);
        if (definition == null) return NotFound();
        var categoryId = definition.CategoryId;
        if (await _context.ProductAttributeValues.AnyAsync(v => v.AttributeDefinitionId == id))
            ModelState.AddModelError(string.Empty, "Характеристика має значення у товарах. Видалення заборонено.");
        else
        {
            _context.AttributeDefinitions.Remove(definition);
            if (await SaveCatalogAsync()) return RedirectToAction(nameof(AttributeDefinitions), new { categoryId });
        }
        await LoadDefinitionsAsync(categoryId);
        return View(nameof(AttributeDefinitions), new AttributeDefinitionInput());
    }

    private async Task ValidateBrandAsync(BrandInput input, int id)
    {
        var name = input.Name?.Trim().ToLower() ?? string.Empty;
        if (await _context.Brands.AnyAsync(b => b.Id != id && EF.Property<string>(b, "NormalizedName") == name))
            ModelState.AddModelError(nameof(input.Name), "Бренд із такою назвою вже існує.");
    }

    private async Task ValidateDefinitionAsync(int categoryId, AttributeDefinitionInput input, int id)
    {
        var name = input.Name?.Trim().ToLower() ?? string.Empty;
        if (!Enum.IsDefined(input.DataType)) ModelState.AddModelError(nameof(input.DataType), "Оберіть підтримуваний тип.");
        if (await _context.AttributeDefinitions.AnyAsync(d => d.Id != id && d.CategoryId == categoryId
            && EF.Property<string>(d, "NormalizedName") == name))
            ModelState.AddModelError(nameof(input.Name), "Характеристика з такою назвою вже існує в категорії.");
    }

    private async Task LoadBrandsAsync() => ViewBag.BrandList = await _context.Brands.AsNoTracking().OrderBy(b => b.Name)
        .Select(b => new BrandListItem(b.Id, b.Name, b.Products.Count)).ToListAsync();

    private async Task<bool> LoadDefinitionsAsync(int categoryId)
    {
        var category = await _context.Categories.AsNoTracking().SingleOrDefaultAsync(c => c.Id == categoryId);
        if (category == null) return false;
        ViewBag.CategoryId = categoryId;
        ViewBag.CategoryName = category.Name;
        ViewBag.DefinitionList = await _context.AttributeDefinitions.AsNoTracking().Where(d => d.CategoryId == categoryId)
            .OrderBy(d => d.SortOrder).ThenBy(d => d.Name).ThenBy(d => d.Id)
            .Select(d => new DefinitionListItem(d.Id, d.Name, d.DataType, d.Unit, d.IsFilterable,
                d.IsComparable, d.SortOrder, d.Values.Count)).ToListAsync();
        return true;
    }

    private static void ApplyDefinition(AttributeDefinition definition, AttributeDefinitionInput input)
    {
        definition.Name = input.Name.Trim();
        definition.Unit = CatalogSpecifications.OptionalText(input.Unit);
        definition.DataType = input.DataType;
        definition.IsFilterable = input.IsFilterable;
        definition.IsComparable = input.IsComparable;
        definition.SortOrder = input.SortOrder;
    }

    private async Task<bool> SaveCatalogAsync()
    {
        try { await _context.SaveChangesAsync(); return true; }
        catch (DbUpdateConcurrencyException)
        {
            _context.ChangeTracker.Clear();
            ModelState.AddModelError(string.Empty, "Запис уже змінено або видалено. Оновіть сторінку.");
            return false;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.ForeignKeyViolation })
        {
            _context.ChangeTracker.Clear();
            ModelState.AddModelError(string.Empty, "Назва вже зайнята або запис використовується/змінений. Оновіть сторінку та перевірте дані.");
            return false;
        }
    }
}
