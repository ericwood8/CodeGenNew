using CodeGenNew.Core;

namespace CodeGenNew.Tests;

[TestClass]
public class SignInWarningTests
{
    private static ProjectSettings Settings(params (string Key, string Value)[] values) =>
        ProjectSettings.FromValues(values.Select(v => new KeyValuePair<string, string>(v.Key, v.Value)).Append(new("ProjectName", "Acme")));

    [TestMethod]
    public void A_front_end_without_sign_in_on_a_protected_API_is_warned_about()
    {
        var project = Settings(("ApiAuth", "true"));

        StringAssert.Contains(AuthProviderPlan.MissingFrontEndSignIn(project, ["Api", "Angular"]), "the Angular app has no sign-in page");
        Assert.IsNull(AuthProviderPlan.MissingFrontEndSignIn(project, ["Api", "WinUI3"]));
        Assert.IsNull(AuthProviderPlan.MissingFrontEndSignIn(Settings(("ApiAuth", "true"), ("Auth", "true")), ["Angular"]));
        Assert.IsNull(AuthProviderPlan.MissingFrontEndSignIn(Settings(), ["Angular"]));
    }
}
