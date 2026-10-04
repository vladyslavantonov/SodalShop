using System.ComponentModel.DataAnnotations;
using SodaL_coursework.Validation;

namespace SodaL_coursework.ViewModels;

public sealed class CategoryInput
{
    [Required, StringLength(100)]
    public string Name { get; set; } = string.Empty;
    [StringLength(2048), HttpUrl]
    public string? IconUrl { get; set; }
}
