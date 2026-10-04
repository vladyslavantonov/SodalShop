namespace SodaL_coursework.Services;

public static class Money
{
    // UAH: round each effective unit price first; every line multiplies that price.
    public static decimal Round(decimal amount) => decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
    public static decimal LineTotal(decimal unitPrice, int quantity)
    {
        if (unitPrice < 0) throw new ArgumentOutOfRangeException(nameof(unitPrice));
        if (quantity < 1) throw new ArgumentOutOfRangeException(nameof(quantity));
        return Round(Round(unitPrice) * quantity);
    }
    public static decimal OrderTotal(IEnumerable<Models.OrderItem> items) =>
        Round(items.Sum(item => LineTotal(item.PriceAtTimeOfOrder, item.Quantity)));
}
