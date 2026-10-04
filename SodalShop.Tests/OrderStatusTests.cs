using SodaL_coursework.Models;
using Xunit;

namespace SodalShop.Tests;

public class OrderStatusTests
{
    [Fact]
    public void EveryCanonicalStatusPairFollowsTheAllowedTransitionTable()
    {
        var allowed = new HashSet<(string, string)>
        {
            (OrderStatus.New, OrderStatus.Processing), (OrderStatus.New, OrderStatus.Completed),
            (OrderStatus.New, OrderStatus.Cancelled), (OrderStatus.Processing, OrderStatus.Completed),
            (OrderStatus.Processing, OrderStatus.Cancelled)
        };
        foreach (var from in OrderStatus.All)
        foreach (var to in OrderStatus.All)
            Assert.Equal(allowed.Contains((from, to)), OrderStatus.CanTransition(from, to));
        Assert.False(OrderStatus.CanTransition(OrderStatus.New, "Paid"));
        Assert.False(OrderStatus.CanTransition("Unknown", OrderStatus.Completed));
        Assert.All(OrderStatus.All, status => Assert.False(string.IsNullOrWhiteSpace(OrderStatus.DisplayName(status))));
    }
}
