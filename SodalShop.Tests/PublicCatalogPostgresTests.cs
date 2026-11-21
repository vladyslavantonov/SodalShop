using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using SodaL_coursework.Extensions;
using SodaL_coursework.Models;
using SodaL_coursework.Services;
using SodaL_coursework.ViewModels;
using Xunit;

namespace SodalShop.Tests;

public sealed partial class CatalogPostgresTests
{
    [PostgresFact]
    public async Task CatalogPricesMatchCustomerPricingAtMidpointsAndSchemaLimits()
    {
        await using var db = fixture.CreateContext();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var category = new Category { Name = "Effective price fixture" };
        var products = new[]
        {
            Hardware("Z midpoint", category, 10.01m, 50),
            Hardware("A lower", category, 9.99m, 50),
            Hardware("M discount", category, 1234m, 35),
            Hardware("B minimum", category, 0.01m, 50),
            Hardware("C free", category, 100m, 100),
            Hardware("X schema limit", category, 9999999999999999.99m, 50),
            Hardware("W wide amount below midpoint", category, 9999999999999999.51m, 1),
            Hardware("Y full price", category, 9999999999999999.99m),
            Hardware("D one percent", category, 1m, 99)
        };
        db.AddRange(products);
        await db.SaveChangesAsync();
        var catalog = new CatalogQueryService(db);
        var pricing = new ProductPricingService();
        var prefix = $"?categoryId={category.Id}";
        var result = await Browse(catalog, prefix + "&sort=price-asc");
        var expected = products.OrderBy(pricing.GetUnitPrice).ThenBy(product => product.Id).ToArray();
        Assert.Equal(expected.Select(product => product.Id), result.Products.Select(product => product.Id));
        Assert.Equal(expected.Select(pricing.GetUnitPrice), result.Products.Select(product => product.EffectivePrice));
        var midpoint = Assert.Single((await Browse(catalog, prefix + "&minPrice=5.01&maxPrice=5.01")).Products);
        Assert.Equal(products[0].Id, midpoint.Id);
        Assert.Equal(5.01m, midpoint.EffectivePrice);
        Assert.Equal(products[1].Id, Assert.Single((await Browse(catalog, prefix + "&minPrice=5&maxPrice=5")).Products).Id);
        Assert.Equal("W wide amount below midpoint", Assert.Single((await Browse(catalog,
            prefix + "&minPrice=9899999999999999.51&maxPrice=9899999999999999.51")).Products).Name);
        Assert.Empty((await Browse(catalog, prefix + "&minPrice=5.01&maxPrice=5")).Products);
        Assert.Equal(products.OrderByDescending(pricing.GetUnitPrice).ThenBy(product => product.Id).Select(product => product.Id),
            (await Browse(catalog, prefix + "&sort=price-desc")).Products.Select(product => product.Id));
    }

