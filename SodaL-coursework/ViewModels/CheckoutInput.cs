using System.ComponentModel.DataAnnotations;

namespace SodaL_coursework.ViewModels;

public sealed class CheckoutInput
{
    [Required, StringLength(50)]
    public string CustomerName { get; set; } = string.Empty;
    [Required, StringLength(30, MinimumLength = 7), Phone]
    public string PhoneNumber { get; set; } = string.Empty;
    [Required, StringLength(200, MinimumLength = 5)]
    public string Address { get; set; } = string.Empty;
}
