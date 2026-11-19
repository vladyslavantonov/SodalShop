using System.ComponentModel.DataAnnotations;
using SodaL_coursework.Validation;

namespace SodaL_coursework.ViewModels;

// Create and edit expose the same fields. The edit ID comes from the route.
public sealed class ProductInput
{
    [Range(1, int.MaxValue)]
    public int? BrandId { get; set; }
    [StringLength(64)]
    public string? SKU { get; set; }
    public bool IsAvailable { get; set; } = true;
    public List<SpecificationInput> Specifications { get; set; } = [];
    [Required, StringLength(200)]
    public string Name { get; set; } = string.Empty;
    [Required, StringLength(10000)]
    public string Description { get; set; } = string.Empty;
    [Range(typeof(decimal), "0", "1000000000")]
    public decimal Price { get; set; }
    [StringLength(2048), HttpUrl]
    public string? ImageUrl { get; set; }
    [Range(0, 100)]
    public int DiscountPercent { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "Оберіть існуючу категорію.")]
    public int CategoryId { get; set; }
}

public sealed class SpecificationInput
{
    public int AttributeDefinitionId { get; set; }
    [StringLength(2000)]
    public string? Value { get; set; }
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
    public string Name { get; set; } = string.Empty;
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
    public Models.AttributeDataType DataType { get; set; }
    [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
    public string? Unit { get; set; }
}
