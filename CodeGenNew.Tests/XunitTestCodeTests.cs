using CodeGenNew.Core;

namespace CodeGenNew.Tests;

[TestClass]
public class XunitTestCodeTests
{
    private static string Convert(string body) => XunitTestCode.Convert("[TestClass]\npublic class T\n{\n" + body + "\n}\n");

    private static ProjectSettings Settings(params (string Key, string Value)[] settings) =>
        ProjectSettings.FromValues(settings.Select(s => new KeyValuePair<string, string>(s.Key, s.Value)));

    private static readonly ProjectSettings Xunit = Settings(("ApiTestFramework", "xUnit"));

    [TestMethod]
    [DataRow("Assert.AreEqual(1, x);", "Assert.Equal(1, x);")]
    [DataRow("Assert.AreEqual(null, x);", "Assert.Null(x);")]
    [DataRow("Assert.AreEqual(false, x);", "Assert.False(x);")]
    [DataRow("Assert.AreEqual(a, f(b, c), \"name, or not\");", "Expect.Equal(a, f(b, c), \"name, or not\");")]
    [DataRow("Assert.IsTrue(x, $\"{a[\"b\"]}, no\");", "Assert.True(x, $\"{a[\"b\"]}, no\");")]
    [DataRow("Assert.IsNotNull(row, \"listed\");", "Assert.True(row is not null, \"listed\");")]
    [DataRow("Assert.IsNull(a ?? b, \"none\");", "Assert.True((a ?? b) is null, \"none\");")]
    [DataRow("Assert.Inconclusive(\"no database\");", "Assert.Skip(\"no database\");")]
    [DataRow("Assert.AreEqual(0d, x, 0.001);", "Assert.Equal(0d, x, 0.001);")]
    [DataRow("Assert.AreEqual(0d, x, 0.001, \"sum\");", "Assert.True(Math.Abs(0d - x) <= 0.001, \"sum\");")]
    [DataRow("catch (AssertInconclusiveException)", "catch (Xunit.Sdk.SkipException)")]
    [DataRow("Assert.HasCount(1, rows);", "Assert.Single(rows);")]
    [DataRow("Assert.HasCount(2, rows);", "Assert.Equal(2, rows.Cast<object>().Count());")]
    [DataRow("Assert.IsGreaterThanOrEqualTo(0, n, name);", "Assert.True(n >= 0, name);")]
    [DataRow("Assert.DoesNotContain(\"id\", await r.Content.ReadAsStringAsync(), \"why\");", "Assert.True(!(await r.Content.ReadAsStringAsync()).Contains(\"id\"), \"why\");")]
    [DataRow("StringAssert.Contains(text, \"a)b\");","Assert.Contains(\"a)b\", text);")]
    [DataRow("StringAssert.Contains(text, \"\"\"{ \"x\": \",\" }\"\"\");", "Assert.Contains(\"\"\"{ \"x\": \",\" }\"\"\", text);")]
    [DataRow("CollectionAssert.DoesNotContain(ids, 3);", "Assert.DoesNotContain(3, ids);")]
    [DataRow("await Assert.ThrowsExactlyAsync<IOException>(() => Run(x => Assert.IsTrue(x)));", "await Assert.ThrowsAsync<IOException>(() => Run(x => Assert.True(x)));")]
    public void Rewrites_an_assert(string mstest, string xunit) => StringAssert.Contains(Convert(mstest), xunit);

    [TestMethod]
    public void A_method_with_rows_is_a_theory_and_one_without_is_a_fact()
    {
        string text = Convert("    [TestMethod]\n    [DataRow(\"a\")]\n    public void A(string x) { }\n\n    [TestMethod]\n    public void B() { }");

        StringAssert.Contains(text, "    [Theory]\n    [InlineData(\"a\")]\n    public void A");
        StringAssert.Contains(text, "    [Fact]\n    public void B");
        Assert.IsFalse(text.Contains("[TestClass]"));
    }

    [TestMethod]
    public async Task The_test_project_is_an_xUnit_one_with_a_fixture_for_the_whole_run()
    {
        var project = Settings(("ApiTests", "true"), ("ApiTestFramework", "xUnit"), ("ProjectName", "Shop"), ("ApiAuth", "true"));

        var result = await Repo.Cache.RunAsync(Repo.Template("API_EssentialTests_v1.tt"), project);
        Assert.IsTrue(result.Success, string.Join(" | ", result.Errors));
        string text = result.GeneratedText!.ReplaceLineEndings("\n");

        StringAssert.Contains(text, "<PackageReference Include=\"xunit.v3.mtp-off\"");
        StringAssert.Contains(text, "<OutputType>Exe</OutputType>");
        StringAssert.Contains(text, "global using Xunit;");
        StringAssert.Contains(text, "[assembly: Xunit.AssemblyFixture(typeof(Shop.Api.Tests.ApiFixtureLifetime))]");
        StringAssert.Contains(text, "public async ValueTask InitializeAsync() => await ApiFixture.Start();");
        foreach (string mstest in new[] { "MSTest", "VisualStudio", "[TestClass]", "[TestMethod]", "AssemblyInitialize", "AssemblyCleanup", "Inconclusive(" })
            Assert.IsFalse(text.Contains(mstest), mstest);
    }

    [TestMethod]
    public void Applies_only_to_the_API_and_CS_templates_of_a_project_that_asks()
    {
        Assert.IsTrue(XunitTestCode.AppliesTo("x/API_Test_v1.tt", Xunit));
        Assert.IsTrue(XunitTestCode.AppliesTo("x/CS_RoundTripTest_v1.tt", Xunit));
        Assert.IsFalse(XunitTestCode.AppliesTo("x/BLZ_Test_v1.tt", Xunit));
        Assert.IsFalse(XunitTestCode.AppliesTo("x/API_Test_v1.tt", ProjectSettings.None));
    }
}
