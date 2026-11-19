using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SodaL_coursework.Controllers;
using SodaL_coursework.Models;
using SodaL_coursework.Security;
using SodaL_coursework.Services;
using SodaL_coursework.ViewModels;
using Xunit;

namespace SodalShop.Tests;

public class CatalogSpecificationTests
{
    [Theory]
    [InlineData(AttributeDataType.Text, "  GDDR7  ", "GDDR7")]
    [InlineData(AttributeDataType.Number, "12.125", "12.125")]
    [InlineData(AttributeDataType.Number, "-0.5", "-0.5")]
    [InlineData(AttributeDataType.Boolean, "true", "true")]
    [InlineData(AttributeDataType.Boolean, "false", "false")]
    public void ParsesIntoExactlyTheMatchingTypedColumn(AttributeDataType type, string raw, string expected)
    {
        Assert.Empty(Parse(type, raw, out var values));
        var value = Assert.Single(values);
        Assert.Equal(expected, CatalogSpecifications.Format(value));
        Assert.Equal(type == AttributeDataType.Text, value.TextValue != null);
        Assert.Equal(type == AttributeDataType.Number, value.NumberValue.HasValue);
        Assert.Equal(type == AttributeDataType.Boolean, value.BooleanValue.HasValue);
    }

    [Theory]
    [InlineData(AttributeDataType.Number, "12 GB")]
    [InlineData(AttributeDataType.Number, "1,5")]
    [InlineData(AttributeDataType.Number, "1,000")]
    [InlineData(AttributeDataType.Number, "1e3")]
    [InlineData(AttributeDataType.Number, "NaN")]
    [InlineData(AttributeDataType.Number, "79228162514264337593543950336")]
    [InlineData(AttributeDataType.Number, "1.12345678901234567890123456789")]
    [InlineData(AttributeDataType.Number, "0.00000000000000000000000000001")]
    [InlineData(AttributeDataType.Boolean, "1")]
    [InlineData(AttributeDataType.Boolean, "yes")]
    [InlineData((AttributeDataType)99, "anything")]
    public void RejectsInvalidTypedValues(AttributeDataType type, string raw)
    {
        Assert.Single(Parse(type, raw, out var values));
        Assert.Empty(values);
    }

    [Fact]
    public void TextLengthBoundaryAndBlankRemovalAreExplicit()
    {
        Assert.Empty(Parse(AttributeDataType.Text, new string('x', 2000), out _));
        Assert.Single(Parse(AttributeDataType.Text, new string('x', 2001), out _));
        foreach (var type in Enum.GetValues<AttributeDataType>())
        {
            Assert.Empty(Parse(type, "  ", out var values));
            Assert.Empty(values);
        }
    }

    [Fact]
    public void RejectsForeignUnknownAndDuplicateDefinitionsEvenWithBlankValues()
    {
        var definitions = new[] { Definition(AttributeDataType.Text), new AttributeDefinition { Id = 2, CategoryId = 20 } };
        var rows = new[] { Row(1, "one"), Row(1, "two"), Row(2, ""), Row(999, "") };
        var errors = CatalogSpecifications.Parse(10, definitions, rows, out var values);
        Assert.Equal(3, errors.Count);
        Assert.Equal("one", Assert.Single(values).TextValue);
    }

    [Fact]
    public void CategoryChangeRemovesOldValuesAndDoesNotTouchHistoricalSnapshots()
    {
        var product = new Product { CategoryId = 10, AttributeValues = [new() { AttributeDefinitionId = 1, TextValue = "old" }] };
        var historicalLine = new OrderItem { Product = product, ProductNameSnapshot = "Historical name", PriceAtTimeOfOrder = 123.45m };
        CatalogSpecifications.Apply(product, 20, [new() { AttributeDefinitionId = 2, NumberValue = 12 }]);
        Assert.Equal(20, product.CategoryId);
        Assert.Equal(2, Assert.Single(product.AttributeValues).AttributeDefinitionId);
        Assert.Equal("Historical name", historicalLine.ProductNameSnapshot);
        Assert.Equal(123.45m, historicalLine.PriceAtTimeOfOrder);
        CatalogSpecifications.Apply(product, 20, []);
        Assert.Empty(product.AttributeValues);
    }

    [Fact]
    public void EditingSameDefinitionUpdatesExistingRowWithoutDuplicateInsertion()
    {
        var existing = new ProductAttributeValue { Id = 99, AttributeDefinitionId = 1, TextValue = "old" };
        var product = new Product { CategoryId = 10, AttributeValues = [existing] };
        CatalogSpecifications.Apply(product, 10, [new() { AttributeDefinitionId = 1, TextValue = "new" }]);
        Assert.Same(existing, Assert.Single(product.AttributeValues));
        Assert.Equal(99, existing.Id);
        Assert.Equal("new", existing.TextValue);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("   ", null)]
    [InlineData("  GPU-MSI-001  ", "GPU-MSI-001")]
    public void OptionalSkuNormalizationDoesNotInventIdentifiers(string? raw, string? expected) =>
        Assert.Equal(expected, CatalogSpecifications.OptionalText(raw));

    [Fact]
    public void InputsEnforceNamesSkuAndDefinitionBounds()
    {
        Assert.NotEmpty(Errors(new BrandInput { Name = " " }));
        Assert.NotEmpty(Errors(new BrandInput { Name = new string('x', 101) }));
        Assert.Empty(Errors(new BrandInput { Name = " MSI " }));
        var product = new ProductInput { Name = "Legacy", Description = "Description", CategoryId = 1 };
        Assert.Empty(Errors(product)); // Brand/SKU remain optional, including on legacy edits.
        product.SKU = new string('x', 65);
        Assert.Contains(Errors(product), e => e.MemberNames.Contains(nameof(product.SKU)));
        Assert.NotEmpty(Errors(new AttributeDefinitionInput { Name = "VRAM", DataType = (AttributeDataType)99 }));
        Assert.NotEmpty(Errors(new AttributeDefinitionInput { Name = "VRAM", SortOrder = -1 }));
        Assert.NotEmpty(Errors(new AttributeDefinitionInput { Name = "VRAM", Unit = new string('x', 31) }));
    }

    [Fact]
    public void EveryCatalogActionRequiresAdminAndHasAnExplicitHttpVerb()
    {
        var staffActions = new[] { "Orders", "CompleteOrder", "ChangeOrderStatus" };
        var actions = typeof(AdminController).GetMethods().Where(m => m.DeclaringType == typeof(AdminController));
        foreach (var method in actions)
        {
            var roles = Assert.Single(method.GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>()).Roles;
            Assert.Equal(staffActions.Contains(method.Name) ? AppRoles.OrderStaff : AppRoles.Admin, roles);
            Assert.True(method.IsDefined(typeof(HttpGetAttribute), true) || method.IsDefined(typeof(HttpPostAttribute), true), method.Name);
        }
    }

    private static AttributeDefinition Definition(AttributeDataType type) => new() { Id = 1, CategoryId = 10, DataType = type };
    private static SpecificationInput Row(int id, string raw) => new() { AttributeDefinitionId = id, Value = raw };
    private static List<(string Key, string Message)> Parse(AttributeDataType type, string raw, out List<ProductAttributeValue> values) =>
        CatalogSpecifications.Parse(10, [Definition(type)], [Row(1, raw)], out values);
    private static List<ValidationResult> Errors(object input)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(input, new ValidationContext(input), results, true);
        return results;
    }
}
