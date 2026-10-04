namespace SodaL_coursework.Extensions;

public static class CartSession
{
    public const string Key = "Cart";
    public const string RevisionKey = "Cart.Revision";
    public const int MaximumQuantity = 100;

    public static void Write(ISession session, List<Models.CartItem> cart)
    {
        session.Set(Key, cart);
        session.SetString(RevisionKey, Guid.NewGuid().ToString("N"));
    }
}
