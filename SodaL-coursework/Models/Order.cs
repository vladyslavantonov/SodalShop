using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace SodaL_coursework.Models
{
    public class Order
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Введіть ваше ім'я")]
        [StringLength(50, MinimumLength = 3, ErrorMessage = "Ім'я має бути від 3 до 50 символів")]
        // Виправлено: замість \p{L} прописали діапазони букв (a-z, а-я, і, ї, є, ґ)
        // Це зрозуміє і Chrome, і C#
        [RegularExpression(@"^[a-zA-Zа-яА-ЯіІїЇєЄґҐ0-9\s\-\.',]+$", ErrorMessage = "Ім'я містить заборонені символи")]
        public string CustomerName { get; set; }

        [Required(ErrorMessage = "Введіть номер телефону")]
        [RegularExpression(@"^\+?3?8?(0\d{9})$", ErrorMessage = "Введіть коректний номер (напр. 0971234567)")]
        public string PhoneNumber { get; set; }

        [Required(ErrorMessage = "Введіть адресу доставки")]
        [StringLength(200, MinimumLength = 10, ErrorMessage = "Адреса надто коротка")]
        // Виправлено: прибрали фігурні дужки {} з тексту ErrorMessage, щоб не було FormatException
        [RegularExpression(@"^[a-zA-Zа-яА-ЯіІїЇєЄґҐ0-9\s\-\.',/]+$", ErrorMessage = "Адреса містить заборонені символи (< > $ тощо)")]
        public string Address { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public string Status { get; set; } = "New";
        public decimal TotalAmount { get; set; }
        public string? UserId { get; set; }

        [ValidateNever]
        public List<OrderItem> Items { get; set; } = new List<OrderItem>();
    }
}