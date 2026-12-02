using System.Text.Json;
using CodeGenNew.Core.Traceability;

namespace CodeGenNew.Core.Python;

/// <summary> The Python (FastAPI) counterpart of <see cref="ClassifyWriter"/> (<c>RelationTables</c> and <c>ClassificationTables</c>): the check of a related item save and the route classified of the category table. The words are <see cref="ClassifyWords"/>. </summary>
public static class PythonClassifyWriter
{
    public sealed record RelationNames(RelationShape Shape, PythonTable Table);

    public sealed record CategoryNames(ClassifyShape Shape, PythonTable Category, PythonTable Link, PythonTable? Scheme);

    public static RelationNames? RelationFor(RelationShape? shape, ProjectSettings project) => shape is null ? null : new RelationNames(shape, PythonTable.Of(shape.Table, project));

    public static CategoryNames? CategoryFor(ClassifyShape? shape, ProjectSettings project) =>
        shape is null ? null : new CategoryNames(shape, PythonTable.Of(shape.Category, project), PythonTable.Of(shape.Link, project), shape.SchemeTable is null ? null : PythonTable.Of(shape.SchemeTable, project));

    public static IEnumerable<string> Imports(CategoryNames n)
    {
        yield return "from sqlalchemy import column as classified_column, table as classified_table";
        if (n.Scheme is { } scheme)
            yield return $"from app.models.{scheme.Module} import {scheme.Class}";
    }

    public const string RelationLine = "    check_relation(session, row)";

    private static string Text(string value) => JsonSerializer.Serialize(value);

    private static string Fill(string text, params (string Token, string Value)[] more)
    {
        var words = new (string, string)[]
        {
            ("§SELF_TYPE", Text(ClassifyWords.SelfType)), ("§SELF_TITLE", Text(ClassifyWords.SelfTitle)), ("§SELF_TEXT", Text(ClassifyWords.Self)),
            ("§TAKEN_TYPE", Text(ClassifyWords.TakenType)), ("§TAKEN_TITLE", Text(ClassifyWords.TakenTitle)), ("§TAKEN_TEXT", Text(ClassifyWords.Taken)),
            ("§BAD_TYPE", Text(ClassifyWords.InvalidType)), ("§BAD_TITLE", Text(ClassifyWords.InvalidTitle)), ("§W_NEEDS", Text(ClassifyWords.NeedsCode)), ("§W_NONE", Text(ClassifyWords.NoCode)),
        };
        return TemplateText.FillAll(text.Replace("\r\n", "\n"), [.. more, .. words]);
    }

    private static string F(PythonTable table, ColumnModel? column) => column is null ? "None" : table.FieldOf(column).Name;

    public static string RelationHelpers(RelationNames n)
    {
        var s = n.Shape;
        string type = s.Type is null ? "" : $", §T.{F(n.Table, s.Type)} == row.{F(n.Table, s.Type)}";
        return Fill(""""
def check_relation(session: Session, row) -> None:
    """An item is not related to itself (400), and a pair and kind of relation is recorded once (409)."""
    if row.§ITEM == row.§REL:
        session.rollback()
        raise ApiError(400, §SELF_TITLE, problem_type=§SELF_TYPE, detail=§SELF_TEXT)
    with session.no_autoflush:
        query = select(§T.§KEY).where(§T.§ITEM == row.§ITEM, §T.§REL == row.§REL§TYPE)
        if row.§KEY is not None:
            query = query.where(§T.§KEY != row.§KEY)
        taken = session.scalars(query).first()
    if taken is not None:
        session.rollback()
        raise ApiError(409, §TAKEN_TITLE, problem_type=§TAKEN_TYPE, detail=§TAKEN_TEXT)


"""".Replace("§TYPE", type), ("§T", n.Table.Class), ("§ITEM", F(n.Table, s.Item)), ("§REL", F(n.Table, s.Related)), ("§KEY", F(n.Table, s.Key)));
    }

    public static string CategoryRoutes(CategoryNames n, string readDepends, string userParameter)
    {
        var s = n.Shape;
        string name = s.Name is null ? "None" : $"{n.Category.Class}.{F(n.Category, s.Name)}";
        string scheme = n.Scheme is null || s.SchemeKey is null || s.SchemeId is null || s.SchemeCode is null ? "" :
            $"    if scheme is not None and scheme.strip():\n        query = query.where({n.Category.Class}.{F(n.Category, s.SchemeKey)}.in_(select({n.Scheme.Class}.{F(n.Scheme, s.SchemeId)}).where({n.Scheme.Class}.{F(n.Scheme, s.SchemeCode)} == scheme.strip())))\n";
        string walk = s.Parent is null ? "" :
            $"    level = list(ids)\n    while level:\n        level = [key for key in session.scalars(select({n.Category.Class}.{F(n.Category, s.Key)}).where({n.Category.Class}.{F(n.Category, s.Parent)}.in_(level))).all() if key not in ids]\n        ids += level\n";
        string linkTable = $"classified_table({Text(s.Link.DbTableName)}, classified_column({Text(s.LinkItem.DbName)}), classified_column({Text(s.LinkCategory.DbName)})"
            + (!(s.Link.Dialect is SqlDialect.SqlServer or SqlDialect.PostgreSql) || s.Link.SchemaName.EqualsIgnoreCase(CodeGenNew.Core.Sql.DialectInfo.For(s.Link.Dialect).DefaultSchema) ? ")" : $", schema={Text(s.Link.SchemaName)})");
        return Fill(""""
CLASSIFIED_LINK = §LINKTABLE


@router.get("§ROUTE/§CLASSIFIED"§READ)
def classified_items(code: str | None = Query(None), scheme: str | None = Query(None), session: Session = Depends(get_session)§USER):
    """The items in the category with a commodity code and in every category under it."""
    if code is None or not code.strip():
        raise ApiError(400, §BAD_TITLE, problem_type=§BAD_TYPE, detail=§W_NEEDS)
    wanted = code.strip()
    query = select(§C.§CKEY, §NAME).where(§C.§CODE == wanted)
§SCHEME    roots = session.execute(query).all()
    if not roots:
        raise ApiError(404, §BAD_TITLE, problem_type=§BAD_TYPE, detail=§W_NONE)
    ids = [row[0] for row in roots]
§WALK    items = sorted(set(int(item) for item in session.scalars(select(CLASSIFIED_LINK.c.§LI).where(CLASSIFIED_LINK.c.§LC.in_(ids))).all()))
    label = roots[0][1]
    shown = f" ({label})" if label else ""
    listed = "" if not items else ": " + ", ".join(str(item) for item in items[:20]) + (", ..." if len(items) > 20 else "")
    summary = f"Code {wanted}{shown}: {len(ids)} categor{'y' if len(ids) == 1 else 'ies'} with the ones under it, {len(items)} item(s){listed}"
    return {"code": wanted, "name": label, "categories": len(ids), "items": items, "summary": summary}


"""", ("§ROUTE", n.Category.Route), ("§CLASSIFIED", ClassifyPlan.ClassifiedRoute), ("§READ", readDepends), ("§USER", userParameter), ("§C", n.Category.Class), ("§CKEY", F(n.Category, s.Key)),
            ("§CODE", F(n.Category, s.Code)), ("§NAME", name), ("§SCHEME", scheme), ("§WALK", walk), ("§LINKTABLE", linkTable), ("§LI", s.LinkItem.DbName), ("§LC", s.LinkCategory.DbName));
    }
}
