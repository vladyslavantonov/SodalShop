namespace SodaL_coursework.Models
{
    public class CartItem
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string? ImageUrl { get; set; }
        public decimal Price { get; set; }
        public int Quantity { get; set; }

        public bool IsPurchasable { get; set; } = true;
        public decimal Total => Quantity > 0 ? Services.Money.LineTotal(Price, Quantity) : 0m;
    }
}
