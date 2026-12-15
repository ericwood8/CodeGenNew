using System.Data;
using System.Text.RegularExpressions;

namespace CodeGenNew.Core;

/// <summary> What a column is in each language the templates write, in one place: the SQL type to a C#, F# or TypeScript type or a JSON Schema type, a column's name as an identifier,
/// a text column's length in characters. A rule that must be the same in every template (and every platform) lives here, tested once, instead of being copied into each one. </summary>
public static class ColumnTypes
{
    /// <summary> The column's name as a C# identifier: <c>class</c> is written <c>@class</c>. </summary>
    public static string CSharpName(this ColumnModel column) => column.IsCSharpReservedWordName ? "@" + column.Name : column.Name;

    /// <summary> The C# type as an entity property has it: the base type, with <c>?</c> when the column can be NULL (<c>int?</c>, <c>string?</c>, <c>object?</c>). </summary>
    public static string CSharp(this ColumnModel column) => column.IsNullable ? column.CSharpBase() + "?" : column.CSharpBase();

    /// <summary> The F# type without <c>option</c>: <c>int</c>, <c>decimal</c>, <c>DateTime</c>, <c>float32</c>, <c>byte[]</c>; <c>obj</c> for a type with no mapping. </summary>
    public static string FSharpBase(this ColumnModel column) =>
        column.CSharpBase() switch { "short" => "int16", "long" => "int64", "float" => "float32", "object" => "obj", var other => other };

    /// <summary> The F# type as a record field has it: <c>T option</c> when the column can be NULL. </summary>
    public static string FSharp(this ColumnModel column) => column.IsNullable ? column.FSharpBase() + " option" : column.FSharpBase();

    /// <summary> The text parser of the F# <c>Rop.Parse</c> module (written by FS_Rop) that reads this column's type: <c>Parse.int32</c>, <c>Parse.dateTime</c> ... </summary>
    public static string FSharpParser(this ColumnModel column) => column.FSharpBase() switch
    {
        "int" => "Parse.int32",
        "int64" => "Parse.int64",
        "int16" => "Parse.int16",
        "byte" => "Parse.byte",
        "bool" => "Parse.boolean",
        "decimal" => "Parse.decimal",
        "double" => "Parse.double",
        "float32" => "Parse.single",
        "DateTime" => "Parse.dateTime",
        "DateTimeOffset" => "Parse.dateTimeOffset",
        "TimeSpan" => "Parse.timeSpan",
        "Guid" => "Parse.guid",
        "string" => "Parse.text",
        "byte[]" => "Parse.base64",
        _ => "Parse.untyped"
    };

}

/// <summary> Captions made from names. </summary>
public static partial class Labels
{
    [GeneratedRegex("(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])")]
    private static partial Regex WordBreak();

    [GeneratedRegex("^Is[A-Z]")]
    private static partial Regex IsPrefix();

    [GeneratedRegex(" +")]
    private static partial Regex Spaces();

    [GeneratedRegex("^SY_")]
    private static partial Regex SystemPrefix();

    [GeneratedRegex("Id$")]
    private static partial Regex IdSuffix();

    /// <summary> A name as words: <c>CreditLimit</c> is "Credit Limit", <c>SY_Role</c> is "SY Role", <c>RequireCustomerPO</c> is "Require Customer PO". With <paramref name="isFlag"/> a leading
    /// <c>Is</c> is dropped first (<c>IsTaxable</c> is "Taxable"). </summary>
    public static string Words(string name, bool isFlag = false)
    {
        string s = name;
        if (isFlag && IsPrefix().IsMatch(s))
            s = s[2..];
        s = WordBreak().Replace(s.Replace('_', ' '), " ");
        return string.Join(' ', Spaces().Replace(s, " ").Trim().Split(' ').Select(CapsWord));
    }

