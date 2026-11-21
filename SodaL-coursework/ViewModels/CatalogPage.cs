using SodaL_coursework.Models;

namespace SodaL_coursework.ViewModels;

public sealed record CatalogOption(int Id, string Name);

public sealed record CatalogProduct(int Id, string Name, string? ImageUrl, string? Brand,
    decimal BasePrice, decimal EffectivePrice, int DiscountPercent, bool IsAvailable);

public sealed record CatalogAttributeFilter(string[] Text, decimal? Minimum, decimal? Maximum, bool? Boolean);

public sealed record CatalogFacet(int Id, string Name, AttributeDataType Type, string? Unit,
    IReadOnlyList<string> Options, CatalogAttributeFilter Filter);

public sealed record CatalogPage(CatalogQuery Query, IReadOnlyList<CatalogOption> Categories, IReadOnlyList<CatalogOption> Brands,
    IReadOnlyList<CatalogFacet> Facets, IReadOnlyList<CatalogProduct> Products, int Total, int Page, int PageCount)
{
    public string PageQueryString(int page) => Query.PageQueryString(page, Facets);
}
