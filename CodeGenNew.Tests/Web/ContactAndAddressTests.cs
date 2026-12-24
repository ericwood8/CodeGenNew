using System.Data;
using CodeGenNew.Core;
using CodeGenNew.Core.Desktop;
using CodeGenNew.Core.Web;

namespace CodeGenNew.Tests.Web;

[TestClass]
public class ContactAndAddressTests
{
    private static readonly ProjectSettings Project = ProjectSettings.FromValues([new("ProjectName", "Acme")]);

    private static ColumnModel Text(string name) => Sample.Column(name, SqlDbType.NVarChar, characters: 50);

    [TestMethod]
    [DataRow("Phone", "PhoneInput")]
    [DataRow("CompanyFax", "PhoneInput")]
    [DataRow("Mobile", "PhoneInput")]
    [DataRow("CellNumber", "PhoneInput")]
    [DataRow("ContactEmail", "EmailInput")]
    [DataRow("Website", "UrlInput")]
    [DataRow("MobileAppName", null)]
    [DataRow("CellCount", null)]
    [DataRow("City", null)]
    public void A_phone_email_or_web_address_column_has_its_component(string column, string? component) =>
        Assert.AreEqual(component, ContactFields.ComponentOf(Text(column), Project, "Customer"));

    [TestMethod]
    public void The_fields_of_each_address_are_grouped_with_the_country_and_the_street_first()
    {
        var columns = new[] { "Name", "ShipToCity", "ShipToAddressLine1", "BillToCity", "BillToState", "EmailAddress", "IpAddress", "City" }.Select(Text).ToList();

        var groups = AddressBlocks.For(columns, Project, "Order");

        Assert.AreEqual("ShipTo:ShipToAddressLine1,ShipToCity|BillTo:BillToCity,BillToState", string.Join("|", groups.Select(g => $"{g.Prefix}:{string.Join(",", g.Parts.Select(p => p.Column.Name))}")));
        Assert.AreEqual("Ship to address", groups[0].Legend);
        var plain = AddressBlocks.For(new[] { "AddressLine1", "AddressLine2", "City", "Country" }.Select(Text).ToList(), Project, "Branch");
        Assert.AreEqual("Country,AddressLine1,AddressLine2,City", string.Join(",", plain[0].Parts.Select(p => p.Column.Name)));
        Assert.AreEqual("shipping", groups[0].Section);
        Assert.AreEqual("Name,ShipToAddressLine1,ShipToCity,BillToCity,BillToState,EmailAddress,IpAddress,City", string.Join(",", AddressBlocks.Together(columns, groups).Select(c => c.Name)));
    }

    [TestMethod]
    public void A_desktop_dialog_boxes_an_address_with_the_country_first_and_starts_a_new_row_on_it()
    {
        var table = Sample.Table("Branch", [Sample.Column("BranchId", SqlDbType.Int, primaryKey: true, identity: true), Text("Phone"), Text("AddressLine1"), Sample.Column("AddressLine2", SqlDbType.NVarChar, nullable: true, characters: 50), Text("City"), Text("Country")]);
        var form = FormModel.For(table, Project);

        string xaml = DesktopFormXaml.Lines(form, Project, form.Columns, c => DesktopFormXaml.Field(form, Project, table, c, textKey: false));

        Expect.Contains(xaml, "contact:ContactField.Kind=\"Phone\"");
        Expect.Contains(xaml, "<TextBlock Text=\"Address\" FontWeight=\"Bold\" />");
        Expect.Contains(xaml, "contact:OptionalField.Label=\"");
        Assert.IsTrue(xaml.IndexOf("ViewModel.Country,", StringComparison.Ordinal) < xaml.IndexOf("ViewModel.AddressLine1,", StringComparison.Ordinal), "the country comes first");
        Expect.Contains(DesktopFormCode.NewRowLines(form, form.Columns), "Country = \"United States\";");
        CollectionAssert.Contains(form.NewRowTypeScript.ToList(), "country: 'United States'");
    }

    [TestMethod]
    public void The_fields_of_an_address_are_one_line_however_long_their_columns_are()
    {
        ColumnModel Long(string name) => Sample.Column(name, SqlDbType.NVarChar, characters: 256);
        var parts = FormModel.For(Sample.Table("Branch", [Long("AddressLine1"), Long("City"), Long("Notes")]), Project);
        var lone = FormModel.For(Sample.Table("Depot", [Long("Address")]), Project);

        Assert.AreEqual("Notes", string.Join(",", parts.Columns.Where(parts.IsMultilineBox).Select(c => c.Name)));
        Assert.IsTrue(lone.IsMultilineBox(lone.Columns[0]));
    }

    [TestMethod]
    public void A_text_zip_or_postal_code_column_gets_the_number_box_in_every_stack()
    {
        var table = Sample.Table("Branch", [Text("BillingZip"), Text("PostalCode"), Text("EmailZip"), Text("City")]);

        Assert.AreEqual("BillingZip,PostalCode", string.Join(",", table.Columns.Where(c => ContactFields.ComponentOf(c, Project, "Branch") == ContactFields.Zip).Select(c => c.Name)));
        Assert.AreEqual("zip", AngularContact.Kind(table.Columns[0], Project, "Branch"));
        StringAssert.Contains(DesktopContact.KindAttribute(table.Columns[0], Project, "Branch"), "Kind=\"Zip\"");
    }

    [TestMethod]
    public void A_zip_box_takes_digits_only_for_the_united_states_and_mexico()
    {
        foreach (string digits in new[] { "", "us", "usa", "united states", "mx", "mexico" })
            CollectionAssert.Contains(AddressBlocks.DigitZipCountries, digits);
        foreach (string any in new[] { "canada", "ca", "united kingdom" })
            CollectionAssert.DoesNotContain(AddressBlocks.DigitZipCountries, any);

        var table = Sample.Table("Branch", [Sample.Column("BranchId", SqlDbType.Int, primaryKey: true, identity: true), Text("AddressLine1"), Text("City"), Text("Zip"), Text("Country")]);
        var form = FormModel.For(table, Project);
        string xaml = DesktopFormXaml.Lines(form, Project, form.Columns, c => $"<TextBox Text=\"{c.Name}\" />\n");

        StringAssert.Contains(xaml, "ContactField.IsCountry=\"True\">\n<TextBox Text=\"Country\"");
        StringAssert.Contains(DesktopContact.ContactClass("App.Views"), "\"mexico\"");
    }

    [TestMethod]
    public void A_row_link_wraps_a_cell_without_doubling_its_braces()
    {
        Assert.AreEqual("{linked(customer, 'Name', customer.name)}", RowLink.Cell("customer", "Name", "{customer.name}"));
        Assert.AreEqual("{linked(customer, 'Rate', <>{customer.rate}%</>)}", RowLink.Cell("customer", "Rate", "{customer.rate}%"));
    }
}
