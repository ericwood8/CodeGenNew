using CodeGenNew.Core;

namespace CodeGenNew.Tests;

/// <summary> The sign-in settings a person changes for a saved project (the dialog) or a run (the command line): what is laid over a project, what counts as a change and how a project file is edited in place. </summary>
[TestClass]
public class SignInOverridesTests
{
    private static ProjectSettings Project(params (string Key, string Value)[] values) =>
        ProjectSettings.FromValues(values.Select(v => new KeyValuePair<string, string>(v.Key, v.Value)).Append(new("ProjectName", "Acme")));

    [TestMethod]
    public void Only_the_values_that_are_set_are_laid_over_the_project()
    {
        Assert.IsTrue(new SignInOverrides().IsEmpty);
        var project = Project(("ApiAuth", "true"), ("AuthProvider", "Local"), ("Auth0Domain", "keep.example.com"));
        var changed = new SignInOverrides(UiSignIn: true, Provider: "Auth0", Audience: "https://api.acme.test", Port: 55000).ApplyTo(project);
        Assert.IsTrue(changed.ApiAuth);
        Assert.IsTrue(changed.Auth);
        Assert.AreEqual("Auth0", changed.AuthProvider);
        Assert.AreEqual("keep.example.com", changed.Auth0Domain);
        Assert.AreEqual("https://api.acme.test", changed.Auth0Audience);
        Assert.AreEqual(55000, changed.Auth0DesktopPort);
        Assert.AreSame(project, new SignInOverrides().ApplyTo(project));
    }

    [TestMethod]
    public void A_value_the_file_leaves_out_is_not_a_change_when_the_box_shows_its_default()
    {
        var project = Project(("ApiAuth", "true"), ("Auth0Domain", "acme.eu.auth0.com"));
        var boxes = new SignInOverrides(ApiSignIn: true, UiSignIn: false, Provider: "Auth0", Domain: "acme.eu.auth0.com", ClientId: "", Audience: "", Port: 54321);
        Assert.AreEqual(0, boxes.ChangesTo(project).Count);

        var edited = boxes with { UiSignIn = true, Provider = "Local", Domain = "other.example.com" };
        CollectionAssert.AreEquivalent(new[] { "Auth", "AuthProvider", "Auth0Domain" }, edited.ChangesTo(project).Select(c => c.Key).ToArray());
    }

    [TestMethod]
    public void A_project_file_is_edited_in_place_and_keeps_its_comments_order_and_line_endings()
    {
        string path = Path.Combine(Path.GetTempPath(), "signin_" + Guid.NewGuid().ToString("N") + ".config");
        try
        {
            File.WriteAllText(path, "# my project\r\nProjectName=Acme\r\n  ApiAuth = false\r\n# Auth=true is commented out\r\nStacks=Api,React\r\n");
            SignInOverrides.WriteInto(path, [new("ApiAuth", "true"), new("Auth", "true"), new("AuthProvider", "Local")]);
            Assert.AreEqual("# my project\r\nProjectName=Acme\r\nApiAuth=true\r\n# Auth=true is commented out\r\nStacks=Api,React\r\nAuth=true\r\nAuthProvider=Local\r\n", File.ReadAllText(path));

            var loaded = ProjectSettings.Load(path);
            Assert.IsTrue(loaded.ApiAuth);
            Assert.IsTrue(loaded.Auth);
            Assert.AreEqual("Local", loaded.AuthProvider);
            string before = File.ReadAllText(path);
            SignInOverrides.WriteInto(path, []);
            Assert.AreEqual(before, File.ReadAllText(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void The_provider_is_read_in_any_case_and_other_text_is_refused()
    {
        Assert.AreEqual("Auth0", SignInOverrides.ProviderFrom("auth0"));
        Assert.AreEqual("Local", SignInOverrides.ProviderFrom(" LOCAL "));
        Assert.IsNull(SignInOverrides.ProviderFrom("okta"));
    }

    [TestMethod]
    public void The_command_line_takes_the_sign_in_options_as_part_of_the_choices_or_over_a_project()
    {
        var options = CodeGenNew.Cli.ArgumentParser.Parse(["generate", "-S", "s", "-d", "d", "-E", "--project", "Acme", "--api-sign-in", "--ui-sign-in", "--auth-provider", "Auth0", "--auth0-domain", "acme.eu.auth0.com",
            "--auth0-audience", "https://api.acme.test", "--auth0-client-id", "client123", "--auth0-port", "55000"]);
        var signIn = options.SignIn;
        Assert.AreEqual(new SignInOverrides(true, true, "Auth0", "acme.eu.auth0.com", "client123", "https://api.acme.test", 55000), signIn);
        Assert.IsFalse(options.HasStrategy, "the sign-in options alone are not technology choices");

        Assert.IsTrue(CodeGenNew.Cli.ArgumentParser.Parse(["generate", "-S", "s", "-d", "d", "-E"]).SignIn.IsEmpty);
        Assert.Throws<CodeGenNew.Cli.ArgumentParseException>(() => CodeGenNew.Cli.ArgumentParser.Parse(["generate", "--auth-provider", "okta"]));
        Assert.Throws<CodeGenNew.Cli.ArgumentParseException>(() => CodeGenNew.Cli.ArgumentParser.Parse(["generate", "--auth0-port", "many"]));
    }
}
