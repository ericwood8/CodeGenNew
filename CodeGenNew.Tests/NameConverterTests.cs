using CodeGenNew.Core.Naming;

namespace CodeGenNew.Tests;

[TestClass]
public class NameConverterTests
{
    [TestMethod]
    public void A_valid_name_is_left_as_it_is()
    {
        Assert.AreEqual("CustomerItem", NameConverter.Apply(NamingStyle.AsIs, "CustomerItem"));
        Assert.AreEqual("_Hidden1", NameConverter.Apply(NamingStyle.AsIs, "_Hidden1"));
    }

    [TestMethod]
    public void A_name_starting_with_a_digit_gets_a_leading_underscore()
    {
        Assert.AreEqual("_9CIOpenBalanceAccounts", NameConverter.Apply(NamingStyle.AsIs, "9CIOpenBalanceAccounts"));
        Assert.AreEqual("_9ciOpen", NameConverter.Apply(NamingStyle.Pascal, "9ci_open"));
    }

    [TestMethod]
    public void Characters_C_sharp_cannot_use_become_underscores()
    {
        Assert.AreEqual("_ProcessQueueNotificationID", NameConverter.Apply(NamingStyle.AsIs, "[ProcessQueueNotificationID"));
        Assert.AreEqual("unit_price", NameConverter.Apply(NamingStyle.AsIs, "unit price"));
        Assert.AreEqual("order_line", NameConverter.Apply(NamingStyle.AsIs, "order-line"));
    }
}