    // Words an all-capitals name is cut into (SALESTYPECODE is "Sales Type Code"), with the form each is shown in. A word that is not here is never guessed: an all-capitals name that does not cut
    // completely stays as written, so an acronym (PO, UPC, ISCF) keeps its capitals.
    private static readonly Dictionary<string, string> CapsDictionary = new(StringComparer.Ordinal)
    {
        ["ACCT"] = "Account", ["ACCOUNT"] = "Account", ["ACTIVE"] = "Active", ["ADDRESS"] = "Address", ["AMOUNT"] = "Amount", ["AMT"] = "Amount", ["APPROVED"] = "Approved", ["BALANCE"] = "Balance",
        ["BILL"] = "Bill", ["BILLING"] = "Billing", ["BY"] = "By", ["CATEGORY"] = "Category", ["CITY"] = "City", ["CLASS"] = "Class", ["CODE"] = "Code", ["COMMENT"] = "Comment",
        ["CONTACT"] = "Contact", ["COST"] = "Cost", ["COUNT"] = "Count", ["COUNTRY"] = "Country", ["CREATED"] = "Created", ["CREDIT"] = "Credit", ["CURRENCY"] = "Currency", ["CUST"] = "Customer",
        ["CUSTOMER"] = "Customer", ["DATE"] = "Date", ["DAY"] = "Day", ["DAYS"] = "Days", ["DEFAULT"] = "Default", ["DELETED"] = "Deleted", ["DESC"] = "Description", ["DESCRIPTION"] = "Description",
        ["DISCOUNT"] = "Discount", ["DIVISION"] = "Division", ["DUE"] = "Due", ["EMAIL"] = "Email", ["END"] = "End", ["EXEMPT"] = "Exempt", ["EXPIRES"] = "Expires", ["FAX"] = "Fax",
        ["FIRST"] = "First", ["FLAG"] = "Flag", ["FREIGHT"] = "Freight", ["FROM"] = "From", ["GROUP"] = "Group", ["HAS"] = "Has", ["INVOICE"] = "Invoice", ["IS"] = "Is", ["ITEM"] = "Item",
        ["LAST"] = "Last", ["LINE"] = "Line", ["LOCATION"] = "Location", ["LOCK"] = "Lock", ["MODIFIED"] = "Modified", ["NAME"] = "Name", ["NO"] = "Number", ["NON"] = "Non", ["NOTE"] = "Note",
        ["NOTES"] = "Notes", ["NUM"] = "Number", ["NUMBER"] = "Number", ["OF"] = "Of", ["ON"] = "On", ["ORDER"] = "Order", ["PAID"] = "Paid", ["PAYMENT"] = "Payment", ["PHONE"] = "Phone",
        ["PRICE"] = "Price", ["PRIMARY"] = "Primary", ["PRODUCT"] = "Product", ["QTY"] = "Quantity", ["QUANTITY"] = "Quantity", ["RATE"] = "Rate", ["REGION"] = "Region", ["SALES"] = "Sales",
        ["SHIP"] = "Ship", ["SHIPPING"] = "Shipping", ["SO"] = "SO", ["START"] = "Start", ["STATE"] = "State", ["STATUS"] = "Status", ["TAX"] = "Tax", ["TAXABLE"] = "Taxable", ["TERMS"] = "Terms",
        ["TIME"] = "Time", ["TO"] = "To", ["TOTAL"] = "Total", ["TYPE"] = "Type", ["UNIT"] = "Unit", ["UPDATED"] = "Updated", ["VENDOR"] = "Vendor", ["WAREHOUSE"] = "Warehouse", ["WEIGHT"] = "Weight",
        ["ACCEPT"] = "Accept", ["ACCESSED"] = "Accessed", ["ACT"] = "Actual", ["ADDON"] = "Add On", ["ADDR"] = "Address", ["ALIAS"] = "Alias", ["ALL"] = "All",
        ["ALT"] = "Alternate", ["ANT"] = "Anticipated", ["APPLICATION"] = "Application", ["AREA"] = "Area", ["AUTH"] = "Authorization", ["AUTO"] = "Auto", ["AVAILABLE"] = "Available",
        ["BACKLOG"] = "Backlog", ["BACKORDER"] = "Back Order", ["BAL"] = "Balance", ["BANK"] = "Bank", ["BEGIN"] = "Begin", ["BINARY"] = "Binary", ["BLOB"] = "Blob",
        ["BODY"] = "Body", ["BOOKINGS"] = "Bookings", ["BRANCH"] = "Branch", ["BUY"] = "Buy", ["CALL"] = "Call", ["CAN"] = "Can", ["CASE"] = "Case",
        ["CASH"] = "Cash", ["CAT"] = "Category", ["CERT"] = "Certificate", ["CERTIFICATE"] = "Certificate", ["CHANGE"] = "Change", ["CHAR"] = "Char", ["CHARGE"] = "Charge",
        ["CHECK"] = "Check", ["CHECKS"] = "Checks", ["CHILDREN"] = "Children", ["CNT"] = "Count", ["COLOR"] = "Color", ["COLUMN"] = "Column", ["COMM"] = "Commission",
        ["COMMAND"] = "Command", ["COMPANY"] = "Company", ["COMPUTER"] = "Computer", ["CONFIG"] = "Config", ["CONNECT"] = "Connect", ["CONSTRAINT"] = "Constraint", ["CONTROL"] = "Control",
        ["CONV"] = "Conversion", ["COPIES"] = "Copies", ["CORE"] = "Core", ["COUNTY"] = "County", ["CYCLE"] = "Cycle", ["DATA"] = "Data", ["DATABASE"] = "Database",
        ["DATATYPE"] = "Data Type", ["DECIMAL"] = "Decimal", ["DECORATION"] = "Decoration", ["DEFINED"] = "Defined", ["DELIMITER"] = "Delimiter", ["DELIVERY"] = "Delivery", ["DEPENDENT"] = "Dependent",
        ["DEPT"] = "Department", ["DESTINATION"] = "Destination", ["DIAL"] = "Dial", ["DISC"] = "Discount", ["DISPLAY"] = "Display", ["DOC"] = "Document", ["DOCUMENT"] = "Document",
        ["DRILL"] = "Drill", ["DTL"] = "Detail", ["DUNS"] = "DUNS", ["DUPLEX"] = "Duplex", ["DURATION"] = "Duration", ["ECLIENT"] = "E-Client", ["EDI"] = "EDI",
        ["EFFECTIVE"] = "Effective", ["ENGLISH"] = "English", ["ENTER"] = "Enter", ["ENTERPRISE"] = "Enterprise", ["ENTITY"] = "Entity", ["ENUM"] = "Enum", ["ENUMERATION"] = "Enumeration",
        ["ENV"] = "Environment", ["ERROR"] = "Error", ["ESHOP"] = "E-Shop", ["EURO"] = "Euro", ["EVENT"] = "Event", ["EXCH"] = "Exchange", ["EXCHANGE"] = "Exchange",
        ["EXPEDITER"] = "Expediter", ["EXPIRATION"] = "Expiration", ["EXPIRE"] = "Expire", ["EXPORT"] = "Export", ["EXTRACT"] = "Extract", ["FACTOR"] = "Factor", ["FAILURE"] = "Failure",
        ["FAMILY"] = "Family", ["FEES"] = "Fees", ["FIELD"] = "Field", ["FILE"] = "File", ["FILLER"] = "Filler", ["FILTER"] = "Filter", ["FIPS"] = "FIPS",
        ["FIXED"] = "Fixed", ["FLAT"] = "Flat", ["FLOOR"] = "Floor", ["FOLDER"] = "Folder", ["FONT"] = "Font", ["FORM"] = "Form", ["FRONT"] = "Front",
        ["FRT"] = "Freight", ["FUTURE"] = "Future", ["HDR"] = "Header", ["HIGH"] = "High", ["INBOUND"] = "Inbound", ["INCLUDE"] = "Include", ["INDEX"] = "Index",
        ["INFO"] = "Info", ["INQUIRE"] = "Inquire", ["INSIDE"] = "Inside", ["INSTALLED"] = "Installed", ["INSTRUCTION"] = "Instruction", ["INSTRUCTIONS"] = "Instructions", ["INV"] = "Invoice",
        ["ITEMS"] = "Items", ["JOB"] = "Job", ["KIT"] = "Kit", ["LABEL"] = "Label", ["LANGUAGE"] = "Language", ["LENGTH"] = "Length", ["LICENSE"] = "License",
        ["LICENSED"] = "Licensed", ["LIMIT"] = "Limit", ["LINES"] = "Lines", ["LINK"] = "Link", ["LIST"] = "List", ["LOAD"] = "Load", ["LOCALITY"] = "Locality",
        ["LOCKED"] = "Locked", ["LOG"] = "Log", ["LOGGED"] = "Logged", ["LOGO"] = "Logo", ["LOOKUP"] = "Lookup", ["MACHINE"] = "Machine", ["MANAGER"] = "Manager",
        ["MANUAL"] = "Manual", ["MAP"] = "Map", ["MASK"] = "Mask", ["MASTER"] = "Master", ["MAX"] = "Max", ["MEDIA"] = "Media", ["MEMO"] = "Memo",
        ["MESSAGE"] = "Message", ["METHOD"] = "Method", ["MIN"] = "Min", ["MSI"] = "MSI", ["NET"] = "Net", ["NEXT"] = "Next", ["NODE"] = "Node",
        ["OPTION"] = "Option", ["ORDERED"] = "Ordered", ["ORDERS"] = "Orders", ["OTHER"] = "Other", ["OUT"] = "Out", ["OUTBOUND"] = "Outbound", ["OUTSIDE"] = "Outside",
        ["OVERRIDE"] = "Override", ["PAGE"] = "Page", ["PAGES"] = "Pages", ["PARAMETER"] = "Parameter", ["PARENT"] = "Parent", ["PARTNER"] = "Partner", ["PASSWORD"] = "Password",
        ["PAST"] = "Past", ["PATH"] = "Path", ["PCT"] = "Percent", ["PDF"] = "PDF", ["PER"] = "Per", ["PERCENT"] = "Percent", ["PERCENTAGE"] = "Percentage",
        ["PLACED"] = "Placed", ["PLACES"] = "Places", ["PLAN"] = "Plan", ["PMT"] = "Payment", ["PORT"] = "Port", ["POSITION"] = "Position", ["PREFIX"] = "Prefix",
        ["PREREQUISITE"] = "Prerequisite", ["PRINT"] = "Print", ["PRINTER"] = "Printer", ["PRIORITY"] = "Priority", ["PROCESSED"] = "Processed", ["PROD"] = "Product", ["PROMISE"] = "Promise",
        ["QUERY"] = "Query", ["QUEUE"] = "Queue", ["READ"] = "Read", ["REBATE"] = "Rebate", ["REBATES"] = "Rebates", ["REC"] = "Record", ["RECORD"] = "Record",
        ["RECORDS"] = "Records", ["REG"] = "Registration", ["REP"] = "Rep", ["REPORT"] = "Report", ["REQUEST"] = "Request", ["REQUIRED"] = "Required", ["RESOLUTION"] = "Resolution",
        ["RETRY"] = "Retry", ["RETURN"] = "Return", ["RETURNS"] = "Returns", ["ROLE"] = "Role", ["ROUTE"] = "Route", ["ROW"] = "Row", ["RULE"] = "Rule",
        ["RUSH"] = "Rush", ["SALE"] = "Sale", ["SCHED"] = "Schedule", ["SCHEDULE"] = "Schedule", ["SCHEDULED"] = "Scheduled", ["SELECTED"] = "Selected", ["SELL"] = "Sell",
        ["SEND"] = "Send", ["SENT"] = "Sent", ["SEPARATE"] = "Separate", ["SEQ"] = "Sequence", ["SEQUENCE"] = "Sequence", ["SERVER"] = "Server", ["SET"] = "Set",
        ["SETUP"] = "Setup", ["SHARE"] = "Share", ["SHIPPED"] = "Shipped", ["SHOW"] = "Show", ["SIGNATURE"] = "Signature", ["SINGLE"] = "Single", ["SIZE"] = "Size",
        ["SNAP"] = "Snap", ["SOURCE"] = "Source", ["SPECIAL"] = "Special", ["SPEED"] = "Speed", ["SPLIT"] = "Split", ["SQL"] = "SQL", ["STAGE"] = "Stage",
        ["STD"] = "Standard", ["STEP"] = "Step", ["STK"] = "Stock", ["STOCK"] = "Stock", ["SUB"] = "Sub", ["SUBMITTED"] = "Submitted", ["SUFFIX"] = "Suffix",
        ["SUPPORT"] = "Support", ["SURCHARGE"] = "Surcharge", ["SYMBOL"] = "Symbol", ["SYSTEM"] = "System", ["TABLE"] = "Table", ["TAKEN"] = "Taken", ["TEL"] = "Telephone",
        ["TEMPLATE"] = "Template", ["TERRITORY"] = "Territory", ["TEXT"] = "Text", ["TITLE"] = "Title", ["TOT"] = "Total", ["TRANS"] = "Transaction", ["TRAY"] = "Tray",
        ["UPDATE"] = "Update", ["UPGRADED"] = "Upgraded", ["UPLOAD"] = "Upload", ["URL"] = "URL", ["USE"] = "Use", ["USER"] = "User", ["USPS"] = "USPS",
        ["VALIDATION"] = "Validation", ["VALUE"] = "Value", ["VEND"] = "Vendor", ["VERSION"] = "Version", ["VIA"] = "Via", ["WARRANTY"] = "Warranty", ["WEB"] = "Web",
        ["WELCOME"] = "Welcome", ["WHL"] = "Wholesale", ["WHSE"] = "Warehouse", ["XML"] = "XML", ["YTD"] = "YTD",
        ["ABA"] = "ABA", ["ADMIN"] = "Admin", ["AVG"] = "Average", ["BACK"] = "Back", ["BASE"] = "Base", ["BASKET"] = "Basket", ["CARD"] = "Card",
        ["CARRIER"] = "Carrier", ["CATALOG"] = "Catalog", ["CHANNEL"] = "Channel", ["CHILD"] = "Child", ["CLIENT"] = "Client", ["COD"] = "COD", ["CONVERSION"] = "Conversion",
        ["DELAY"] = "Delay", ["DELETE"] = "Delete", ["DIV"] = "Division", ["DOCS"] = "Docs", ["ERRORS"] = "Errors", ["FULL"] = "Full", ["LEFT"] = "Left",
        ["LOCAL"] = "Local", ["MAIL"] = "Mail", ["MICR"] = "MICR", ["MINIMUM"] = "Minimum", ["OBJECT"] = "Object", ["PAY"] = "Pay", ["PRODUCTS"] = "Products",
        ["QUEUED"] = "Queued", ["REPORTS"] = "Reports", ["RESERVED"] = "Reserved", ["RIGHT"] = "Right", ["SECURITY"] = "Security", ["SERIAL"] = "Serial", ["SERVICE"] = "Service",
        ["SHOPPING"] = "Shopping", ["SIC"] = "SIC", ["SOFTWARE"] = "Software", ["SORT"] = "Sort", ["SSL"] = "SSL", ["STANDARD"] = "Standard", ["STREET"] = "Street",
        ["STRING"] = "String", ["SUM"] = "Sum", ["TRANSMISSION"] = "Transmission", ["UOM"] = "UOM", ["UPS"] = "UPS", ["VISIBLE"] = "Visible", ["WARNING"] = "Warning",
        ["WISHLIST"] = "Wish List",
        ["ZIP"] = "Zip"
    };

