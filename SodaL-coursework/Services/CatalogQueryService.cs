using Microsoft.EntityFrameworkCore;
using SodaL_coursework.Data;
using SodaL_coursework.Models;
using SodaL_coursework.ViewModels;

namespace SodaL_coursework.Services;

public sealed class CatalogQueryService(ApplicationDbContext db)
{
    public const int PageSize = 12;

    public async Task<CatalogPage> BrowseAsync(IQueryCollection parameters, CancellationToken cancellationToken = default)
    {
        var query = CatalogQuery.Read(parameters);
        var publicProducts = db.Products.AsNoTracking().Where(product => !product.IsArchived);
        var categories = await db.Categories.AsNoTracking().OrderBy(category => category.Name).ThenBy(category => category.Id)
            .Select(category => new CatalogOption(category.Id, category.Name)).ToListAsync(cancellationToken);
        var brands = await db.Brands.AsNoTracking().Where(brand => brand.Products.Any(product => !product.IsArchived))
            .OrderBy(brand => brand.Name).ThenBy(brand => brand.Id)
            .Select(brand => new CatalogOption(brand.Id, brand.Name)).ToListAsync(cancellationToken);
        var facets = await LoadFacetsAsync(query.CategoryId, parameters, cancellationToken);

        var filtered = publicProducts;
        if (query.CategoryId is int categoryId) filtered = filtered.Where(product => product.CategoryId == categoryId);
        if (query.BrandId is int brandId) filtered = filtered.Where(product => product.BrandId == brandId);
        if (query.Available is bool available) filtered = filtered.Where(product => product.IsAvailable == available);
        if (query.ShowSales) filtered = filtered.Where(product => product.DiscountPercent > 0);
        if (query.SearchString != null)
        {
            var escaped = query.SearchString.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
            var pattern = $"%{escaped}%";
            filtered = filtered.Where(product =>
                EF.Functions.ILike(product.Name, pattern, "\\")
                || (product.SKU != null && EF.Functions.ILike(product.SKU, pattern, "\\"))
                || (product.Brand != null && EF.Functions.ILike(product.Brand.Name, pattern, "\\")));
        }

        foreach (var facet in facets)
        {
            var id = facet.Id;
            var filter = facet.Filter;
            if (filter.Text.Length > 0)
                filtered = filtered.Where(product => product.AttributeValues.Any(value =>
                    value.AttributeDefinitionId == id && value.TextValue != null && filter.Text.Contains(value.TextValue)));
            if (filter.Minimum.HasValue || filter.Maximum.HasValue)
            {
                var minimum = filter.Minimum;
                var maximum = filter.Maximum;
                filtered = filtered.Where(product => product.AttributeValues.Any(value =>
                    value.AttributeDefinitionId == id && value.NumberValue != null
                    && (minimum == null || value.NumberValue >= minimum)
                    && (maximum == null || value.NumberValue <= maximum)));
            }
            if (filter.Boolean is bool boolean)
                filtered = filtered.Where(product => product.AttributeValues.Any(value =>
                    value.AttributeDefinitionId == id && value.BooleanValue == boolean));
        }

        var priced = ProductPricingService.QueryPrices(filtered);
        if (query.MinPrice is decimal minPrice) priced = priced.Where(product => product.EffectivePrice >= minPrice);
        if (query.MaxPrice is decimal maxPrice) priced = priced.Where(product => product.EffectivePrice <= maxPrice);
        var ordered = query.Sort switch
        {
            "price-asc" => priced.OrderBy(product => product.EffectivePrice),
            "price-desc" => priced.OrderByDescending(product => product.EffectivePrice),
            "name-asc" => priced.OrderBy(product => product.Product.Name),
            "name-desc" => priced.OrderByDescending(product => product.Product.Name),
            _ => priced.OrderBy(product => product.Product.Id)
        };

        var total = await priced.CountAsync(cancellationToken);
        var pageCount = Math.Max(1, (int)((total + (long)PageSize - 1) / PageSize));
        var page = Math.Min(query.Page, pageCount);
        var products = await ordered.ThenBy(product => product.Product.Id)
            .Skip((page - 1) * PageSize).Take(PageSize)
            .Select(row => new CatalogProduct(row.Product.Id, row.Product.Name, row.Product.ImageUrl,
                row.Product.Brand == null ? null : row.Product.Brand.Name,
                row.Product.Price, row.EffectivePrice, row.Product.DiscountPercent, row.Product.IsAvailable))
            .ToListAsync(cancellationToken);
        return new CatalogPage(query, categories, brands, facets, products, total, page, pageCount);
    }

    private async Task<IReadOnlyList<CatalogFacet>> LoadFacetsAsync(int? categoryId, IQueryCollection parameters,
        CancellationToken cancellationToken)
    {
        if (!categoryId.HasValue) return [];
        var definitions = await db.AttributeDefinitions.AsNoTracking()
            .Where(definition => definition.CategoryId == categoryId && definition.IsFilterable)
            .OrderBy(definition => definition.SortOrder).ThenBy(definition => definition.Name).ThenBy(definition => definition.Id)
            .Select(definition => new { definition.Id, definition.Name, definition.DataType, definition.Unit })
            .ToListAsync(cancellationToken);
        var textIds = definitions.Where(definition => definition.DataType == AttributeDataType.Text)
            .Select(definition => definition.Id).ToArray();
        var textOptions = textIds.Length == 0 ? [] : await db.ProductAttributeValues.AsNoTracking()
            .Where(value => textIds.Contains(value.AttributeDefinitionId) && value.TextValue != null
                && value.Product.CategoryId == categoryId && !value.Product.IsArchived)
            .Select(value => new { value.AttributeDefinitionId, Text = value.TextValue! })
            .Distinct().OrderBy(value => value.Text).ToListAsync(cancellationToken);
        var options = textOptions.ToLookup(value => value.AttributeDefinitionId, value => value.Text);
        return definitions.Select(definition => new CatalogFacet(definition.Id, definition.Name, definition.DataType,
            definition.Unit, options[definition.Id].ToArray(),
            CatalogQuery.ReadAttribute(parameters, definition.Id, definition.DataType))).ToArray();
    }
}
