using System.Globalization;
using Microsoft.AspNetCore.Http.Extensions;
using SodaL_coursework.Models;
using SodaL_coursework.Services;

namespace SodaL_coursework.ViewModels;

public sealed record CatalogQuery(int? CategoryId, int? BrandId, string? SearchString,
    decimal? MinPrice, decimal? MaxPrice, bool? Available, bool ShowSales, string Sort, int Page)
{
    public static CatalogQuery Read(IQueryCollection query) => new(
        PositiveInt(query["categoryId"]), PositiveInt(query["brandId"]),
        CatalogSpecifications.OptionalText(query["searchString"].FirstOrDefault()?.Replace("\0", "")),
        ReadDecimal(query["minPrice"], nonNegative: true), ReadDecimal(query["maxPrice"], nonNegative: true),
        ReadBoolean(query["available"]), ReadBoolean(query["showSales"]) == true,
        ReadSort(query["sort"].FirstOrDefault()), PositiveInt(query["page"]) ?? 1);

    public static CatalogAttributeFilter ReadAttribute(IQueryCollection query, int id, AttributeDataType type) => new(
        type == AttributeDataType.Text
            ? query[$"text.{id}"].OfType<string>().Where(value => value.Length is > 0 and <= 2000 && !value.Contains('\0'))
                .Distinct(StringComparer.Ordinal).ToArray()
            : [],
        type == AttributeDataType.Number ? ReadDecimal(query[$"min.{id}"]) : null,
        type == AttributeDataType.Number ? ReadDecimal(query[$"max.{id}"]) : null,
        type == AttributeDataType.Boolean ? ReadBoolean(query[$"bool.{id}"]) : null);

    public string PageQueryString(int page, IReadOnlyList<CatalogFacet> facets)
    {
        var query = new QueryBuilder();
        Add("categoryId", CategoryId);
        Add("brandId", BrandId);
        Add("searchString", SearchString);
        Add("minPrice", MinPrice);
        Add("maxPrice", MaxPrice);
        Add("available", Available?.ToString().ToLowerInvariant());
        if (ShowSales) Add("showSales", "true");
        if (Sort.Length > 0) Add("sort", Sort);
        foreach (var facet in facets)
        {
            foreach (var value in facet.Filter.Text)
                Add($"text.{facet.Id}", value);
            Add($"min.{facet.Id}", facet.Filter.Minimum);
            Add($"max.{facet.Id}", facet.Filter.Maximum);
            Add($"bool.{facet.Id}", facet.Filter.Boolean?.ToString().ToLowerInvariant());
        }
        Add("page", page);
        return query.ToQueryString().ToString();

        void Add(string key, object? value)
        {
            if (value != null)
                query.Add(key, Convert.ToString(value, CultureInfo.InvariantCulture)!);
        }
    }

    public static string Number(decimal? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "";

    private static int? PositiveInt(string? raw) =>
        int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var value) && value > 0 ? value : null;

    private static decimal? ReadDecimal(string? raw, bool nonNegative = false) =>
        raw != null && CatalogSpecifications.TryParseNumber(raw.Trim(), out var value) && (!nonNegative || value >= 0)
            ? value : null;

    private static bool? ReadBoolean(string? raw) => bool.TryParse(raw, out var value) ? value : null;

    private static string ReadSort(string? sort) => sort switch
    {
        "price-asc" or "price-desc" or "name-asc" or "name-desc" => sort,
        _ => ""
    };
}
