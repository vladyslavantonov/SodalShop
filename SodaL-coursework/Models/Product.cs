using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SodaL_coursework.Models
{
    public class Product
    {
        public int Id { get; set; }
        public int? BrandId { get; set; }
        public Brand? Brand { get; set; }
        public string? SKU { get; set; }
        public List<ProductAttributeValue> AttributeValues { get; set; } = [];
        [Required]
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public string? ImageUrl { get; set; }
        public bool IsAvailable { get; set; } = true;
        public bool IsArchived { get; set; }
        public int DiscountPercent { get; set; } = 0; // 0 означає знижки немає

        // Зовнішній ключ для категорії
        public int CategoryId { get; set; }
        [ForeignKey("CategoryId")]
        public virtual Category? Category { get; set; }      
    }
}
