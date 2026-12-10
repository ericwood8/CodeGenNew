using CodeGenNew.Core;
using CodeGenNew.Core.Api;

namespace CodeGenNew.Tests;

/// <summary> A generated API on a new machine says why its database or its sign-in cannot work. </summary>
[TestClass]
public sealed class DatabaseCheckTests
{
    [TestMethod]
    public void The_computer_the_project_was_generated_on_becomes_localhost_and_a_named_instance_is_kept()
    {
        Assert.AreEqual("localhost", DatabaseCheckWriter.PortableServer(Environment.MachineName));
        Assert.AreEqual(@"localhost\SQLEXPRESS", DatabaseCheckWriter.PortableServer(Environment.MachineName.ToLowerInvariant() + @"\SQLEXPRESS"));
        Assert.AreEqual("dbserver01", DatabaseCheckWriter.PortableServer("dbserver01"));
        Assert.AreEqual("localhost", DatabaseCheckWriter.PortableServer(null));
    }

    [TestMethod]
    public void SQL_Server_errors_are_named_by_number_and_other_databases_say_the_message()
    {
        string sqlServer = DatabaseCheckWriter.Text("Shop.Api.Apis", "ShopContext", SqlDialect.SqlServer, signIn: true, tenants: true, auth: true);
        Expect.Contains(sqlServer, "case 26:");
        Expect.Contains(sqlServer, "case 18456 or 18452 or 233:");
        Expect.Contains(sqlServer, "case 4060:");
        Expect.Contains(sqlServer, "SQL Server Browser");
        Expect.Contains(sqlServer, "SignInData.CountAsync(context, cancellationToken)");
        Expect.Contains(sqlServer, DatabaseCheckWriter.NoTenant);
        Expect.Contains(sqlServer, ".AllowAnonymous()");

        string postgres = DatabaseCheckWriter.Text("Shop.Api.Apis", "ShopContext", SqlDialect.PostgreSql, signIn: false, tenants: false, auth: false);
        Expect.DoesNotContain(postgres, "SqlClient");
        Expect.DoesNotContain(postgres, "SignInData");
        Expect.DoesNotContain(postgres, ".AllowAnonymous()");
    }

    [TestMethod]
    public async Task Program_reads_the_settings_first_and_maps_the_check()
    {
        var project = ProjectSettings.FromValues(new Dictionary<string, string> { ["ProjectName"] = "Shop", ["DatabaseServer"] = Environment.MachineName + @"\SQLEXPRESS" });
        var result = await Repo.Cache.RunAsync(Repo.Template("API_EssentialProgram_v1.tt"), project);
        Assert.IsTrue(result.Success, string.Join(" | ", result.Errors));
        string text = result.GeneratedText!.ReplaceLineEndings("\n");

        Assert.IsLessThan(text.IndexOf("WebApplication.CreateBuilder", StringComparison.Ordinal), text.IndexOf("DatabaseCheck.SettingsProblem(", StringComparison.Ordinal), "the settings are read before the host is built");
        Expect.Contains(text, "if (args.Contains(DatabaseCheck.Argument))");
        Expect.Contains(text, "app.MapDatabaseCheck();");
        Expect.Contains(text, "@@@FILE DatabaseCheck.cs@@@");
        Expect.Contains(text, "@@@FILE DEPLOYMENT.md@@@");
        Expect.Contains(text, "\"DbConnectionString\": \"Server=localhost\\\\SQLEXPRESS;");
    }
}