    [PostgresFact]
    public async Task BaseAndTypedFiltersCombineAndOptionsAreDistinctPublicAndCategoryScoped()
    {
        await using var db = fixture.CreateContext();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var category = new Category { Name = "Technical filters fixture" };
        var other = new Category { Name = "Other filter category" };
        var brand = new Brand { Name = "Filter North" };
        var otherBrand = new Brand { Name = "Filter South" };
        var text = Definition(category, "Memory", AttributeDataType.Text);
        var number = Definition(category, "Capacity", AttributeDataType.Number, "GB");
        var boolean = Definition(category, "Dual mode", AttributeDataType.Boolean);
        var hidden = Definition(category, "Hidden", AttributeDataType.Text);
        hidden.IsFilterable = false;
        var foreign = Definition(other, "Foreign memory", AttributeDataType.Text);

        Product Add(string name, string memory, decimal capacity, bool? dual, Brand maker,
            bool available = true, bool archived = false)
        {
            var product = Hardware(name, category, 100m, 20);
            product.Brand = maker;
            product.IsAvailable = available;
            product.IsArchived = archived;
            product.AttributeValues.Add(new() { AttributeDefinition = text, TextValue = memory });
            product.AttributeValues.Add(new() { AttributeDefinition = number, NumberValue = capacity });
            if (dual.HasValue) product.AttributeValues.Add(new() { AttributeDefinition = boolean, BooleanValue = dual });
            db.Add(product);
            return product;
        }

        var first = Add("Series A", "GDDR6", 12m, false, brand);
        var second = Add("Series B", "GDDR7", 16m, false, brand);
        Add("Series C", "GDDR6", 8m, false, brand);
        var unavailable = Add("Series D", "GDDR7", 16m, true, brand, available: false);
        var unspecified = Add("Series E", "GDDR7", 16m, null, brand);
        Add("Series F", "GDDR7", 16m, false, otherBrand);
        Add("Series G", "Archived only", 16m, false, brand, archived: true);
        Add("Series H", "GDDR6X", 12.125m, false, brand);
        db.AddRange(hidden, foreign, Hardware("Series Z", other));
        await db.SaveChangesAsync();

        var catalog = new CatalogQueryService(db);
        var prefix = $"?categoryId={category.Id}";
        var page = await Browse(catalog, prefix);
        Assert.Equal(7, page.Total);
        Assert.Contains(page.Brands, option => option.Id == brand.Id);
        Assert.DoesNotContain(page.Facets, facet => facet.Id == hidden.Id || facet.Id == foreign.Id);
        Assert.Equal(new[] { "GDDR6", "GDDR6X", "GDDR7" }, page.Facets.Single(facet => facet.Id == text.Id).Options);
        Assert.Equal("GB", page.Facets.Single(facet => facet.Id == number.Id).Unit);

        var combined = await Browse(catalog, prefix + $"&brandId={brand.Id}&available=true&showSales=true"
            + $"&searchString=sErIeS&minPrice=80&maxPrice=80&text.{text.Id}=GDDR6&text.{text.Id}=GDDR7"
            + $"&min.{number.Id}=12&max.{number.Id}=16&bool.{boolean.Id}=false&sort=name-desc"
            + $"&text.{hidden.Id}=forged&text.{foreign.Id}=forged&bool.{text.Id}=true");
        Assert.Equal(new[] { second.Id, first.Id }, combined.Products.Select(product => product.Id));
        Assert.Equal(unavailable.Id, Assert.Single((await Browse(catalog, prefix
            + $"&available=false&bool.{boolean.Id}=true")).Products).Id);
        Assert.DoesNotContain(unspecified.Id, (await Browse(catalog, prefix + $"&bool.{boolean.Id}=false"))
            .Products.Select(product => product.Id));
        Assert.Single((await Browse(catalog, prefix + $"&min.{number.Id}=12.125&max.{number.Id}=12.125")).Products);
        Assert.Empty((await Browse(catalog, prefix + $"&min.{number.Id}=17")).Products);
        Assert.Equal(7, (await Browse(catalog, prefix + $"&min.{number.Id}=bogus&bool.{boolean.Id}=bogus")).Total);
        Assert.Equal(1, (await Browse(catalog, $"?categoryId={other.Id}&text.{text.Id}=GDDR6")).Total);
    }

    [PostgresFact]
    public async Task SearchMatchesNameSkuAndBrandTreatingWildcardsAsLiteral()
    {
        await using var db = fixture.CreateContext();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var category = new Category { Name = "Search fixture" };
        var nameMatch = Hardware(@"North%_\One", category);
        var skuMatch = Hardware("Unrelated label", category);
        skuMatch.SKU = "NORTH-SKU";
        var brandMatch = Hardware("Another label", category);
        brandMatch.Brand = new Brand { Name = "north systems" };
        var archived = Hardware("North hidden", category);
        archived.IsArchived = true;
        db.AddRange(nameMatch, skuMatch, brandMatch, archived, Hardware("South", category));
        await db.SaveChangesAsync();

        var catalog = new CatalogQueryService(db);
        var prefix = $"?categoryId={category.Id}&searchString=";
        var page = await Browse(catalog, prefix + "NoRtH&sort=name-asc");
        Assert.Equal(new[] { brandMatch.Id, nameMatch.Id, skuMatch.Id }, page.Products.Select(product => product.Id));
        Assert.Equal(nameMatch.Id, Assert.Single((await Browse(catalog, prefix + "%25%5F%5C")).Products).Id);
        Assert.Equal(skuMatch.Id, Assert.Single((await Browse(catalog, prefix + "north-sku")).Products).Id);
        Assert.Equal(brandMatch.Id, Assert.Single((await Browse(catalog, prefix + "north%20systems")).Products).Id);
        var legacy = Assert.Single((await Browse(catalog, "?searchString=Legacy%20fixture")).Products);
        Assert.Equal(-200, legacy.Id);
        Assert.Null(legacy.Brand);
        Assert.Equal(80.24m, legacy.EffectivePrice);
    }

