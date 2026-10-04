using System.ComponentModel.DataAnnotations;

namespace SodaL_coursework.Models
{
    public class Order
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Введіть ваше ім'я")]
        [StringLength(50)]
        public string CustomerName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Введіть номер телефону")]
        public string PhoneNumber { get; set; } = string.Empty;

        [Required(ErrorMessage = "Введіть адресу доставки")]
        [StringLength(200)]
        public string Address { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public string Status { get; set; } = OrderStatus.New;
        public decimal TotalAmount { get; set; }
        public string? UserId { get; set; }
        public Microsoft.AspNetCore.Identity.IdentityUser? User { get; set; }
        public string? LegacyUserReference { get; set; }
        public string? CheckoutToken { get; set; }

        public List<OrderItem> Items { get; set; } = new List<OrderItem>();
    }
}
