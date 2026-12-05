namespace CodeGenNew.Core;

/// <summary> Why a template cannot write for a table: it has no single int, uniqueidentifier or text primary key. The sentence is the same in every template that needs one, so the templates only name themselves. </summary>
public static class KeyProblem
{
    /// <summary> What reads the key, put in brackets after "primary key". </summary>
    public enum Reader { None, Routes, Repository }

    public static string Text(string template, TableModel table, ColumnModel? key, Reader reader = Reader.None)
    {
        string because = reader switch
        {
            Reader.Routes => " (the routes take the id as {id:int}, {id:guid} or {id})",
            Reader.Repository => " (CS_Repo's GenericRepo<T, TKey> takes it as the id)",
            _ => "",
        };
        string has = table.PrimaryKeyColumns.Count == 0 ? "none." : table.PrimaryKeyColumns.Count > 1 ? "a composite primary key." : $"a {key?.SqlTypeDeclaration} primary key.";
        return $"{template} needs a table with a single int, uniqueidentifier or text primary key{because}, but [{table.SchemaName}].[{table.TableName}] has {has}";
    }
}
