using System.ComponentModel.DataAnnotations;

namespace SodaL_coursework.ViewModels;

public sealed class BrandInput
{
    [Required, StringLength(100)]
    public string Name { get; set; } = string.Empty;
}

public sealed record BrandListItem(int Id, string Name, int ProductCount);
