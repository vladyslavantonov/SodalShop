using System.ComponentModel.DataAnnotations;

namespace SodaL_coursework.Models
{
    public class Category
    {
        public int Id { get; set; }
        [Required]
        public string Name { get; set; } = string.Empty; // Наприклад: "Ноутбуки"
        public string? IconUrl { get; set; } // Посилання на іконку/фото категорії

        public List<Product> Products { get; set; } = new List<Product>(); // Ініціалізація
    }

}