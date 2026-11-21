using SodaL_coursework.Models;

namespace SodaL_coursework.Services;

public sealed class ProductPricingService
{
    // Keep all four fractional digits until PostgreSQL numeric round(value, 2).
    // Its midpoint rule matches Money.Round.
    public static IQueryable<PricedProduct> QueryPrices(IQueryable<Product> products) =>
        products.Select(product => new PricedProduct
        {
            Product = product,
            EffectivePrice = Math.Round(product.Price * (100 - product.DiscountPercent) * 0.01m, 2)
        });

    public sealed class PricedProduct
    {
        public required Product Product { get; init; }
        public decimal EffectivePrice { get; init; }
    }

    public decimal GetUnitPrice(Product product) => GetUnitPrice(product.Price, product.DiscountPercent);
    public decimal GetUnitPrice(decimal basePrice, int discountPercent)
    {
        if (basePrice < 0) throw new ArgumentOutOfRangeException(nameof(basePrice));
        if (discountPercent is < 0 or > 100) throw new ArgumentOutOfRangeException(nameof(discountPercent));
        return Money.Round(basePrice * (100 - discountPercent) / 100m);
    }
}
