using System.ComponentModel.DataAnnotations;
using SodaL_coursework.Validation;

namespace SodaL_coursework.ViewModels;

// Create and edit expose the same fields. The edit ID comes from the route.
public sealed class ProductInput
{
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
