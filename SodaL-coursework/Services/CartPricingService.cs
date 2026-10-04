using Microsoft.EntityFrameworkCore;
using SodaL_coursework.Data;
using SodaL_coursework.Models;

namespace SodaL_coursework.Services;

public sealed class CartPricingService(ApplicationDbContext context, ProductPricingService pricing)
{
    public async Task<List<CartItem>> RefreshAsync(IReadOnlyCollection<CartItem> cart)
    {
        var ids = cart.Select(item => item.ProductId).Distinct().ToArray();
        var products = await context.Products.AsNoTracking().Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id);
        return cart.Select(item =>
        {
            products.TryGetValue(item.ProductId, out var product);
            return new CartItem
            {
                ProductId = item.ProductId, Quantity = item.Quantity,
                ProductName = product?.Name ?? $"Товар #{item.ProductId} (видалений)", ImageUrl = product?.ImageUrl,
                Price = product == null ? 0m : pricing.GetUnitPrice(product),
                IsPurchasable = product is { IsArchived: false, IsAvailable: true }
            };
        }).ToList();
    }
}