    [PostgresFact]
    public async Task PaginationPreservesFiltersAndSortAndClampsInvalidPages()
    {
        await using var db = fixture.CreateContext();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var category = new Category { Name = "Pagination fixture" };
        var brand = new Brand { Name = "Pagination brand" };
        var text = Definition(category, "Paginated type", AttributeDataType.Text);
        var products = Enumerable.Range(0, 26).Select(index =>
        {
            var product = Hardware($"Paged {index:D2}", category, 20m, 25);
            product.Brand = brand;
            product.IsAvailable = index != 25;
            product.AttributeValues.Add(new()
                { AttributeDefinition = text, TextValue = index % 2 == 0 ? "Mode A & B" : "Mode C" });
            return product;
        }).ToArray();
        db.AddRange(products);
        await db.SaveChangesAsync();

        var catalog = new CatalogQueryService(db);
        var prefix = $"?categoryId={category.Id}&brandId={brand.Id}&searchString=Paged&available=true"
            + $"&minPrice=15&maxPrice=15&showSales=true&sort=name-desc&text.{text.Id}=Mode%20A%20%26%20B&text.{text.Id}=Mode%20C";
        var first = await Browse(catalog, prefix + "&page=-5");
        Assert.Equal((25, 1, 3), (first.Total, first.Page, first.PageCount));
        Assert.Equal(products.Take(25).Reverse().Take(12).Select(product => product.Id), first.Products.Select(product => product.Id));
        var second = await Browse(catalog, first.PageQueryString(2));
        Assert.Equal((25, 2), (second.Total, second.Page));
        Assert.Equal(new[] { "Mode A & B", "Mode C" }, Assert.Single(second.Facets).Filter.Text);
        Assert.Equal(products.Take(25).Reverse().Skip(12).Take(12).Select(product => product.Id), second.Products.Select(product => product.Id));
        var last = await Browse(catalog, prefix + "&page=2147483647");
        Assert.Equal(3, last.Page);
        Assert.Equal(products[0].Id, Assert.Single(last.Products).Id);
        Assert.Equal(1, (await Browse(catalog, prefix + "&page=2147483648")).Page);
        Assert.Equal(1, (await Browse(catalog, prefix + "&page=bogus")).Page);
        Assert.Equal(1, (await Browse(catalog, "?searchString=does-not-exist&page=100")).Page);

        var defaultPage = await Browse(catalog, $"?categoryId={category.Id}");
        var tiedPage = await Browse(catalog, $"?categoryId={category.Id}&sort=price-desc");
        Assert.Equal(products.OrderBy(product => product.Id).Take(12).Select(product => product.Id), defaultPage.Products.Select(product => product.Id));
        Assert.Equal(defaultPage.Products.Select(product => product.Id), tiedPage.Products.Select(product => product.Id));
    }

    [PostgresFact]
    public async Task ComparisonEnforcesLimitCategoryAndArchiveAndRendersMissingValues()
    {
        await using var db = fixture.CreateContext();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var category = new Category { Name = "Comparison fixture" };
        var other = new Category { Name = "Other comparison category" };
        var numeric = Definition(category, "Capacity", AttributeDataType.Number, "GB", 1);
        var boolean = Definition(category, "Feature", AttributeDataType.Boolean, sortOrder: 2);
        var noValues = Definition(category, "No values", AttributeDataType.Text, sortOrder: 3);
        var hidden = Definition(category, "Hidden comparison", AttributeDataType.Text);
        hidden.IsComparable = false;
        var unrelated = Definition(other, "Foreign comparison", AttributeDataType.Number);
        var products = Enumerable.Range(0, 5).Select(index => Hardware($"Compare {index}", category, 10.01m, 50)).ToArray();
        products[0].Brand = new Brand { Name = "Comparison brand" };
        products[0].SKU = "COMPARE-1";
        products[0].AttributeValues.Add(new() { AttributeDefinition = numeric, NumberValue = 12.125m });
        products[0].AttributeValues.Add(new() { AttributeDefinition = boolean, BooleanValue = false });
        products[0].AttributeValues.Add(new() { AttributeDefinition = hidden, TextValue = "Hidden" });
        products[1].IsAvailable = false;
        var foreign = Hardware("Different category", other);
        var archived = Hardware("Archived comparison", category);
        archived.IsArchived = true;
        db.AddRange(products);
        db.AddRange(foreign, archived, noValues, unrelated);
        await db.SaveChangesAsync();

        var comparison = new ComparisonService(db);
        var session = new TestSession();
        Assert.Null(await comparison.AddAsync(session, products[0].Id));
        Assert.NotNull(await comparison.AddAsync(session, products[0].Id));
        Assert.NotNull(await comparison.AddAsync(session, foreign.Id));
        Assert.NotNull(await comparison.AddAsync(session, archived.Id));
        Assert.NotNull(await comparison.AddAsync(session, int.MaxValue));
        Assert.Equal(products[0].Id, Assert.Single(ComparisonSession.Read(session)));
        foreach (var product in products.Skip(1).Take(3))
            Assert.Null(await comparison.AddAsync(session, product.Id));
        Assert.NotNull(await comparison.AddAsync(session, products[4].Id));

        var page = await comparison.ReadAsync(ComparisonSession.Read(session));
        Assert.Equal(products.Take(4).Select(product => product.Id), page.Products.Select(product => product.Id));
        Assert.Equal(new[] { "Бренд", "SKU", "Ціна", "Наявність", "Capacity", "Feature", "No values" },
            page.Rows.Select(row => row.Name));
        Assert.Equal(new[] { "12.125 GB", "—", "—", "—" }, page.Rows[4].Values);
        Assert.Equal(new[] { "Ні", "—", "—", "—" }, page.Rows[5].Values);
        Assert.All(page.Rows[6].Values, value => Assert.Equal("—", value));
        Assert.Equal("Comparison brand", page.Rows[0].Values[0]);
        Assert.Equal("—", page.Rows[0].Values[1]);
        Assert.Equal("COMPARE-1", page.Rows[1].Values[0]);
        Assert.Equal("—", page.Rows[1].Values[1]);
        Assert.Equal(5.01m, page.Products[0].EffectivePrice);
        Assert.False(page.Products[1].IsAvailable);

        products[1].IsArchived = true;
        products[2].Category = other;
        await db.SaveChangesAsync();
        Assert.Equal(new[] { products[0].Id, products[3].Id }, (await comparison.ReadAsync(ComparisonSession.Read(session)))
            .Products.Select(product => product.Id));
        Assert.Null(await comparison.AddAsync(session, products[4].Id));
        Assert.Equal(new[] { products[0].Id, products[3].Id, products[4].Id }, ComparisonSession.Read(session));
        Assert.Empty(ComparisonSession.Read(new TestSession()));
    }

