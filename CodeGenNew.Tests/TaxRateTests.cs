using CodeGenNew.Core;

namespace CodeGenNew.Tests;

[TestClass]
public class TaxRateTests
{
    [TestMethod]
    [DataRow("DefaultTaxRate", false)]
    [DataRow("tax_rate", false)]
    [DataRow("TaxAmount", true)]
    [DataRow("HourlyRate", true)]
    public void A_tax_rate_is_a_fraction_and_not_money(string name, bool money) =>
        Assert.AreEqual(money, NumericClassifier.IsCurrencyName(name), name);
}
