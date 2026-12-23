namespace CodeGenNew.Core.Api;

/// <summary> The text a drop-down shows for a table that has no name column of its own, built from the parts the project lists
/// (<c>LookupLabels=CustomerStorageItem=ProductId+BinLocation</c>): a key to a parent shows that parent's display column, any other column shows itself. </summary>
public static class LookupLabel
{
    public const string Separator = " - ";

    /// <summary> The C# expression of a row <c>c</c> that gives the label, or null when the project lists none for the table or a listed part is not a column of it. </summary>
    public static string? Expression(TableModel model, ProjectSettings project)
    {
        if (project.LookupLabelParts(model.TableName) is not { Count: > 0 } parts)
            return null;
        var navigations = EntityNavigations.Of(model, fk => project.NoNavigationFor(fk.ReferencedTable, fk.ReferencedLookupShape));
        var texts = new List<string>();
        foreach (string part in parts)
        {
            var column = model.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(part));
            if (column is null)
                return null;
            var navigation = navigations.FirstOrDefault(n => n.Column.Name.EqualsIgnoreCase(column.Name));
            if (navigation is not null)
            {
                if (navigation.ForeignKey.ReferencedDisplayColumns.Count == 0)
                    return null;
                texts.Add($"c.{navigation.Role}.{navigation.ForeignKey.ReferencedDisplayColumns[0]}");
            }
            else
                texts.Add(column.IsStringColumn ? $"c.{column.Name}" : $"c.{column.Name}.ToString()");
        }
        return "\"\" + " + string.Join($" + \"{Separator}\" + ", texts);
    }
}
