using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SodaL_coursework.Models
{
    public class Product
    {
        public int Id { get; set; }
        [Required]
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public string? ImageUrl { get; set; }
        public bool IsAvailable { get; set; } = true;
        public int DiscountPercent { get; set; } = 0; // 0 означає знижки немає
        [System.ComponentModel.DataAnnotations.Schema.NotMapped]
        public decimal FinalPrice => Price - (Price * DiscountPercent / 100m);

        // Зовнішній ключ для категорії
        public int CategoryId { get; set; }
        [ForeignKey("CategoryId")]
        public virtual Category? Category { get; set; }      
    }
}