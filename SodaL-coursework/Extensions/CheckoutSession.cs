using System.Security.Cryptography;
using System.Text;
using SodaL_coursework.Models;

namespace SodaL_coursework.Extensions;

public static class CheckoutSession
{
    public const string Key = "Cart.CheckoutAttempts";
    public const int MaximumAttempts = 20;
    public static string Fingerprint(IEnumerable<CartItem> cart, string? revision = null) => Convert.ToHexString(SHA256.HashData(
        Encoding.UTF8.GetBytes(revision + ";" + string.Join(";", cart.OrderBy(i => i.ProductId).Select(i => $"{i.ProductId}:{i.Quantity}")))));
    public static CheckoutAttempt Issue(IEnumerable<CartItem> cart, string? userId, string? revision = null) => new()
    {
        Token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),
        CartFingerprint = Fingerprint(cart, revision), UserId = userId
    };
}

public sealed class CheckoutAttempt
{
    public string Token { get; set; } = string.Empty;
    public string CartFingerprint { get; set; } = string.Empty;
    public string? UserId { get; set; }
}
