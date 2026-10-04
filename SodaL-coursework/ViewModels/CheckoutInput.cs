using System.ComponentModel.DataAnnotations;
using SodaL_coursework.Validation;

namespace SodaL_coursework.ViewModels;

public sealed class CheckoutInput
{
    [Required, StringLength(64, MinimumLength = 64)]
    public string CheckoutToken { get; set; } = string.Empty;
    [Required(ErrorMessage = "Вкажіть ім'я.")]
    [TrimmedStringLength(50, MinimumLength = 2, ErrorMessage = "Ім'я має містити від 2 до 50 символів без крайніх пробілів.")]
    [CustomerName]
    public string CustomerName { get; set; } = string.Empty;
    [Required(ErrorMessage = "Вкажіть телефон.")]
    [TrimmedStringLength(40, ErrorMessage = "Телефон має містити не більше 40 символів із форматуванням.")]
    [InternationalPhone]
    public string PhoneNumber { get; set; } = string.Empty;
    [Required(ErrorMessage = "Вкажіть адресу доставки.")]
    [TrimmedStringLength(200, MinimumLength = 5, ErrorMessage = "Адреса має містити від 5 до 200 символів без крайніх пробілів.")]
    [ContainsUnicodeLetter]
    public string Address { get; set; } = string.Empty;
}
