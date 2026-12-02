using System.Text;

namespace CodeGenNew.Core.Rust;

/// <summary> The Rust (axum, sqlx) counterpart of the default-row part of <see cref="RowShapeWriter"/>: a table listed in <c>DefaultRowTables</c> keeps exactly one default row per group. A save settles the mark
/// before the row is written (<c>settle_default</c>) and, when the row asks for the mark while another row holds it, moves it in the transaction of the save (<c>move_default</c>); a delete of the default row hands the mark
/// to the next row in the transaction of the delete, and <c>POST {id}/make-default</c> moves it in one of its own. Written into the table's own router (RS_Routes). </summary>
public static class RustDefaultWriter
{
    /// <summary> A group column: the struct field, the database column and whether the field is optional. </summary>
    public sealed record Group(string Field, string Column, bool IsOption);

    /// <summary> What the code needs of the table: struct, key and flag fields, the group columns and the table. </summary>
    public sealed record Names(string Struct, string KeyField, string KeyColumn, string KeyType, string FlagField, string FlagColumn, IReadOnlyList<Group> Groups, string Table);

    /// <summary> The route line to add to the router. </summary>
    public static string RouteLine(string route, string writeLayer) => $"        .route(\"{route}/{{id}}/make-default\", post(make_default){writeLayer})\n";

    /// <summary> The statements of the create handler that insert the row and move the mark, in one transaction. </summary>
    public static string CreateLines(string keyField) =>
        "    let mut tx = pool.begin().await?;\n"
        + "    let row = repo::insert_in(&mut tx, &row).await?;\n"
        + "    if moves_default {\n        move_default(&mut tx, &row).await?;\n    }\n"
        + "    tx.commit().await?;\n"
        + $"    let row = if moves_default {{\n        repo::get_by_id(&pool, row.{keyField}).await?.ok_or(ApiError::NotFound)?\n    }} else {{\n        row\n    }};";

    /// <summary> The statements of the update handler that save the row and move the mark, in one transaction. </summary>
    public static string UpdateLines(string id) =>
        "    let moves_default = settle_default(&pool, Some(id), &mut row).await?;\n"
        + "    let mut tx = pool.begin().await?;\n"
        + $"    let saved = repo::update_in(&mut tx, {id}, &row).await?.ok_or(ApiError::NotFound)?;\n"
        + "    if moves_default {\n        move_default(&mut tx, &saved).await?;\n    }\n"
        + "    tx.commit().await?;\n"
        + "    if moves_default {\n"
        + $"        return repo::get_by_id(&pool, {id}).await?.map(Json).ok_or(ApiError::NotFound);\n"
        + "    }\n"
        + "    Ok(Json(saved))";

    /// <summary> The statements of the delete handler that hand the mark on and remove the row, in one transaction; <paramref name="remove"/> is the repository call against <c>tx</c>. </summary>
    public static string DeleteLines(string remove) =>
        "    let mut tx = pool.begin().await?;\n"
        + "    promote_default(&mut tx, id).await?;\n"
        + $"    let removed = {remove}.await?;\n"
        + "    tx.commit().await?;\n"
        + "    match removed {";

    public static string Code(Names n)
    {
        var groups = new StringBuilder();
        foreach (var g in n.Groups)
            groups.Append(g.IsOption
                ? $"    match &row.{g.Field} {{\n        Some(value) => {{\n            builder.push({RustTable.Raw($" AND {g.Column} = ")}).push_bind(value.clone());\n        }}\n        None => {{\n            builder.push({RustTable.Raw($" AND {g.Column} IS NULL")});\n        }}\n    }}\n"
                : $"    builder.push({RustTable.Raw($" AND {g.Column} = ")}).push_bind(row.{g.Field}.clone());\n");
        string differs = string.Join(" || ", n.Groups.Select(g => $"stored.{g.Field} != row.{g.Field}"));
        return TemplateText.FillAll(Text, ("§STRUCT", n.Struct), ("§KEYFIELD", n.KeyField), ("§KEYCOLUMN", n.KeyColumn), ("§KT", n.KeyType), ("§FLAGFIELD", n.FlagField), ("§FLAGCOLUMN", n.FlagColumn),
            ("§TABLE", n.Table), ("§GROUPS", groups.ToString()), ("§DIFFERS", differs), ("§MOVED_TYPE", DefaultRowScreens.MovedType), ("§MOVED_TITLE", DefaultRowScreens.MovedTitle),
            ("§LEAVES_TEXT", DefaultRowScreens.LeavesGroupText), ("§TAKEN_TEXT", DefaultRowScreens.GroupTakenText),
            ("§MANY_TYPE", DefaultRowScreens.ManyType), ("§MANY_TITLE", DefaultRowScreens.ManyTitle), ("§MANY_TEXT", DefaultRowScreens.ManyText));
    }

