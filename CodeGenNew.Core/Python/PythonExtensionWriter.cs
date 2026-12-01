using System.Text;
using CodeGenNew.Core.References;
using CodeGenNew.Core.Sql;
using CodeGenNew.Core.Tenant;

namespace CodeGenNew.Core.Python;

/// <summary> The child rows a table's Python router saves with a row (<c>EditableChildren</c>): the body of a create or update takes each child list as a list and each one-to-one extension as an object, saved in the
/// same transaction as the row. </summary>
public static class PythonExtensionWriter
{
    /// <summary> The name of the body's class: the table's schema plus the child properties. </summary>
    public static string BodyClass(PythonTable table) => table.Class + "Write";

    public static IEnumerable<string> Imports(IReadOnlyList<ExtensionSave> saves, IReadOnlyList<ChildListSave> lists, ProjectSettings project)
    {
        yield return "from typing import Any";
        yield return "from pydantic import Field, ValidationError";
        foreach (var table in saves.Select(s => s.Table).Concat(lists.Select(l => l.Table)))
        {
            var child = PythonTable.Of(table, project);
            yield return $"from app.models.{child.Module} import {child.Class}";
            yield return $"from app.schemas.{child.Module} import {child.Schema}";
            // the dates the server stamps on a child row
            var stamped = child.StampedOnNew.Concat(child.StampedOnChange).ToList();
            if (stamped.Any(f => f.Column.IsDateOnlyColumn))
                yield return "from datetime import date";
            if (stamped.Any(f => !f.Column.IsDateOnlyColumn))
                yield return "from datetime import datetime";
        }
        if (saves.Any(s => s.Foreign.Count > 0) || lists.Any(l => l.Foreign.Count > 0))
        {
            yield return ForeignRowRouters.PythonImport;
        }
    }

    /// <summary> Whether <c>save_children</c> takes the caller. </summary>
    public static bool NeedsUser(IReadOnlyList<ExtensionSave> saves, IReadOnlyList<ChildListSave> lists) => saves.Any(s => s.NeedsUser) || lists.Any(l => l.NeedsUser);

    /// <summary> The body class, a check of each child table's foreign keys, and <c>save_children</c>. </summary>
    public static string Helpers(PythonTable table, IReadOnlyList<ExtensionSave> saves, IReadOnlyList<ChildListSave> lists, ProjectSettings project, DialectInfo di)
    {
        var o = new StringBuilder();
        void L(string s = "") => o.Append(s).Append('\n');
        L($"class {BodyClass(table)}({table.Schema}):");
        L("    \"\"\"The body of a create or update: the row and its child rows (EditableChildren). A list holds a child's rows, an object a one-to-one extension's values (null removes it); a body without one leaves those rows alone.\"\"\"");
        L();
        foreach (var save in lists)
            L($"    {save.Snake}: list[dict[str, Any]] | None = Field(None, alias=\"{save.JsonName}\")");
        foreach (var save in saves)
            L($"    {save.Snake}: dict[str, Any] | None = Field(None, alias=\"{save.JsonName}\")");
        var checkedTables = lists.Where(l => l.Foreign.Count > 0).Select(l => (l.Table, l.Foreign, l.Snake))
            .Concat(saves.Where(s => s.Foreign.Count > 0).Select(s => (s.Table, s.Foreign, s.Snake)));
        foreach (var (checkedTable, foreign, snake) in checkedTables)
        {
            var child = PythonTable.Of(checkedTable, project);
            L();
            L();
            o.Append(ForeignRowRouters.PythonHelpers(checkedTable, foreign, project, di, c => child.Fields.First(f => f.Column.Name.EqualsIgnoreCase(c.Name)).Name, "_" + snake));
        }
        L();
        L();
        L($"def save_children(session: Session, {(NeedsUser(saves, lists) ? "user: CurrentUser, " : "")}row_id, body: {BodyClass(table)}) -> None:");
        foreach (var save in lists)
            List(L, save, project);
        foreach (var save in saves)
            Extension(L, save, project);
        return o.ToString();
    }

    private static string Refusal(string detail) => $"raise ApiError(400, \"{ExtensionSave.Title}\", problem_type=\"{ProblemTypes.InvalidRows}\", detail={detail})";

    private static void Stamp(Action<string> line, IReadOnlyList<PythonField> fields, string indent)
    {
        foreach (var f in fields)
            line($"{indent}current.{f.Name} = {PythonTable.Now(f)}");
    }

