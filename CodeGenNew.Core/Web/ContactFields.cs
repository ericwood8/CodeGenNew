namespace CodeGenNew.Core.Web;

/// <summary> The component that holds a phone, fax or mobile number box, an email box, a web address box or a zip code box. </summary>
public static class ContactFields
{
    public const string Phone = "PhoneInput";
    public const string Email = "EmailInput";
    public const string Url = "UrlInput";
    /// <summary> Digits and hyphens on a number keypad. A text box, since a number box would drop the leading zero of a zip code. </summary>
    public const string Zip = "ZipInput";

    /// <summary> The component that holds <paramref name="column"/>, or null for an ordinary box. </summary>
    public static string? ComponentOf(ColumnModel column, ProjectSettings project, string table) => column.RuleOf(project, table)?.Shape switch
    {
        TextShape.Phone => Phone,
        TextShape.Email => Email,
        TextShape.Url => Url,
        _ => AddressBlocks.IsZip(column) ? Zip : null
    };
}