    private const string Text = """"
/// Adds the test that a row is in the same group as `row`.
fn push_group(builder: &mut sqlx::QueryBuilder<Db>, row: &§STRUCT) {
§GROUPS}

/// Exactly one row of a group is the default: a row saved without the mark gets it when its group has none. A row that asks for the mark while another row holds it is saved without it and gets it from
/// refused (409): a save never leaves two marks in a group, and Make default (`move_default`) is how the mark moves.
async fn settle_default(pool: &Pool, row_id: Option<§KT>, row: &mut §STRUCT) -> ApiResult<bool> {
    let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT COUNT(*) FROM §TABLE WHERE §FLAGCOLUMN = "#);
    builder.push_bind(true);
    if let Some(id) = row_id {
        builder.push(r#" AND §KEYCOLUMN <> "#).push_bind(id);
    }
    push_group(&mut builder, row);
    let has_default = builder.build_query_scalar::<i64>().fetch_one(pool).await? > 0;
    if let Some(id) = row_id {
        // the default row of a group moves: its own group would be left without a default, or the new group would have two
        if let Some(stored) = repo::get_by_id(pool, id.clone()).await? {
            if stored.§FLAGFIELD && (§DIFFERS) {
                let mut before = sqlx::QueryBuilder::<Db>::new(r#"SELECT COUNT(*) FROM §TABLE WHERE §KEYCOLUMN <> "#);
                before.push_bind(id.clone());
                push_group(&mut before, &stored);
                if before.build_query_scalar::<i64>().fetch_one(pool).await? > 0 {
                    return Err(ApiError::Rejected(409, "§MOVED_TYPE", "§MOVED_TITLE", "§LEAVES_TEXT".into()));
                }
                if has_default {
                    return Err(ApiError::Rejected(409, "§MOVED_TYPE", "§MOVED_TITLE", "§TAKEN_TEXT".into()));
                }
            }
        }
    }
    if !row.§FLAGFIELD {
        row.§FLAGFIELD = !has_default;
        return Ok(false);
    }
    if has_default {
        return Err(ApiError::Rejected(409, "§MANY_TYPE", "§MANY_TITLE", "§MANY_TEXT".into()));
    }
    Ok(false)
}

/// The row takes the mark from the others of its group, in the caller's transaction.
async fn move_default(tx: &mut sqlx::Transaction<'_, Db>, row: &§STRUCT) -> ApiResult<()> {
    let mut clear = sqlx::QueryBuilder::<Db>::new(r#"UPDATE §TABLE SET §FLAGCOLUMN = "#);
    clear.push_bind(false).push(r#" WHERE §FLAGCOLUMN = "#).push_bind(true).push(r#" AND §KEYCOLUMN <> "#).push_bind(row.§KEYFIELD.clone());
    push_group(&mut clear, row);
    clear.build().execute(&mut **tx).await?;
    let mut mark = sqlx::QueryBuilder::<Db>::new(r#"UPDATE §TABLE SET §FLAGCOLUMN = "#);
    mark.push_bind(true).push(r#" WHERE §KEYCOLUMN = "#).push_bind(row.§KEYFIELD.clone());
    mark.build().execute(&mut **tx).await?;
    Ok(())
}

/// Before the default row of a group is deleted, the mark moves to the next row of the group (the lowest key); the deleted row never keeps it.
async fn promote_default(tx: &mut sqlx::Transaction<'_, Db>, id: §KT) -> ApiResult<()> {
    let Some(row) = repo::get_by_id_in(tx, id).await? else {
        return Ok(());
    };
    if !row.§FLAGFIELD {
        return Ok(());
    }
    let mut builder = sqlx::QueryBuilder::<Db>::new(r#"SELECT §KEYCOLUMN FROM §TABLE WHERE §KEYCOLUMN <> "#);
    builder.push_bind(id);
    push_group(&mut builder, &row);
    builder.push(r#" ORDER BY §KEYCOLUMN LIMIT 1"#);
    let next = builder.build_query_scalar::<§KT>().fetch_optional(&mut **tx).await?;
    let mut clear = sqlx::QueryBuilder::<Db>::new(r#"UPDATE §TABLE SET §FLAGCOLUMN = "#);
    clear.push_bind(false).push(r#" WHERE §KEYCOLUMN = "#).push_bind(id);
    clear.build().execute(&mut **tx).await?;
    if let Some(next) = next {
        let mut mark = sqlx::QueryBuilder::<Db>::new(r#"UPDATE §TABLE SET §FLAGCOLUMN = "#);
        mark.push_bind(true).push(r#" WHERE §KEYCOLUMN = "#).push_bind(next);
        mark.build().execute(&mut **tx).await?;
    }
    Ok(())
}

/// The row becomes the default of its group and the others lose the mark, in one transaction.
async fn make_default(State(pool): State<Pool>, Path(id): Path<§KT>) -> ApiResult<Json<§STRUCT>> {
    let row = repo::get_by_id(&pool, id).await?.ok_or(ApiError::NotFound)?;
    if !row.§FLAGFIELD {
        let mut tx = pool.begin().await?;
        move_default(&mut tx, &row).await?;
        tx.commit().await?;
    }
    repo::get_by_id(&pool, id).await?.map(Json).ok_or(ApiError::NotFound)
}

"""";
}