    // the rows of one child: a stored row that is no longer listed is removed, a row with a key is changed and a row without one is added
    private static void List(Action<string> L, ChildListSave save, ProjectSettings project)
    {
        var child = PythonTable.Of(save.Table, project);
        var key = child.Fields.First(f => f.Column.Name.EqualsIgnoreCase(save.Key.Name));
        var link = child.Fields.First(f => f.Column.Name.EqualsIgnoreCase(save.Link.Name));
        var tenant = save.Tenant is null ? null : child.Fields.First(f => f.Column.Name.EqualsIgnoreCase(save.Tenant.Name));
        var schemaKey = child.SchemaFields.First(f => f.Column.Name.EqualsIgnoreCase(save.Key.Name));
        var schemaLink = child.SchemaFields.First(f => f.Column.Name.EqualsIgnoreCase(save.Link.Name));
        var schemaTenant = tenant is null ? null : child.SchemaFields.First(f => f.Column.Name.EqualsIgnoreCase(save.Tenant!.Name));
        string noun = ForeignRowPlan.Noun(save.Table);
        L($"    if body.{save.Snake} is not None:");
        if (tenant is not null)
        {
            L("        if user.tenant_id is None:");
            L("            " + Refusal($"\"{TenantWords.NoTenant}\""));
        }
        string where = $"{child.Class}.{link.Name} == row_id" + (tenant is null ? "" : $", {child.Class}.{tenant.Name} == user.tenant_id");
        L($"        stored = {{row.{key.Name}: row for row in session.scalars(select({child.Class}).where({where}))}}");
        L("        sent = []");
        L($"        for values in body.{save.Snake}:");
        string forced = $"\"{schemaLink.Json}\": row_id" + (schemaTenant is null ? "" : $", \"{schemaTenant.Json}\": user.tenant_id");
        L("            try:");
        L($"                sent.append({child.Schema}.model_validate({{\"{schemaKey.Json}\": 0, **values, {forced}}}))");
        L("            except ValidationError as error:");
        L("                " + Refusal($"\"The {noun} cannot be read: \" + \", \".join(str(e[\"loc\"][0]) for e in error.errors() if e[\"loc\"])") + " from None");
        L("        kept = set()");
        L("        for item in sent:");
        L($"            if item.{schemaKey.Name}:");
        L($"                if item.{schemaKey.Name} not in stored or item.{schemaKey.Name} in kept:");
        L("                    " + Refusal($"f\"The row with the key {{item.{schemaKey.Name}}}{save.NotOfThisRow}\""));
        L($"                kept.add(item.{schemaKey.Name})");
        L("        for stored_key, row in stored.items():");
        L("            if stored_key not in kept:");
        L("                session.delete(row)");
        L("        session.flush()   # the removals first, so a unique value they held can be used again");
        L("        for item in sent:");
        L($"            current = stored.get(item.{schemaKey.Name}) if item.{schemaKey.Name} else None");
        L("            if current is None:");
        L($"                current = {child.Class}(**{{**item.columns(), \"{link.Name}\": row_id}})");
        if (tenant is not null)
            L($"                current.{tenant.Name} = user.tenant_id");
        Stamp(L, child.StampedOnNew, "                ");
        if (save.Foreign.Count > 0)
            L($"                refuse_foreign_rows_{save.Snake}(session, user, current)");
        L("                session.add(current)");
        L("            else:");
        if (save.Foreign.Count > 0)
            L($"                before = foreign_values_{save.Snake}(current)");
        L("                for name, value in item.changes().items():");
        L("                    setattr(current, name, value)");
        if (tenant is not null)
            L($"                current.{tenant.Name} = user.tenant_id");
        Stamp(L, child.StampedOnChange, "                ");
        if (save.Foreign.Count > 0)
            L($"                refuse_foreign_rows_{save.Snake}(session, user, current, before)");
    }

    private static void Extension(Action<string> L, ExtensionSave save, ProjectSettings project)
    {
        var child = PythonTable.Of(save.Table, project);
        var key = child.Fields.First(f => f.Column.Name.EqualsIgnoreCase(save.Link.Name));
        var tenant = save.Tenant is null ? null : child.Fields.First(f => f.Column.Name.EqualsIgnoreCase(save.Tenant.Name));
        var schemaKey = child.SchemaFields.First(f => f.Column.Name.EqualsIgnoreCase(save.Link.Name));
        var schemaTenant = tenant is null ? null : child.SchemaFields.First(f => f.Column.Name.EqualsIgnoreCase(save.Tenant!.Name));
        string noun = ForeignRowPlan.Noun(save.Table);
        L($"    if \"{save.Snake}\" in body.model_fields_set:");
        L($"        current = session.get({child.Class}, row_id)");
        L($"        if body.{save.Snake} is None:");
        L("            if current is not None:");
        L("                session.delete(current)");
        L("        else:");
        if (tenant is not null)
        {
            L("            if user.tenant_id is None:");
            L("                " + Refusal($"\"{TenantWords.NoTenant}\""));
        }
        string values = $"**body.{save.Snake}, \"{schemaKey.Json}\": row_id" + (schemaTenant is null ? "" : $", \"{schemaTenant.Json}\": user.tenant_id");
        L("            try:");
        L($"                sent = {child.Schema}.model_validate({{{values}}})");
        L("            except ValidationError as error:");
        L("                " + Refusal($"\"The {noun} cannot be read: \" + \", \".join(str(e[\"loc\"][0]) for e in error.errors() if e[\"loc\"])") + " from None");
        if (save.Foreign.Count > 0)
            L($"            before = None if current is None else foreign_values_{save.Snake}(current)");
        L("            if current is None:");
        L($"                current = {child.Class}(**{{**sent.columns(), \"{key.Name}\": row_id}})");
        if (tenant is not null)
            L($"                current.{tenant.Name} = user.tenant_id");
        Stamp(L, child.StampedOnNew, "                ");
        if (save.Foreign.Count > 0)
            L($"                refuse_foreign_rows_{save.Snake}(session, user, current)");
        L("                session.add(current)");
        L("            else:");
        L("                for name, value in sent.changes().items():");
        L("                    setattr(current, name, value)");
        if (tenant is not null)
            L($"                current.{tenant.Name} = user.tenant_id");
        Stamp(L, child.StampedOnChange, "                ");
        if (save.Foreign.Count > 0)
            L($"                refuse_foreign_rows_{save.Snake}(session, user, current, before)");
    }
}