    [PostgresFact]
    public async Task DemoScriptCanBeReappliedWithoutDuplicatesOrOverwritingExistingProducts()
    {
        await using var db = fixture.CreateContext();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var sql = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "phase-2b-demo.sql"));
        await db.Database.ExecuteSqlRawAsync(sql);
        var demo = db.Products.AsNoTracking().Where(product => product.SKU!.StartsWith("P2B-DEMO-"));
        var originals = await demo.OrderBy(product => product.Id).Select(product => product.Id).ToArrayAsync();
        Assert.Equal(26, originals.Length);
        var categories = db.Categories.Where(category => category.Name.StartsWith("Demo - "));
        var brands = db.Brands.Where(brand => brand.Name.StartsWith("Demo "));
        var definitions = db.AttributeDefinitions.Where(definition => categories.Any(category => category.Id == definition.CategoryId));
        var values = db.ProductAttributeValues.Where(value => originals.Contains(value.ProductId));
        Assert.Equal(8, await categories.CountAsync());
        Assert.Equal(4, await brands.CountAsync());
        Assert.Equal(24, await definitions.CountAsync());
        Assert.Equal(77, await values.CountAsync());

        await demo.Where(product => product.Id == originals[0]).ExecuteUpdateAsync(setters => setters
            .SetProperty(product => product.IsArchived, true).SetProperty(product => product.Price, 42.25m));
        await db.Database.ExecuteSqlRawAsync(sql);
        Assert.Equal(originals, await demo.OrderBy(product => product.Id).Select(product => product.Id).ToArrayAsync());
        Assert.Equal(8, await categories.CountAsync());
        Assert.Equal(4, await brands.CountAsync());
        Assert.Equal(24, await definitions.CountAsync());
        Assert.Equal(77, await values.CountAsync());
        var edited = await demo.SingleAsync(product => product.Id == originals[0]);
        Assert.True(edited.IsArchived);
        Assert.Equal(42.25m, edited.Price);
        Assert.Null((await db.Products.FindAsync(-200))!.SKU);
    }

    private static Task<CatalogPage> Browse(CatalogQueryService catalog, string query) =>
        catalog.BrowseAsync(new QueryCollection(QueryHelpers.ParseQuery(query)));

    private static Product Hardware(string name, Category category, decimal price = 100m, int discount = 0) => new()
    {
        Name = name, Category = category, Price = price, DiscountPercent = discount, Description = "Phase 2B test fixture"
    };

    private static AttributeDefinition Definition(Category category, string name, AttributeDataType type,
        string? unit = null, int sortOrder = 0) => new()
    {
        Category = category, Name = name, DataType = type, Unit = unit, SortOrder = sortOrder,
        IsFilterable = true, IsComparable = true
    };

    private sealed class TestSession : ISession
    {
        private readonly Dictionary<string, byte[]> _values = [];

        public bool IsAvailable => true;
        public string Id { get; } = Guid.NewGuid().ToString();
        public IEnumerable<string> Keys => _values.Keys;
        public Task LoadAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CommitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public bool TryGetValue(string key, [NotNullWhen(true)] out byte[]? value) => _values.TryGetValue(key, out value);
        public void Set(string key, byte[] value) => _values[key] = value;
        public void Remove(string key) => _values.Remove(key);
        public void Clear() => _values.Clear();
    }
}