    private static string CapsWord(string word)
    {
        int letters = word.Length;
        while (letters > 0 && char.IsAsciiDigit(word[letters - 1]))
            letters--;   // BAL1 is "Balance 1"
        string digits = word[letters..];
        word = word[..letters];
        if (word.Length < 3 || !word.All(char.IsAsciiLetterUpper))
            return word + digits;
        // the cut with the fewest words, so SALESTYPE is Sales Type
        var best = new List<string>?[word.Length + 1];
        best[0] = [];
        for (int end = 1; end <= word.Length; end++)
            for (int start = 0; start < end; start++)
                if (best[start] is { } before && CapsDictionary.TryGetValue(word[start..end], out string? shown) && (best[end] is null || before.Count + 1 < best[end]!.Count))
                    best[end] = [.. before, shown];
        string text = best[word.Length] is { } cut ? string.Join(' ', cut) : word;
        return digits.Length == 0 ? text : text + " " + digits;
    }

    /// <summary> The caption of a column: <c>SY_</c> and a trailing <c>Id</c> dropped, then as words (<c>CustomerId</c> is "Customer", <c>BillingAddress</c> is "Billing Address"). </summary>
    public static string Column(string columnName) => Words(IdSuffix().Replace(SystemPrefix().Replace(columnName, ""), ""));

    /// <summary> "Customer Item Number" is "Customer Item #", as on the grids; a caption that is only "Number" keeps its word. </summary>
    internal static string NumberSign(string caption)
    {
        var words = caption.Split(' ');
        if (words.Length < 2)
            return caption;
        for (int i = 0; i < words.Length; i++)
            if (words[i].EqualsIgnoreCase("Number") || words[i].EqualsIgnoreCase("Num"))
                words[i] = "#";
        return string.Join(' ', words);
    }

    /// <summary> The hint inside an empty text box: "Enter credit limit". </summary>
    public static string Placeholder(ColumnModel column) => "Enter " + Column(column.Name).ToLowerInvariant();
}
