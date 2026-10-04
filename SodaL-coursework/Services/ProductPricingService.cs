using SodaL_coursework.Models;

namespace SodaL_coursework.Services;

public sealed class ProductPricingService
{
    public decimal GetUnitPrice(Product product) => GetUnitPrice(product.Price, product.DiscountPercent);
    public decimal GetUnitPrice(decimal basePrice, int discountPercent)
    {
        if (basePrice < 0) throw new ArgumentOutOfRangeException(nameof(basePrice));
        if (discountPercent is < 0 or > 100) throw new ArgumentOutOfRangeException(nameof(discountPercent));
        return Money.Round(basePrice * (100 - discountPercent) / 100m);
    }
}
