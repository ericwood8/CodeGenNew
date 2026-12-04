namespace CodeGenNew.Core;

/// <summary> The user table the sign-in reads, resolved against the schema: the name, password hash, owner and role columns. </summary>
public sealed record UserTableShape(TableModel Table, ColumnModel UserName, ColumnModel PasswordHash, ColumnModel? Owner, ColumnModel? Role, string RoleWhenTrue, string RoleWhenFalse, ColumnModel? Admin)
{
    /// <summary> True when the role column is a yes/no column (a manager flag), so the role is one of two fixed names; otherwise the column holds the role's name. </summary>
    public bool RoleIsFlag => Role is { IsBooleanColumn: true };
}
