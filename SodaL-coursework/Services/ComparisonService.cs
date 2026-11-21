using Microsoft.EntityFrameworkCore;
using SodaL_coursework.Data;
using SodaL_coursework.Extensions;
using SodaL_coursework.Models;
using SodaL_coursework.ViewModels;

namespace SodaL_coursework.Services;

public sealed class ComparisonService(ApplicationDbContext db)
{
    private const string Missing = "—";

    public async Task<ComparisonPage> ReadAsync(int[] ids, CancellationToken cancellationToken = default)
    {
        var products = ResolveSelection(ids, await LoadProductsAsync(ids, cancellationToken));
        if (products.Length == 0) return new ComparisonPage([], []);

        var categoryId = products[0].CategoryId;
        var definitions = await db.AttributeDefinitions.AsNoTracking()
            .Where(definition => definition.CategoryId == categoryId && definition.IsComparable)
            .OrderBy(definition => definition.SortOrder).ThenBy(definition => definition.Name).ThenBy(definition => definition.Id)
            .Select(definition => new { definition.Id, definition.Name, definition.DataType, definition.Unit })
            .ToListAsync(cancellationToken);
        var selectedIds = products.Select(product => product.Id).ToArray();
        var definitionIds = definitions.Select(definition => definition.Id).ToArray();
        var values = await db.ProductAttributeValues.AsNoTracking()
            .Where(value => selectedIds.Contains(value.ProductId) && definitionIds.Contains(value.AttributeDefinitionId))
            .ToDictionaryAsync(value => (value.ProductId, value.AttributeDefinitionId), cancellationToken);

        var rows = new List<ComparisonRow>
        {
            Row("Бренд", product => product.Brand ?? Missing),
            Row("SKU", product => product.SKU ?? Missing),
            Row("Ціна", product => $"{product.EffectivePrice:N2} ₴"),
            Row("Наявність", product => product.IsAvailable ? "В наявності" : "Немає в наявності")
        };
        foreach (var definition in definitions)
            rows.Add(Row(definition.Name, product => FormatValue(
                values.GetValueOrDefault((product.Id, definition.Id)), definition.DataType, definition.Unit)));
        return new ComparisonPage(products, rows);

        ComparisonRow Row(string name, Func<ComparisonProduct, string> display) =>
            new(name, products.Select(display).ToArray());
    }

    public async Task<string?> AddAsync(ISession session, int id, CancellationToken cancellationToken = default)
    {
        var ids = ComparisonSession.Read(session);
        var products = await LoadProductsAsync(ids.Append(id).Distinct().ToArray(), cancellationToken);
        var selection = ResolveSelection(ids, products);
        products.TryGetValue(id, out var candidate);
        var message = candidate switch
        {
            null => "Товар недоступний для порівняння.",
            _ when selection.Any(product => product.Id == id) => "Товар уже додано до порівняння.",
            _ when selection.Length > 0 && candidate.CategoryId != selection[0].CategoryId
                => "Можна порівнювати лише товари однієї категорії.",
            _ when selection.Length >= ComparisonSession.Limit => "Можна порівнювати до чотирьох товарів.",
            _ => null
        };
        var selectedIds = selection.Select(product => product.Id);
        ComparisonSession.Write(session, message == null ? selectedIds.Append(id) : selectedIds);
        return message;
    }

    private async Task<Dictionary<int, ComparisonProduct>> LoadProductsAsync(int[] ids, CancellationToken cancellationToken)
    {
        if (ids.Length == 0) return [];
        return await ProductPricingService.QueryPrices(db.Products.AsNoTracking()
                .Where(product => ids.Contains(product.Id) && !product.IsArchived))
            .Select(row => new ComparisonProduct(row.Product.Id, row.Product.CategoryId, row.Product.Category!.Name,
                row.Product.Name, row.Product.Brand == null ? null : row.Product.Brand.Name,
                row.Product.SKU, row.EffectivePrice, row.Product.IsAvailable))
            .ToDictionaryAsync(product => product.Id, cancellationToken);
    }

    private static ComparisonProduct[] ResolveSelection(int[] ids, IReadOnlyDictionary<int, ComparisonProduct> products)
    {
        var selection = ids.Distinct().Where(products.ContainsKey).Select(id => products[id]).ToArray();
        if (selection.Length == 0) return [];

        // A product can have been moved to a different category after it was selected.
        return selection.Where(product => product.CategoryId == selection[0].CategoryId)
            .Take(ComparisonSession.Limit).ToArray();
    }

    private static string FormatValue(ProductAttributeValue? value, AttributeDataType type, string? unit)
    {
        var display = type switch
        {
            AttributeDataType.Text when value?.TextValue != null => CatalogSpecifications.Format(value),
            AttributeDataType.Number when value?.NumberValue != null => CatalogSpecifications.Format(value),
            AttributeDataType.Boolean when value?.BooleanValue is bool boolean => boolean ? "Так" : "Ні",
            _ => null
        };
        if (display == null) return Missing;
        return string.IsNullOrEmpty(unit) ? display : $"{display} {unit}";
    }
}
