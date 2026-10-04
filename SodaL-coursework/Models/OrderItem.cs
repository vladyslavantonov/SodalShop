namespace SodaL_coursework.Models
{
    public class OrderItem
    {
        public int Id { get; set; }
        public int ProductId { get; set; }
        // EF populates required navigation properties when the relationship is loaded.
        public virtual Product Product { get; set; } = null!;
        public int Quantity { get; set; }
        public decimal PriceAtTimeOfOrder { get; set; } // Ціна на момент покупки
        public string ProductNameSnapshot { get; set; } = string.Empty;
        public decimal LineTotal => Services.Money.LineTotal(PriceAtTimeOfOrder, Quantity);

        public int OrderId { get; set; }
        public virtual Order Order { get; set; } = null!;
    }
}
