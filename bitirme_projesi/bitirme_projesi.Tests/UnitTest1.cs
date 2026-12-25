using bitirme_projesi.Services;

namespace bitirme_projesi.Tests;

public class ShopRulesTests
{
    [Fact]
    public void PasswordHash_RoundTrips()
    {
        var passwords = new PasswordService();
        var hash = passwords.Hash("Password1");
        Assert.True(passwords.IsHashed(hash));
        Assert.True(passwords.Verify("Password1", hash));
        Assert.False(passwords.Verify("wrong", hash));
    }

    [Fact]
    public void OrderStatus_AllowsPendingCancel_AndBlocksDeliveredCancel()
    {
        Assert.True(OrderStatuses.CanTransition(OrderStatuses.Pending, OrderStatuses.Cancelled));
        Assert.False(OrderStatuses.CanTransition(OrderStatuses.Delivered, OrderStatuses.Cancelled));
        Assert.False(OrderStatuses.IsAllowed("hacked"));
    }

    [Fact]
    public void SizeRule_RequiresKnownSize()
    {
        var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "M", "L" };
        Assert.Equal("Bu ürün için beden veya numara seçmelisiniz.", ProductSizeRules.Validate("", true, allowed));
        Assert.Null(ProductSizeRules.Validate("M", true, allowed));
        Assert.Null(ProductSizeRules.Validate("", false, allowed));
    }
}
