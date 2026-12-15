using CodeGenNew.Core;
using CodeGenNew.TemplateEngine;

namespace CodeGenNew.Tests.Web;

/// <summary> The React test setup: on Node 25 and later the global localStorage is undefined (Node's own, with no --localstorage-file), which made every generated test that clears it fail. </summary>
[TestClass]
public class ReactTestSetupTests
{
    [TestMethod]
    public async Task The_test_setup_gives_the_tests_jsdoms_storage_when_Node_hides_it()
    {
        var project = ProjectSettings.FromValues([new KeyValuePair<string, string>("ProjectName", "Acme")]);
        var result = await Repo.Cache.RunAsync(Repo.Template("TSX_EssentialSupport_v1.tt"), project);
        Assert.IsTrue(result.Success, string.Join(" | ", result.Errors));
        string text = result.GeneratedText!.ReplaceLineEndings("\n");
        string setup = text[text.IndexOf("@@@FILE src/setupTests.ts@@@", StringComparison.Ordinal)..];

        Expect.Contains(setup, "import '@testing-library/jest-dom';");
        Expect.Contains(setup, "for (const name of ['localStorage', 'sessionStorage'] as const)");
        Expect.Contains(setup, "typeof globalThis[name] === 'undefined'");
    }
}
