using SodaL_coursework.Models;
using SodaL_coursework.Services;
using Xunit;

namespace SodalShop.Tests;

public class PricingTests
{
    private readonly ProductPricingService _pricing = new();

    [Theory]
    [InlineData("1234.00", 35, "802.10")]
    [InlineData("1.00", 99, "0.01")]
    [InlineData("10.01", 50, "5.01")]
    [InlineData("0.01", 50, "0.01")]
    [InlineData("1234", 100, "0")]
    [InlineData("0", 0, "0")]
    public void EffectivePriceUsesTheDocumentedUahRounding(string price, int discount, string expected)
    {
        Assert.Equal(Parse(expected), _pricing.GetUnitPrice(Parse(price), discount));
    }

    [Theory]
    [InlineData("-1", 0)]
    [InlineData("10", -1)]
    [InlineData("10", 101)]
    public void InvalidPriceOrDiscountIsRejected(string price, int discount) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => _pricing.GetUnitPrice(Parse(price), discount));

    [Fact]
    public void OrderTotalUsesRoundedUnitPricesRatherThanRoundingAfterMultiplication()
    {
        var unit = _pricing.GetUnitPrice(10.01m, 50);
        var cart = new CartItem { Price = unit, Quantity = 3 };
        var line = new OrderItem { PriceAtTimeOfOrder = unit, Quantity = 3 };
        Assert.Equal(15.03m, cart.Total);
        Assert.Equal(cart.Total, line.LineTotal);
        Assert.Equal(15.05m, Money.OrderTotal(new[] { line, new OrderItem { PriceAtTimeOfOrder = 0.01m, Quantity = 2 } }));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void InvalidOrderQuantityIsRejected(int quantity) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Money.LineTotal(1m, quantity));

    private static decimal Parse(string value) => decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
}
