using SodaL_coursework.Extensions;
using SodaL_coursework.Models;
using Xunit;

namespace SodalShop.Tests;

public class CheckoutTokenTests
{
    [Fact]
    public void CheckoutFingerprintTracksProductQuantityAndRevisionButIgnoresCachedPrice()
    {
        var cart = new List<CartItem> { new() { ProductId = 2, Quantity = 3, Price = 999 }, new() { ProductId = 1, Quantity = 1 } };
        var original = CheckoutSession.Fingerprint(cart, "revision-1");
        cart.Reverse();
        cart[1].Price = 0;
        Assert.Equal(original, CheckoutSession.Fingerprint(cart, "revision-1"));
        Assert.NotEqual(original, CheckoutSession.Fingerprint(cart, "revision-2"));
        cart[1].Quantity++;
        Assert.NotEqual(original, CheckoutSession.Fingerprint(cart, "revision-1"));
    }

    [Fact]
    public void IssuedTokensAreDistinctAndBoundToTheOwnerAndCart()
    {
        var cart = new[] { new CartItem { ProductId = 1, Quantity = 2 } };
        var first = CheckoutSession.Issue(cart, "user-1");
        var second = CheckoutSession.Issue(cart, null);
        Assert.Equal(64, first.Token.Length);
        Assert.NotEqual(first.Token, second.Token);
        Assert.Equal("user-1", first.UserId);
        Assert.Null(second.UserId);
        Assert.Equal(CheckoutSession.Fingerprint(cart), first.CartFingerprint);
    }
}
