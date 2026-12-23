using System.Text;
using CodeGenNew.Core.Trees;
using CodeGenNew.Core.Allowance;
using CodeGenNew.Core.Catalog;
using CodeGenNew.Core.Content;
using CodeGenNew.Core.Manufacturer;
using CodeGenNew.Core.Naming;
using CodeGenNew.Core.OrderQuantity;
using CodeGenNew.Core.Party;
using CodeGenNew.Core.Payment;
using CodeGenNew.Core.Price;
using CodeGenNew.Core.Rate;
using CodeGenNew.Core.Sql;
using CodeGenNew.Core.Stock;
using CodeGenNew.Core.Tax;
using CodeGenNew.Core.Totals;

namespace CodeGenNew.Core.Api;

/// <summary> The C# of the row-shape checks and routes (<c>TreeTables</c>, <c>SoftDeleteTables</c>, <c>EffectiveDatedTables</c>): per table a static <c>&lt;Table&gt;Shape</c> class the table's API calls before a save and before a delete
/// (<c>CheckSaveAsync</c>, <c>CheckDeleteAsync</c>) and that maps the extra routes. The text uses <c>§</c> tokens so the code reads as code. </summary>
public static class RowShapeWriter
{
    /// <summary> Whether the table's API has to call <c>CheckSaveAsync</c>. </summary>
    public static bool HasSaveCheck(TableModel table, ProjectSettings project) => ManufacturerNumberPlan.IsProductTable(table.TableName, project) || OrderQuantityPlan.IsLineTable(table.TableName, project) || TableShapes.For(table, project).Tree is not null || TableShapes.For(table, project).Content is not null || TableShapes.For(table, project).Asset is not null || TableShapes.For(table, project).Effective is not null || TableShapes.For(table, project).DefaultRow is not null || TableShapes.For(table, project).SortedRow is not null || SnapshotPlan.IsListed(table.TableName, project) || PolymorphicPlan.IsLinkTable(table.TableName, project) || PartyPlan.IsIdentifierTable(table.TableName, project) || RatePlan.IsListed(table.TableName, project) || PriceListPlan.IsListed(table.TableName, project) || PaymentPlan.IsListed(table.TableName, project) || RateDocumentPlan.IsListed(table.TableName, project) || TaxLinePlan.IsListed(table.TableName, project) || AllowanceChargePlan.IsListed(table.TableName, project) || StockPlan.IsLevel(table.TableName, project) || Packing.PackingPlan.IsListed(table.TableName, project) || Packing.PackingPlan.ForItem(table, project) is not null;

    /// <summary> Whether the table's API has to call <c>CheckDeleteAsync</c>. </summary>
    public static bool HasDeleteCheck(TableModel table, ProjectSettings project) => TableShapes.For(table, project).Tree is not null || TableShapes.For(table, project).SoftDelete is not null || TableShapes.For(table, project).Asset is not null || TableShapes.For(table, project).DefaultRow is not null || PolymorphicPlan.RefusesDeleteOf(table.TableName, project) || StockPlan.IsLevel(table.TableName, project);

    /// <summary> Whether the table's API has to call <c>AfterDeleteAsync</c> (an asset table removes its file, a linked table may remove its links). </summary>
    public static bool HasAfterDelete(TableModel table, ProjectSettings project) => TableShapes.For(table, project).Asset is not null || PolymorphicPlan.RemovesLinksOf(table.TableName, project);

    public static string File(DatabaseModel database, ProjectSettings project, string contextType, string[] usings)
    {
        var tables = database.Tables.Where(t => RowShapePlan.Has(t, project)).OrderBy(t => t.TableName, StringComparer.OrdinalIgnoreCase).ToList();
        var o = new StringBuilder();
        foreach (string u in usings)
            o.Append($"using {u};\n");
        o.Append("using Microsoft.AspNetCore.Mvc;\nusing Microsoft.EntityFrameworkCore;\n\n");
        o.Append(Shared.Replace("§TREE_CYCLE", RowShapeWords.TreeCycleType).Replace("§TREE_DEEP", RowShapeWords.TreeTooDeepType).Replace("§TREE_CHILDREN", RowShapeWords.TreeHasChildrenType)
            .Replace("§EFF_RANGE", RowShapeWords.EffectiveRangeType).Replace("§EFF_OVERLAP", RowShapeWords.EffectiveOverlapType).Replace("§NOT_DELETED", RowShapeWords.NotDeletedType).Replace("§SNAP_PARENT", RowShapeWords.SnapshotParentType).Replace("§SNAP_TITLE", RowShapeWords.SnapshotParentTitle).Replace("§SLUG_TAKEN", ContentWords.SlugTakenType)
            .Replace("§ID_TAKEN", PartyWords.IdentifierTakenType).Replace("§ID_TITLE", PartyWords.IdentifierTakenTitle)
            .Replace("§RATE_INVALID_TITLE", RateWords.InvalidTitle).Replace("§RATE_INVALID", RateWords.InvalidType).Replace("§RATE_TAKEN_TITLE", RateWords.TakenTitle).Replace("§RATE_TAKEN", RateWords.TakenType)
            .Replace("§PRICE_INVALID_TITLE", PriceWords.InvalidTitle).Replace("§PRICE_INVALID", PriceWords.InvalidType).Replace("§PRICE_TAKEN_TITLE", PriceWords.TakenTitle).Replace("§PRICE_TAKEN", PriceWords.TakenType)
            .Replace("§PAY_INVALID_TITLE", PaymentWords.InvalidTitle).Replace("§PAY_INVALID", PaymentWords.InvalidType).Replace("§PAY_OVER_TITLE", PaymentWords.OverTotalTitle).Replace("§PAY_OVER", PaymentWords.OverTotalType)
            .Replace("§LEDGER_DUP_TITLE", PaymentWords.LedgerDuplicateTitle).Replace("§LEDGER_DUP", PaymentWords.LedgerDuplicateType).Replace("§CAPTURE_OVER_TITLE", PaymentWords.CaptureOverTitle).Replace("§CAPTURE_OVER", PaymentWords.CaptureOverType).Replace("§REFUND_OVER_TITLE", PaymentWords.RefundOverTitle).Replace("§REFUND_OVER", PaymentWords.RefundOverType)
            .Replace("§PRICE_MISSING_TITLE", PriceWords.MissingTitle).Replace("§PRICE_MISSING", PriceWords.MissingType)
            .Replace("§RATE_NEEDED_TITLE", RateWords.NeededTitle).Replace("§RATE_NEEDED", RateWords.NeededType).Replace("§RATE_MISSING_TITLE", RateWords.MissingTitle).Replace("§RATE_MISSING", RateWords.MissingType)
            .Replace("§TAX_NOTINFORCE_TITLE", TaxWords.NotInForceTitle).Replace("§TAX_NOTINFORCE", TaxWords.NotInForceType).Replace("§TAX_UNKNOWN_TITLE", TaxWords.UnknownTitle).Replace("§TAX_UNKNOWN", TaxWords.UnknownType)
            .Replace("§ALLOWANCE_TITLE", AllowanceChargeWords.InvalidTitle).Replace("§ALLOWANCE", AllowanceChargeWords.InvalidType));
        if (project.PolymorphicLinks.Length > 0)
            o.Append(LinkShared.Replace("§UNKNOWN_TYPE", LinkWords.UnknownTypeType).Replace("§MISSING_TYPE", LinkWords.TargetMissingType).Replace("§INUSE_TYPE", LinkWords.TargetInUseType));
        if (project.DefaultRowTables.Length > 0)
            o.Append(DefaultRowShared);
        if (project.OrderQuantityTables.Length > 0)
            o.Append(OrderQuantityWriter.Shared);
        if (tables.Any(t => TableShapes.For(t, project).Asset is not null) || project.UploadUrlColumns.Length > 0)
            o.Append(AssetShared(project));
        if (project.UploadUrlColumns.Length > 0)
            o.Append(UploadedFilesCode.Replace("§AUTH", project.ApiAuth ? ".RequireAuthorization()" : ""));
        foreach (var table in tables)
            o.Append(PerTable(table, project, contextType, database));
        var trees = tables.Where(t => TableShapes.For(t, project).Tree is not null).ToList();
        if (trees.Count > 0)
            o.Append(TreeGate.CSharp.ReplaceLineEndings("\n"));
        o.Append("/// <summary> Maps the extra routes of every table named in TreeTables, ContentTables, AssetTables, PolymorphicLinks, DefaultRowTables, PartyTables, ManufacturerNumberTables, OrderQuantityTables, RateTables, SoftDeleteTables or EffectiveDatedTables. Generated by API_RowShapes. </summary>\npublic static class RowShapeApi\n{\n    public static void Register(WebApplication app)\n    {\n");
        foreach (var table in trees)
            o.Append($"        TreeGate.Hold(app, \"{ApiRequests.Route(table)}\");\n");
        if (project.UploadUrlColumns.Length > 0)
            o.Append("        UploadedFiles.Map(app);\n");
        foreach (var table in tables)
            o.Append($"        {table.TableName}Shape.Map(app);\n");
        o.Append("    }\n}\n");
        return o.ToString();
    }

    private static string PerTable(TableModel table, ProjectSettings project, string contextType, DatabaseModel database)
    {
        var dialect = database.Dialect;
        var tree = TableShapes.For(table, project).Tree;
        var soft = TableShapes.For(table, project).SoftDelete;
        var effective = TableShapes.For(table, project).Effective;
        var key = table.PrimaryKeyColumns[0];
        string keyType = key.CSharpBase();
        string route = ApiRequests.Route(table);
        string auth = project.ApiAuth ? ".RequireAuthorization()" : "";
        string admin = project.ApiAuth ? ".RequireAuthorization().RequireWriteRoles([AuthNames.AdminRole])" : "";
        var o = new StringBuilder();
        var maps = new StringBuilder();
        var save = new StringBuilder();
        var delete = new StringBuilder();

        string Fill(string text, params (string Token, string Value)[] extra)
        {
            var values = new List<(string Token, string Value)>
            {
                ("§CTX", contextType), ("§T", table.TableName), ("§KT", keyType), ("§K", key.CSharpName()), ("§R", route), ("§AUTH", auth), ("§ADMIN", admin)
            };
            values.AddRange(extra);
            return TemplateText.FillAll(text, [.. values]);
        }

        o.Append(Fill("/// <summary> The row-shape checks and routes of §T (" + string.Join(", ", new[] { tree is null ? null : "TreeTables", TableShapes.For(table, project).Content is null ? null : "ContentTables", TableShapes.For(table, project).Asset is null ? null : "AssetTables", soft is null ? null : "SoftDeleteTables", effective is null ? null : "EffectiveDatedTables", PolymorphicPlan.IsLinkTable(table.TableName, project) || PolymorphicPlan.IsTarget(table.TableName, project) ? "PolymorphicLinks" : null, PartyPlan.IsListed(table.TableName, project) ? "PartyTables" : null, RatePlan.IsListed(table.TableName, project) ? "RateTables" : null, PriceListPlan.IsListed(table.TableName, project) ? "PriceListTables" : null, PaymentPlan.IsListed(table.TableName, project) ? "BankAccountTables, InstallmentTables or PaymentTermsTables" : null }.OfType<string>())
            + "): the table's API calls CheckSaveAsync before it saves a row and CheckDeleteAsync before it deletes one. Generated by API_RowShapes. </summary>\npublic static class §TShape\n{\n"));

        if (tree is not null)
        {
            string parent = tree.Parent.CSharpName(), parentType = tree.Parent.CSharpBase();
            string text = tree.Text is null ? "" : tree.Text.CSharpName();
            string textValue = tree.Text is null ? "r.Id.ToString()" : tree.Text.IsNullable ? "r.Text ?? \"\"" : "r.Text";
            string textSelect = tree.Text is null ? "" : $", Text = x.{text}";
            string[] values = ["§P", parent, "§PT", parentType, "§MAX", tree.MaxDepth.ToString(), "§TEXTSELECT", textSelect, "§TEXTVALUE", textValue,
                "§W_OWN", RowShapeWords.OwnParent, "§W_UNDER", RowShapeWords.UnderItself, "§W_CHILDREN", RowShapeWords.HasChildren, "§W_DEEP", RowShapeWords.TooDeep(tree.MaxDepth)];
            string treeText = Tree.ReplaceLineEndings("\n")
                .Replace("§TREEWALK", TreeCSharp.CheckWalk("RowShapeProblems.Cycle(\"§W_OWN\")", "RowShapeProblems.Cycle(\"§W_UNDER\")", "RowShapeProblems.TooDeep(\"§W_DEEP\")", tree.MaxDepth) + "\n")
                .Replace("§DEPTHFIRST", TreeCSharp.DepthFirst("result.Add(new TreeNode(id, parent, depth, children.Count > 0, text));") + "\n");
            o.Append(Fill(treeText, Pairs(values)));
            save.Append("        if (await CheckTreeAsync(context, row) is { } treeProblem)\n            return treeProblem;\n");
            delete.Append("        if (await CheckChildrenAsync(context, id) is { } childrenProblem)\n            return childrenProblem;\n");
            maps.Append(Fill("        app.MapGet(\"§R/tree\", TreeAsync)§AUTH;\n        app.MapPost(\"§R/{id}/promote-children\", PromoteChildrenAsync)§AUTH;\n"));
        }

        if (soft is not null)
        {
            string flag = soft.Flag.CSharpName();
            string setOn = soft.DeletedOn is null ? "" : $"\n                .SetProperty(x => x.{soft.DeletedOn.CSharpName()}, now)";
            string setBy = soft.DeletedBy is null ? "" : $"\n                .SetProperty(x => x.{soft.DeletedBy.CSharpName()}, by)";
            string clearOn = soft.DeletedOn is null ? "" : $"\n                .SetProperty(x => x.{soft.DeletedOn.CSharpName()}, ({soft.DeletedOn.CSharpBase()}?)null)";
            string clearBy = soft.DeletedBy is null ? "" : $"\n                .SetProperty(x => x.{soft.DeletedBy.CSharpName()}, (string?)null)";
            string order = soft.DeletedOn is null ? ".OrderByDescending(x => x." + key.CSharpName() + ")" : $".OrderByDescending(x => x.{soft.DeletedOn.CSharpName()}).ThenByDescending(x => x.{key.CSharpName()})";
            string byLine = soft.DeletedBy is null ? "" : $"        string? by = caller?.Identity?.Name is {{ }} name ? (name.Length <= {(soft.DeletedBy.CharacterLength > 0 ? soft.DeletedBy.CharacterLength : 1000000)} ? name : name[..{(soft.DeletedBy.CharacterLength > 0 ? soft.DeletedBy.CharacterLength : 1000000)}]) : null;\n";
            // IgnoreQueryFilters drops the tenant filter with the soft-delete one, so a tenant-owned table asks for its tenant again
            var tenant = TableShapes.For(table, project).Tenant;
            string tenantWhere = tenant is null ? "" : $".Where(x => x.{tenant.Column.CSharpName()} == context.CurrentTenantId)";
            string tenantAnd = tenant is null ? "" : $" && x.{tenant.Column.CSharpName()} == context.CurrentTenantId";
            o.Append(Fill(Soft, Pairs("§TENANTWHERE", tenantWhere, "§TENANTAND", tenantAnd, "§FLAG", flag, "§SETON", setOn, "§SETBY", setBy, "§CLEARON", clearOn, "§CLEARBY", clearBy, "§ORDER", order, "§BYLINE", byLine, "§NOWLINE", soft.DeletedOn is null ? "" : "        var now = DateTime.Now;\n", "§W_NOTDELETED", RowShapeWords.NotDeleted)));
            delete.Append("        return await SoftDeleteAsync(context, id, caller);\n");
            maps.Append(Fill("        app.MapGet(\"§R/deleted\", DeletedAsync)§ADMIN;\n        app.MapPost(\"§R/{id}/restore\", RestoreAsync)§ADMIN;\n"));
        }

        var content = TableShapes.For(table, project).Content;
        if (content is not null)
        {
            string published = content.PublishedOn?.CSharpName() ?? "";
            string storedSelect = content.PublishedOn is null ? "" : $", x.{published}";
            string restorePublished = content.PublishedOn is null ? "" : $"        row.{published} = isNew ? null : stored!.{published};\n";
            string stampPublished = content.PublishedOn is null ? "" : $"\n                    .SetProperty(x => x.{published}, x => x.{published} ?? now)";
            string nowLine = content.PublishedOn is null ? "" : $"        var now = {content.PublishedOn.CSharpBase()}.Now;\n";
            string order = content.PublishedOn is null ? ".OrderByDescending(x => x." + key.CSharpName() + ")" : $".OrderByDescending(x => x.{published}).ThenByDescending(x => x.{key.CSharpName()})";
            string anonymous = project.ApiAuth ? ".AllowAnonymous()" : "";
            string publicSelect = content.PublicColumns is null ? "" : $".Select(x => new {{ {string.Join(", ", content.PublicColumns.Select(c => "x." + c.CSharpName()))} }})";
            // the public routes have no caller, so the tenant is the one the request host names; IgnoreQueryFilters drops the soft-delete filter with the tenant one
            string httpParam = "", publicSource = $"context.Set<{table.TableName}>().AsNoTracking()", tenantList = "", tenantSlug = "", httpArg = "";
            if (content.TenantColumn is { } tenantColumn)
            {
                string softAnd = TableShapes.For(table, project).SoftDelete is { } softFlag ? $" && !x.{softFlag.Flag.CSharpName()}" : "";
                httpParam = ", HttpContext http";
                httpArg = ", http";
                publicSource = $"context.Set<{table.TableName}>().IgnoreQueryFilters().AsNoTracking().Where(x => x.{tenantColumn.CSharpName()} == tenant{softAnd})";
                tenantList = "        if (await TenantHost.FindAsync(context, http, http.RequestAborted) is not int tenant)\n            return Results.Ok(Array.Empty<object>());\n";
                tenantSlug = "        if (await TenantHost.FindAsync(context, http, http.RequestAborted) is not int tenant)\n            return Results.NotFound();\n";
            }
            o.Append(ContentRulesWriter.Members(content, contextType));
            o.Append(Fill(Content, Pairs("§HTTPPARAM", httpParam, "§PUBLICSOURCE", publicSource, "§TENANTLIST", tenantList, "§TENANTSLUG", tenantSlug,"§TITLE", content.Title.CSharpName(), "§SLUG", content.Slug.CSharpName(), "§STATUS", content.Status.CSharpName(), "§SLUGMAX", content.SlugLength.ToString(),
                "§PUBLICSELECT", publicSelect, "§STOREDSELECT", storedSelect, "§RESTOREPUBLISHED", restorePublished, "§STAMPPUBLISHED", stampPublished, "§NOWLINE", nowLine, "§ORDER", order,
                "§DRAFT", ContentWords.Draft, "§PUBLISHED", ContentWords.Published, "§ARCHIVED", ContentWords.Archived, "§FALLBACK", ContentWords.FallbackSlug, "§W_TAKEN", ContentWords.SlugTaken)));
            save.Append("        if (await CheckContentAsync(context, row, isNew) is { } contentProblem)\n            return contentProblem;\n");
            string publishRoute = "        app.MapPost(\"§R/{id}/publish\", (§CTX context, §KT id) => SetStatusAsync(context, id, \"" + ContentWords.Published + "\"))§AUTH;\n";
            string unpublishRoute = "        app.MapPost(\"§R/{id}/unpublish\", (§CTX context, §KT id) => SetStatusAsync(context, id, \"" + ContentWords.Draft + "\"))§AUTH;\n";
            string archiveRoute = "        app.MapPost(\"§R/{id}/archive\", (§CTX context, §KT id) => SetStatusAsync(context, id, \"" + ContentWords.Archived + "\"))§AUTH;\n";
            if (content.NeedsApproval)
            {
                // publishing asks for a second person's approval (RowApprovals); leaving the pending state ends the request
                publishRoute = "        app.MapPost(\"§R/{id}/publish\", (§CTX context, System.Security.Claims.ClaimsPrincipal caller, §KT id) => PublishAsync(context, caller, id))§AUTH;\n";
                unpublishRoute = "        app.MapPost(\"§R/{id}/unpublish\", (§CTX context, System.Security.Claims.ClaimsPrincipal caller, §KT id) => LeaveAsync(context, caller, id, \"" + ContentWords.Draft + "\"))§AUTH;\n";
                archiveRoute = "        app.MapPost(\"§R/{id}/archive\", (§CTX context, System.Security.Claims.ClaimsPrincipal caller, §KT id) => LeaveAsync(context, caller, id, \"" + ContentWords.Archived + "\"))§AUTH;\n";
                o.Append(Fill(Approval, ("§STATUS", content.Status.CSharpName()), ("§PUBLISHED", ContentWords.Published)));
            }
            maps.Append(Fill(publishRoute + unpublishRoute + archiveRoute
                + "        app.MapGet(\"§R/public\", (§CTX context" + httpParam + ", int? pageNumber, int? pageSize) => PublicListAsync(context" + httpArg + ", pageNumber, pageSize))" + anonymous + ";\n"
                + "        app.MapGet(\"§R/public/{slug}\", (§CTX context" + httpParam + ", string slug) => PublicBySlugAsync(context" + httpArg + ", slug))" + anonymous + ";\n"));
        }

        var asset = TableShapes.For(table, project).Asset;
        if (asset is not null)
        {
            int Room(ColumnModel c) => c.CharacterLength > 0 ? c.CharacterLength : int.MaxValue;
            string insertSql = AssetInsertSql(table, asset, dialect);
            string urlSet = asset.Url is null ? "" : $"            await context.Set<§T>().Where(x => x.§K == id).ExecuteUpdateAsync(s => s.SetProperty(x => x.{asset.Url.CSharpName()}, AssetKeys.Cut($\"§R/{{id}}/download\", {Room(asset.Url)})), http.RequestAborted);\n";
            o.Append(Fill(Asset, Pairs("§STORAGEKEY", asset.StorageKey.CSharpName(), "§FILENAME", asset.FileName.CSharpName(), "§MIMECOL", asset.MimeType.CSharpName(), "§SIZECOL", asset.Size.CSharpName(),
                "§SIZETYPE", asset.Size.CSharpBase(), "§NAMEMAX", Room(asset.FileName).ToString(), "§MIMEMAX", Room(asset.MimeType).ToString(), "§URLSET", urlSet, "§INSERTSQL", ApiSampleValues.Json(insertSql))));
            save.Append("        if (await CheckAssetSaveAsync(context, row, isNew) is { } assetProblem)\n            return assetProblem;\n");
            delete.Append("        await RememberFileAsync(context, id);\n");
            maps.Append(Fill("        AssetStores.Use(app.Services);\n" + (asset.CreatesRows ? "        app.MapPost(\"§R/upload\", (§CTX context, HttpContext http) => UploadAsync(context, http))§AUTH;\n" : "") + "        app.MapPost(\"§R/{id}/file\", (§CTX context, HttpContext http, §KT id) => AttachFileAsync(context, http, id))§AUTH;\n        app.MapGet(\"§R/{id}/download\", (§CTX context, HttpContext http, §KT id) => DownloadAsync(context, http, id))§AUTH;\n"));
        }

        if (effective is not null)
        {
            string from = effective.From.CSharpName(), to = effective.To.CSharpName(), dateType = effective.From.CSharpBase();
            bool openEnd = effective.To.IsNullable;
            string today = dateType == "DateOnly" ? "DateOnly.FromDateTime(DateTime.Now)" : "DateTime.Today";
            var groupLines = new StringBuilder();
            var currentLines = new StringBuilder();
            var parameters = new StringBuilder();
            var arguments = new StringBuilder();
            var signature = new StringBuilder();
            int i = 0;
            foreach (var g in effective.Groups)
            {
                string name = g.CSharpName(), type = g.CSharpBase() + "?";
                bool fold = EffectiveDatePlan.FoldsCase(g);
                groupLines.Append(fold ? $"        var group{i} = row.{name}?.ToUpper();\n        others = others.Where(x => x.{name}!.ToUpper() == group{i});\n" : $"        var group{i} = row.{name};\n        others = others.Where(x => x.{name} == group{i});\n");
                currentLines.Append(fold ? $"        if (group{i} is {{ }} g{i})\n            rows = rows.Where(x => x.{name}!.ToUpper() == g{i}.ToUpper());\n" : $"        if (group{i} is {{ }} g{i})\n            rows = rows.Where(x => x.{name} == g{i});\n");
                parameters.Append($", [FromQuery(Name = \"{JsonNames.Camel(g.Name)}\")] {type} group{i}");
                signature.Append($", {type} group{i}");
                arguments.Append($", group{i}");
                i++;
            }
            string rangeTest = openEnd ? "to is { } end && end < from" : "to < from";
            string overlapTest = openEnd ? "(to == null || x." + from + " <= to) && (x." + to + " == null || x." + to + " >= from)" : "x." + from + " <= to && x." + to + " >= from";
            string currentTest = openEnd ? $"x.{from} <= day && (x.{to} == null || x.{to} >= day)" : $"x.{from} <= day && x.{to} >= day";
            o.Append(Fill(Effective, Pairs("§FROM", from, "§TO", to, "§DATE", dateType, "§TODAY", today, "§RANGETEST", rangeTest, "§OVERLAPTEST", overlapTest, "§CURRENTTEST", currentTest,
                "§GROUPLINES", groupLines.ToString(), "§CURRENTLINES", currentLines.ToString(), "§SIGNATURE", signature.ToString(), "§ARGUMENTS", arguments.ToString(), "§PARAMETERS", parameters.ToString(),
                "§W_RANGE", RowShapeWords.BackwardsRange, "§W_OVERLAP", RowShapeWords.Overlap)));
            save.Append("        if (await CheckEffectiveAsync(context, row) is { } effectiveProblem)\n            return effectiveProblem;\n");
            maps.Append(Fill("        app.MapGet(\"§R/current\", ([FromServices] §CTX context, [FromQuery(Name = \"on\")] §DATE? day" + parameters + ") => CurrentAsync(context, day" + arguments + "))§AUTH;\n", ("§DATE", dateType)));
        }

        if (TableShapes.For(table, project).DefaultRow is { } defaults)
        {
            string flag = defaults.Flag.CSharpName();
            var groupLines = new StringBuilder();
            var oldLines = new StringBuilder();
            var differs = new List<string>();
            int g = 0;
            foreach (var group in defaults.Groups)
            {
                string name = group.CSharpName();
                groupLines.Append($"        var group{g} = row.{name};\n        others = others.Where(x => x.{name} == group{g});\n");
                oldLines.Append($"            var was{g} = stored.{name};\n            before = before.Where(x => x.{name} == was{g});\n");
                differs.Add($"stored.{name} != row.{name}");
                g++;
            }
            o.Append(Fill(DefaultRow, Pairs("§FLAG", flag, "§GROUPLINES", groupLines.ToString(), "§OLDLINES", oldLines.ToString(), "§GROUPDIFF", string.Join(" || ", differs),
                "§MOVED_TYPE", DefaultRowScreens.MovedType, "§MOVED_TITLE", DefaultRowScreens.MovedTitle, "§LEAVES_TEXT", DefaultRowScreens.LeavesGroupText, "§TAKEN_TEXT", DefaultRowScreens.GroupTakenText,
                "§MANY_TYPE", DefaultRowScreens.ManyType, "§MANY_TITLE", DefaultRowScreens.ManyTitle, "§MANY_TEXT", DefaultRowScreens.ManyText)));
            save.Append("        if (await CheckDefaultAsync(context, row) is { } defaultProblem)\n            return defaultProblem;\n");
            delete.Insert(0, "        if (await CheckDefaultDeleteAsync(context, id) is { } defaultDeleteProblem)\n            return defaultDeleteProblem;\n");
            maps.Append(Fill("        app.MapPost(\"§R/{id}/make-default\", (§CTX context, §KT id) => MakeDefaultAsync(context, id))§AUTH;\n"));
        }

        if (TableShapes.For(table, project).SortedRow is { } sorted)
        {
            string sortName = sorted.Sort.CSharpName();
            var sortGroupLines = new StringBuilder();
            var queryLines = new StringBuilder();
            int sg = 0;
            foreach (var group in sorted.Groups)
            {
                string name = group.CSharpName();
                sortGroupLines.Append($"        var group{sg} = row.{name};\n        siblings = siblings.Where(x => x.{name} == group{sg});\n");
                queryLines.Append($"        if ({group.CSharpBase()}.TryParse(request.Query[\"{JsonNames.Camel(name)}\"], out var group{sg}))\n            siblings = siblings.Where(x => x.{name} == group{sg});\n");
                sg++;
            }
            o.Append(Fill(SortedRow, Pairs("§SORT", sortName, "§SORTTYPE", sorted.Sort.CSharpBase(), "§GROUPLINES", sortGroupLines.ToString(), "§QUERYLINES", queryLines.ToString())));
            save.Append("        if (await CheckSortedAsync(context, row) is { } sortedProblem)\n            return sortedProblem;\n");
            maps.Append(Fill("        app.MapGet(\"§R/next-sort-order\", (§CTX context, HttpRequest request) => NextSortAsync(context, request))§AUTH;\n"));
        }

        if (SnapshotPlan.For(table, project, database) is { } snapshot)
        {
            var newLines = new StringBuilder();
            var storedLines = new StringBuilder();
            int p = 0;
            foreach (var parent in snapshot.Copies.GroupBy(c => c.Link.Name, StringComparer.OrdinalIgnoreCase))
            {
                var first = parent.First();
                string linkName = first.Link.CSharpName(), parentTable = first.Parent.TableName, parentKey = first.ParentKey.CSharpName();
                string select = string.Join(", ", parent.Select(c => $"{c.Source.CSharpName()} = x.{c.Source.CSharpName()}"));
                string assigns = string.Concat(parent.Select(c => $"                row.{c.Target.CSharpName()} = parent{p}.{c.Source.CSharpName()};\n"));
                string guardStart = first.Link.IsNullable ? $"            if (row.{linkName} is {{ }} link{p})\n            {{\n" : "            {\n";
                string equals = first.Link.IsNullable ? $"link{p}" : $"row.{linkName}";
                newLines.Append($"{guardStart}                var parent{p} = await context.Set<{parentTable}>().Where(x => x.{parentKey} == {equals}).Select(x => new {{ {select} }}).FirstOrDefaultAsync();\n                if (parent{p} is null)\n                    return RowShapeProblems.SnapshotParent(\"{RowShapeWords.SnapshotParentMissing(parentTable)}\");\n{assigns}            }}\n");
                p++;
            }
            string storedSelect = string.Join(", ", snapshot.Copies.Select(c => $"{c.Target.CSharpName()} = x.{c.Target.CSharpName()}"));
            foreach (var c in snapshot.Copies)
                storedLines.Append($"                row.{c.Target.CSharpName()} = stored.{c.Target.CSharpName()};\n");
            string totalLine = snapshot.Total is null ? "" : $"        row.{snapshot.Total.Target.CSharpName()} = ({snapshot.Total.Target.CSharpBase()})(row.{snapshot.Total.FactorA.CSharpName()} * row.{snapshot.Total.FactorB.CSharpName()});\n";
            o.Append(Fill(SnapshotCheck, Pairs("§NEWLINES", newLines.ToString(), "§STOREDSELECT", storedSelect, "§STOREDLINES", storedLines.ToString(), "§TOTALLINE", totalLine)));
            save.Append("        if (await CheckSnapshotAsync(context, row, isNew) is { } snapshotProblem)\n            return snapshotProblem;\n");
        }

        if (PolymorphicPlan.LinkOf(table, project, database) is { } link)
        {
            var cases = new StringBuilder();
            foreach (var target in link.Targets)
                cases.Append($"            case \"{target.Table.TableName.ToLowerInvariant()}\":\n                row.{link.TypeColumn.CSharpName()} = \"{target.Table.TableName}\";\n                found = await context.Set<{target.Table.TableName}>().AnyAsync(x => x.{target.Key.CSharpName()} == row.{link.IdColumn.CSharpName()});\n                break;\n");
            o.Append(Fill(LinkCheck, Pairs("§TYPE", link.TypeColumn.CSharpName(), "§CASES", cases.ToString(), "§TYPELIST", ApiSampleValues.Json(LinkWords.UnknownType(link.Targets.Select(t => t.Table.TableName))))));
            save.Append("        if (await CheckLinkAsync(context, row) is { } linkProblem)\n            return linkProblem;\n");
        }

        if (PolymorphicPlan.TargetOf(table, project, database) is { } linked)
        {
            var uses = new StringBuilder();
            var removals = new StringBuilder();
            foreach (var use in linked.Links)
            {
                string where = $"x => x.{use.TypeColumn.CSharpName()} == \"{table.TableName}\" && x.{use.IdColumn.CSharpName()} == id";
                if (use.RemoveWithTarget)
                    removals.Append($"        await context.Set<{use.Table.TableName}>().Where({where}).ExecuteDeleteAsync();\n");
                else
                    uses.Append($"        if (await context.Set<{use.Table.TableName}>().AnyAsync({where}))\n            return LinkProblems.InUse(\"{use.Table.TableName}\");\n");
            }
            if (uses.Length > 0)
            {
                o.Append(Fill("    /// <summary> A row that links still name is not deleted (409). </summary>\n    public static async Task<IResult?> CheckLinksAsync(§CTX context, §KT id)\n    {\n") + uses + "        return null;\n    }\n\n");
                delete.Insert(0, "        if (await CheckLinksAsync(context, id) is { } linkedProblem)\n            return linkedProblem;\n");
            }
            if (removals.Length > 0 && TableShapes.For(table, project).Asset is null)
                o.Append(Fill("    /// <summary> Once the row is gone, the links that named it are removed. </summary>\n    public static async Task AfterDeleteAsync(§CTX context, §KT id)\n    {\n") + removals + "    }\n\n");
        }

        if (PartyPlan.IdentifiersOf(table, project, database) is { } identifiers)
        {
            o.Append(Fill(PartyIdentifierCheck, Pairs("§SCHEME", identifiers.Scheme.CSharpName(), "§VALUE", identifiers.Value.CSharpName(), "§W_TAKEN", PartyWords.IdentifierTaken)));
            save.Append("        if (await CheckIdentifierAsync(context, row) is { } identifierProblem)\n            return identifierProblem;\n");
            if (project.EditableChildren.Length > 0)
                o.Append(Fill(PartyIdentifierRowsCheck, Pairs("§SCHEME", identifiers.Scheme.CSharpName(), "§VALUE", identifiers.Value.CSharpName(), "§LINK", identifiers.Link.CSharpName(),
                    "§PKT", identifiers.PartyKey.CSharpBase(), "§W_TAKEN", PartyWords.IdentifierTaken)));
        }

        if (PartyPlan.PartyOf(table, project, database) is { } party)
        {
            o.Append(Fill(PartyFind, Pairs("§IT", party.Identifiers.TableName, "§LINK", party.Link.CSharpName(), "§SCHEME", party.Scheme.CSharpName(), "§VALUE", party.Value.CSharpName(),
                "§LIMIT", PartyWords.FindLimit.ToString(), "§W_VALUE", PartyWords.ValueNeeded)));
            maps.Append(Fill("        app.MapGet(\"§R/by-identifier\", ([FromServices] §CTX context, [FromQuery] string? value, [FromQuery] string? scheme) => ByIdentifierAsync(context, value, scheme))§AUTH;\n"));
        }

        if (ManufacturerNumberPlan.For(table, project, database) is { } makerNumber)
        {
            o.Append(ManufacturerNumberWriter.Code(makerNumber, contextType, route));
            save.Append(ManufacturerNumberWriter.SaveLines);
            maps.Append(Fill(ManufacturerNumberWriter.MapLines));
        }

        if (Units.UnitPlan.ForLine(table, project, database) is { } unitLine)
            save.Append(Units.UnitWriter.LineSaveLines(unitLine));

        if (OrderQuantityPlan.For(table, project, database) is { } orderLine)
        {
            o.Append(OrderQuantityWriter.Code(orderLine, contextType, Units.UnitPlan.ForLine(table, project, database)));
            save.Append(OrderQuantityWriter.SaveLines);
            maps.Append(Fill(OrderQuantityWriter.MapLine(orderLine, contextType)));
            // a parent that edits these lines in its own form checks them too: one method for each key the lines can be saved under
            if (project.EditableChildren.Any(entry => entry[(entry.IndexOf('.') + 1)..].Trim().EqualsIgnoreCase(table.TableName)))
                foreach (var foreign in table.ForeignKeys.Where(f => f.ReferencingColumns.Count == 1))
                    if (table.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(foreign.ReferencingColumns[0])) is { } parentLink)
                        o.Append(OrderQuantityWriter.RowsCheck(orderLine, contextType, parentLink.CSharpBase(), parentLink, Units.UnitPlan.ForLine(table, project, database)));
        }

        if (RatePlan.For(table, project) is { } rate)
        {
            string dayType = rate.Day.CSharpBase();
            bool dateTime = dayType != "DateOnly";
            o.Append(Fill(RateCheck, Pairs("§FROM", rate.From.CSharpName(), "§TO", rate.To.CSharpName(), "§RATE", rate.Rate.CSharpName(), "§DAY", rate.Day.CSharpName(), "§DATE", dayType,
                "§TODAY", dateTime ? "DateTime.Today" : "DateOnly.FromDateTime(DateTime.Now)",
                "§SAMEDAY", dateTime ? "x.§DAY.Date == day.Date".Replace("§DAY", rate.Day.CSharpName()) : "x." + rate.Day.CSharpName() + " == day",
                "§ONORBEFORE", dateTime ? "x." + rate.Day.CSharpName() + " < end" : "x." + rate.Day.CSharpName() + " <= day",
                "§ENDLINE", dateTime ? "        var end = day.Date.AddDays(1);\n" : "",
                "§INVERSE", project.RateInverse && RatePlan.InvertibleRate(rate.Rate) ? TemplateText.Fill(RateInverseText, ("§ONORBEFORE", dateTime ? "x." + rate.Day.CSharpName() + " < end" : "x." + rate.Day.CSharpName() + " <= day")) : "", "§ONEOF", RatePlan.One(rate.Rate),
                "§INVERTED", project.RateInverse && RatePlan.InvertibleRate(rate.Rate) ? "        if (inverted)\n            response.Headers[\"" + RateWords.InvertedHeader + "\"] = \"true\";\n" : "",
                "§W_NEEDS", RateWords.NeedsCurrencies, "§W_SAME", RateWords.SameCurrency, "§W_POSITIVE", RateWords.NotPositive, "§W_TAKEN", RateWords.Taken, "§W_PAIR", RateWords.NeedsPair)));
            save.Append("        if (await CheckRateAsync(context, row) is { } rateProblem)\n            return rateProblem;\n");
            maps.Append(Fill("        app.MapGet(\"§R/rate\", (HttpContext http, [FromServices] §CTX context, [FromQuery(Name = \"from\")] string? source, [FromQuery(Name = \"to\")] string? target, [FromQuery(Name = \"on\")] " + dayType + "? day) => RateOnAsync(http.Response, context, source, target, day))§AUTH;\n"));
        }

        if (PriceListPlan.For(table, project, database) is { } priceList)
        {
            var priceAccess = PriceAccessPlan.For(database, project);
            o.Append(PriceListWriter.Code(priceList, contextType, priceAccess));
            save.Append(PriceListWriter.SaveLines);
            maps.Append(Fill(PriceListWriter.MapLine(priceList, priceAccess)));
        }

        if (PaymentPlan.BankFor(table, project, database) is { } bankAccount)
        {
            o.Append(PaymentWriter.AccountCode(bankAccount, contextType));
            save.Append(PaymentWriter.AccountSaveLines);
        }

        if (PaymentPlan.InstallmentFor(table, project, database) is { } installment)
        {
            o.Append(PaymentWriter.InstallmentCode(installment, contextType));
            save.Append(PaymentWriter.InstallmentSaveLines);
            maps.Append(Fill(PaymentWriter.InstallmentMapLine(installment)));
        }

        if (PaymentPlan.DueFor(table, project, database) is { } dueDate)
        {
            o.Append(PaymentWriter.DueCode(dueDate, contextType));
            save.Append(PaymentWriter.DueSaveLines);
            maps.Append(Fill(PaymentWriter.DueMapLine(dueDate)));
        }

        if (LedgerPlan.For(table, project, database) is { } ledger)
        {
            o.Append(LedgerWriter.Code(ledger, contextType, TableShapes.For(table, project).Log?.Timestamp));
            maps.Append(Fill(LedgerWriter.RecordMapLine(ledger)));
            maps.Append(Fill(LedgerWriter.PaidMapLine(ledger)));
        }

        if (StockPlan.ForLedger(table, project, database) is { } stockLedger)
        {
            o.Append(StockWriter.Code(stockLedger, contextType, project.StockHoldMinutes, project.StockSweepMinutes));
            maps.Append(Fill(StockWriter.MapLines(stockLedger, project.StockSweepMinutes > 0)));
        }

        if (Shipping.ShipmentPlan.ForShipment(table, project, database) is { } shipping)
        {
            o.Append(Shipping.ShipmentWriter.Code(shipping, contextType));
            maps.Append(Fill(Shipping.ShipmentWriter.MapLines(shipping)));
        }

        if (Quoting.QuotePlan.ForQuote(table, project, database) is { } quote)
        {
            o.Append(Quoting.QuoteWriter.Code(quote, contextType));
            maps.Append(Fill(Quoting.QuoteWriter.MapLines(quote)));
        }

        if (Quoting.QuotePlan.ForRequest(table, project, database) is { } request)
        {
            o.Append(Quoting.QuoteWriter.CompareCode(request.Quote, contextType));
            maps.Append(Fill(Quoting.QuoteWriter.CompareMapLine(request.Quote)));
        }

        if (Packing.PackingPlan.ForUnit(table, project, database) is { } packingUnit)
        {
            o.Append(Packing.PackingWriter.UnitCode(packingUnit, contextType));
            save.Append(Packing.PackingWriter.UnitSaveLines);
            maps.Append(Fill(Packing.PackingWriter.MapLines(packingUnit, contextType)));
        }

        if (Traceability.TracePlan.ForLot(table, project, database) is { } traceLot)
        {
            o.Append(Traceability.TraceWriter.LotCode(traceLot, contextType));
            maps.Append(Fill(Traceability.TraceWriter.LotMapLines(traceLot, contextType)));
        }

        if (Traceability.ClassifyPlan.ForCategory(table, project, database) is { } classified)
        {
            o.Append(Traceability.ClassifyWriter.Code(classified, contextType));
            maps.Append(Fill(Traceability.ClassifyWriter.MapLines(classified, contextType)));
        }

        if (Units.UnitPlan.For(table, project, database) is { } unitShape)
        {
            o.Append(Units.UnitWriter.Code(unitShape, contextType));
            maps.Append(Fill(Units.UnitWriter.MapLines(unitShape, contextType)));
        }

        if (Traceability.TracePlan.ForIdentifier(table, project, database) is { } traceIdentifier)
        {
            o.Append(Traceability.TraceWriter.IdentifierCode(traceIdentifier, contextType));
            maps.Append(Fill(Traceability.TraceWriter.IdentifierMapLines(contextType)));
        }

        if (Packing.PackingPlan.ForItem(table, project, database) is { } packingItem)
        {
            o.Append(Packing.PackingWriter.ItemCode(packingItem, contextType));
            save.Append(Packing.PackingWriter.ItemSaveLines);
        }

        if (Packing.PackingPlan.ForContent(table, project, database) is { } packingContent)
        {
            o.Append(Packing.PackingWriter.ContentCode(packingContent, contextType));
            save.Append(Packing.PackingWriter.ContentSaveLines);
        }

        if (CatalogPlan.ForProduct(table, project, database) is { } catalog)
        {
            o.Append(CatalogWriter.Code(catalog, contextType));
            maps.Append(Fill(CatalogWriter.MapLines(catalog)));
        }

        if (Suggest.SuggestPlan.For(table, project, database) is { } suggest)
        {
            o.Append(Suggest.SuggestWriter.Code(suggest, contextType));
            maps.Append(Fill(Suggest.SuggestWriter.MapLines()));
        }

        if (StockPlan.ForLevel(table, project, database) is { } stockLevel)
        {
            o.Append(StockWriter.LevelCode(stockLevel, contextType));
            save.Append(StockWriter.LevelSaveLines);
            delete.Append(StockWriter.LevelDeleteLines);
        }

        if (RateDocumentPlan.For(table, project, database) is { } document)
        {
            var rates = document.Rates;
            string rateType = rates.Day.CSharpBase();
            bool rateDateTime = rateType != "DateOnly";
            string documentDay = document.Day?.CSharpBase() ?? "";
            string toRateDay = document.Day is null ? (rateDateTime ? "DateTime.Today" : "DateOnly.FromDateTime(DateTime.Now)")
                : documentDay == rateType ? "day" : rateDateTime ? "day.ToDateTime(TimeOnly.MinValue)" : "DateOnly.FromDateTime(day)";
            string today = documentDay == "DateOnly" ? "DateOnly.FromDateTime(DateTime.Now)" : "DateTime.Today";
            string dayName = document.Day?.CSharpName() ?? "";
            o.Append(Fill(RateDocumentCheck, Pairs("§CUR", document.Currency.CSharpName(), "§RATE", document.Rate.CSharpName(), "§AMT", document.Amount.CSharpName(), "§BASEAMT", document.BaseAmount.CSharpName(),
                "§RATECLASS", rates.Table.TableName + "Shape", "§FOUNDRATE", rates.Rate.CSharpName(), "§RT", document.Rate.CSharpBase(), "§BT", document.BaseAmount.CSharpBase(),
                "§BASE", document.BaseCurrency, "§SCALE", (document.BaseAmount.Scale ?? RateDocumentPlan.DefaultScale).ToString(), "§ONEDOC", document.Rate.CSharpBase() switch { "decimal" => "1m", "double" => "1.0", "float" => "1f", _ => "1" },
                "§DAYVALUE", document.Day is null ? today : "row." + dayName, "§RATEDAY", toRateDay,
                "§DAYSELECT", document.Day is null ? "" : ", x." + dayName,
                "§SAMEDAYSTORED", document.Day is null ? "" : documentDay == "DateOnly" ? " && stored." + dayName + " == row." + dayName : " && stored." + dayName + ".Date == row." + dayName + ".Date",
                "§W_DOCNEEDS", RateWords.DocumentNeedsCurrency)));
            save.Append("        if (await ConvertCurrencyAsync(context, row, isNew) is { } conversionProblem)\n            return conversionProblem;\n");
        }

        string taxSave = "";   // written after the allowance check when the table has both: the tax is worked out on the amount the allowance check sets
        if (TaxLinePlan.For(table, project, database) is { } taxLine)
        {
            o.Append(TaxLineWriter.Check(taxLine, contextType, table.TableName));
            o.Append(TaxLineWriter.Subtotals(taxLine, contextType, table.TableName));
            if (taxLine.Document is not null)
                maps.Append(Fill("        app.MapGet(\"§R/tax-subtotals\", ([FromServices] §CTX context, [FromQuery(Name = \"document\")] " + taxLine.Document.CSharpBase() + "? document) => TaxSubtotalsAsync(context, document))§AUTH;\n"));
            taxSave = "        if (await CheckTaxAsync(context, row, isNew) is { } taxProblem)\n            return taxProblem;\n";
        }

        if (AllowanceChargePlan.For(table, project) is { } allowance)
        {
            o.Append(AllowanceChargeWriter.Check(allowance, table.TableName));
            var allowanceOwner = TableShapes.For(table, project).Owner;   // OwnedTables: the totals count only the rows of the owners the caller may see
            var allowanceLink = allowanceOwner is null ? TableShapes.For(table, project).OwnerThrough : null;
            var allowanceParent = allowanceLink is not null && database.Tables.FirstOrDefault(p => p.TableName.EqualsIgnoreCase(allowanceLink.ParentTable)) is { } parentTable
                && parentTable.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(allowanceLink.ParentKey)) is { } parentKey && parentTable.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(allowanceLink.ParentOwner)) is { } parentOwner
                && table.Columns.FirstOrDefault(c => c.Name.EqualsIgnoreCase(allowanceLink.ForeignKey)) is { } foreign
                ? new OwnerParent(parentTable.TableName, parentKey.CSharpName().TrimStart('@'), parentOwner.CSharpName().TrimStart('@'), foreign.CSharpName().TrimStart('@')) : null;
            bool allowanceScoped = allowanceOwner is not null || allowanceParent is not null;
            o.Append(AllowanceChargeWriter.Totals(allowance, contextType, table.TableName, allowanceOwner, allowanceParent));
            if (allowance.Document is not null)
                maps.Append(Fill("        app.MapGet(\"§R/" + AllowanceChargeWords.TotalsRoute + "\", ([FromServices] §CTX context" + (allowanceScoped ? ", HttpContext http" : "") + ", [FromQuery(Name = \"document\")] " + allowance.Document.CSharpBase() + "? document" + (allowance.Line is null ? "" : ", [FromQuery(Name = \"line\")] " + allowance.Line.CSharpBase() + "? line") + ") => AllowanceChargeTotalsAsync(context, " + (allowanceScoped ? "http, " : "") + "document" + (allowance.Line is null ? "" : ", line") + "))§AUTH;\n"));
            save.Append("        if (CheckAllowanceCharge(row) is { } allowanceProblem)\n            return allowanceProblem;\n");
        }
        save.Append(taxSave);

        if (DocumentTotalsPlan.For(table, project, database) is { } documentTotals)
        {
            var totalsOwner = TableShapes.For(table, project).Owner;   // OwnedTables: the check lists only the headers of the owners the caller may see
            o.Append(DocumentTotalsWriter.Check(documentTotals, contextType, totalsOwner));
            maps.Append(Fill("        app.MapGet(\"§R/" + DocumentTotalsWords.CheckRoute + "\", ([FromServices] §CTX context" + (totalsOwner is null ? "" : ", HttpContext http") + ", [FromQuery(Name = \"id\")] " + documentTotals.Key.CSharpBase() + "? id) => DocumentTotalsCheckAsync(context" + (totalsOwner is null ? "" : ", http") + ", id))§AUTH;\n"));
        }

        if (save.Length > 0)
            o.Append(Fill("    /// <summary> Runs before a create or update saves <paramref name=\"row\"/>; a result refuses the save. </summary>\n    public static async Task<IResult?> CheckSaveAsync(§CTX context, §T row, bool isNew)\n    {\n") + save + "        return null;\n    }\n\n");
        if (delete.Length > 0)
        {
            bool endsInReturn = delete.ToString().Contains("return await SoftDeleteAsync");
            o.Append(Fill("    /// <summary> Runs before a delete; a result answers the request instead (a refusal, or the soft delete itself). </summary>\n    public static async Task<IResult?> CheckDeleteAsync(§CTX context, §KT id, System.Security.Claims.ClaimsPrincipal? caller)\n    {\n") + delete + (endsInReturn ? "" : "        return null;\n") + "    }\n\n");
        }
        o.Append("    public static void Map(WebApplication app)\n    {\n" + maps + "    }\n}\n\n");
        return o.ToString();
    }

    private static (string, string)[] Pairs(params string[] values)
    {
        var pairs = new (string, string)[values.Length / 2];
        for (int i = 0; i < pairs.Length; i++)
            pairs[i] = (values[i * 2], values[i * 2 + 1]);
        return pairs;
    }

    private const string Shared = """
public static class RowShapeProblems
{
    public static IResult Problem(int status, string type, string title, string detail) => Results.Problem(statusCode: status, type: type, title: title, detail: detail);

    public static IResult Cycle(string detail) => Problem(400, "§TREE_CYCLE", "Not a valid parent", detail);
    public static IResult TooDeep(string detail) => Problem(400, "§TREE_DEEP", "Too deep", detail);
    public static IResult HasChildren(string detail) => Problem(409, "§TREE_CHILDREN", "Has child rows", detail);
    public static IResult BadRange(string detail) => Problem(400, "§EFF_RANGE", "Not a valid period", detail);
    public static IResult Overlap(string detail) => Problem(409, "§EFF_OVERLAP", "Overlapping period", detail);
    public static IResult NotDeleted(string detail) => Problem(409, "§NOT_DELETED", "Not deleted", detail);
    public static IResult SnapshotParent(string detail) => Problem(400, "§SNAP_PARENT", "§SNAP_TITLE", detail);
    public static IResult SlugTaken(string detail) => Problem(409, "§SLUG_TAKEN", "Slug taken", detail);
    public static IResult IdentifierTaken(string detail) => Problem(409, "§ID_TAKEN", "§ID_TITLE", detail);
    public static IResult RateInvalid(string detail) => Problem(400, "§RATE_INVALID", "§RATE_INVALID_TITLE", detail);
    public static IResult RateTaken(string detail) => Problem(409, "§RATE_TAKEN", "§RATE_TAKEN_TITLE", detail);
    public static IResult RateNeeded(string detail) => Problem(400, "§RATE_NEEDED", "§RATE_NEEDED_TITLE", detail);
    public static IResult RateMissing(string detail) => Problem(404, "§RATE_MISSING", "§RATE_MISSING_TITLE", detail);
    public static IResult PriceInvalid(string detail) => Problem(400, "§PRICE_INVALID", "§PRICE_INVALID_TITLE", detail);
    public static IResult PriceTaken(string detail) => Problem(409, "§PRICE_TAKEN", "§PRICE_TAKEN_TITLE", detail);
    public static IResult PriceMissing(string detail) => Problem(404, "§PRICE_MISSING", "§PRICE_MISSING_TITLE", detail);
    public static IResult PaymentInvalid(string detail) => Problem(400, "§PAY_INVALID", "§PAY_INVALID_TITLE", detail);
    public static IResult InstallmentOverTotal(string detail) => Problem(400, "§PAY_OVER", "§PAY_OVER_TITLE", detail);
    public static IResult LedgerDuplicate(string detail) => Problem(409, "§LEDGER_DUP", "§LEDGER_DUP_TITLE", detail);
    public static IResult CaptureOverTotal(string detail) => Problem(400, "§CAPTURE_OVER", "§CAPTURE_OVER_TITLE", detail);
    public static IResult RefundOverPaid(string detail) => Problem(400, "§REFUND_OVER", "§REFUND_OVER_TITLE", detail);
    public static IResult TaxUnknown(string detail) => Problem(400, "§TAX_UNKNOWN", "§TAX_UNKNOWN_TITLE", detail);
    public static IResult TaxNotInForce(string detail) => Problem(400, "§TAX_NOTINFORCE", "§TAX_NOTINFORCE_TITLE", detail);
    public static IResult AllowanceInvalid(string detail) => Problem(400, "§ALLOWANCE", "§ALLOWANCE_TITLE", detail);
}

/// <summary> One row of a tree answer, depth first: level 1 is a root. </summary>
public sealed record TreeNode(long Id, long? ParentId, int Depth, bool HasChildren, string Text);

""";

    private const string LinkShared = """
public static class LinkProblems
{
    public static IResult UnknownType(string detail) => RowShapeProblems.Problem(400, "§UNKNOWN_TYPE", "Unknown record type", detail);
    public static IResult TargetMissing(string type) => RowShapeProblems.Problem(400, "§MISSING_TYPE", "No such record", $"There is no {type} with that id.");
    public static IResult InUse(string linkTable) => RowShapeProblems.Problem(409, "§INUSE_TYPE", "Still linked", $"It still has rows in {linkTable}: remove them first.");
}


""";

    private const string LinkCheck = """
    /// <summary> The record type must name one of the listed tables (it is written in the table's own spelling) and the id must be a row of it. </summary>
    public static async Task<IResult?> CheckLinkAsync(§CTX context, §T row)
    {
        bool found;
        switch ((row.§TYPE ?? "").Trim().ToLowerInvariant())
        {
§CASES            default:
                return LinkProblems.UnknownType(§TYPELIST);
        }
        return found ? null : LinkProblems.TargetMissing(row.§TYPE!);
    }


""";

    private const string Tree = """
    public const int MaxDepth = §MAX;

    /// <summary> A parent that is the row itself or one of its descendants would make a cycle, and a level past MaxDepth (0: no limit) is too deep. </summary>
    public static async Task<IResult?> CheckTreeAsync(§CTX context, §T row)
    {
§TREEWALK    }

    /// <summary> A row with children is not deleted: they would be orphaned or refused by the foreign key. </summary>
    public static async Task<IResult?> CheckChildrenAsync(§CTX context, §KT id) =>
        await context.Set<§T>().AsNoTracking().AnyAsync(x => x.§P == id) ? RowShapeProblems.HasChildren("§W_CHILDREN") : null;

    /// <summary> The children of the row become children of the row's own parent (roots when it is a root); the row stays. </summary>
    public static async Task<IResult> PromoteChildrenAsync(§CTX context, §KT id)
    {
        var found = await context.Set<§T>().AsNoTracking().Where(x => x.§K == id).Select(x => new { x.§P }).ToListAsync();
        if (found.Count == 0)
            return Results.NotFound();
        var parent = found[0].§P;
        int moved = await context.Set<§T>().Where(x => x.§P == id).ExecuteUpdateAsync(s => s.SetProperty(x => x.§P, parent));
        return Results.Ok(new { moved });
    }

    /// <summary> Every row depth first (children after their parent, by name), with its level. Only a row with no parent is a root: a row whose parent is hidden (soft deleted) is left out with the rest of that branch. </summary>
    public static async Task<IResult> TreeAsync(§CTX context)
    {
        var result = new List<TreeNode>();
§DEPTHFIRST        return Results.Ok(result);
    }


""";

    private const string Soft = """
    /// <summary> The delete route sets the flag (and the stamps) instead of removing the row; the context hides a flagged row from every read, so a second delete answers 404. </summary>
    public static async Task<IResult?> SoftDeleteAsync(§CTX context, §KT id, System.Security.Claims.ClaimsPrincipal? caller)
    {
§NOWLINE§BYLINE        int changed = await context.Set<§T>().Where(x => x.§K == id)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.§FLAG, true)§SETON§SETBY);
        return changed == 0 ? Results.NotFound() : Results.Ok();
    }

    /// <summary> The rows that were soft deleted, the last deleted first. </summary>
    public static async Task<IResult> DeletedAsync(§CTX context) =>
        Results.Ok(await context.Set<§T>().IgnoreQueryFilters().AsNoTracking().Where(x => x.§FLAG)§TENANTWHERE§ORDER.Take(500).ToListAsync());

    /// <summary> A deleted row comes back; 404 when there is no such row, 409 when it is not deleted. </summary>
    public static async Task<IResult> RestoreAsync(§CTX context, §KT id)
    {
        int changed = await context.Set<§T>().IgnoreQueryFilters().Where(x => x.§K == id && x.§FLAG§TENANTAND)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.§FLAG, false)§CLEARON§CLEARBY);
        if (changed == 0)
            return await context.Set<§T>().IgnoreQueryFilters().AnyAsync(x => x.§K == id§TENANTAND) ? RowShapeProblems.NotDeleted("§W_NOTDELETED") : Results.NotFound();
        return Results.Ok(await context.Set<§T>().AsNoTracking().FirstAsync(x => x.§K == id));
    }


""";

    private const string Content = """
    /// <summary> Runs the content rules (the slug and the status, ContentRulesWriter); a slug the caller named that is taken is a 409. </summary>
    public static async Task<IResult?> CheckContentAsync(§CTX context, §T row, bool isNew) =>
        await PrepareAsync(context, row, isNew) is { } taken ? RowShapeProblems.SlugTaken(taken) : null;

    /// <summary> Publish (the first time also stamps the published-on time), unpublish (back to a draft) and archive; the row comes back, 404 when there is none. Doing it again changes nothing. </summary>
    public static async Task<IResult> SetStatusAsync(§CTX context, §KT id, string status)
    {
§NOWLINE        int changed = await context.Set<§T>().Where(x => x.§K == id)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.§STATUS, status)§STAMPPUBLISHED);
        return changed == 0 ? Results.NotFound() : Results.Ok(await context.Set<§T>().AsNoTracking().FirstAsync(x => x.§K == id));
    }

    /// <summary> The published rows, the newest first, a page at a time (pageSize at most 100), for a reader who is not signed in. </summary>
    public static async Task<IResult> PublicListAsync(§CTX context§HTTPPARAM, int? pageNumber, int? pageSize)
    {
§TENANTLIST        int size = Math.Clamp(pageSize ?? 20, 1, 100);
        int skip = (Math.Max(pageNumber ?? 1, 1) - 1) * size;
        return Results.Ok(await §PUBLICSOURCE.Where(x => x.§STATUS == "§PUBLISHED")§ORDER.Skip(skip).Take(size)§PUBLICSELECT.ToListAsync());
    }

    /// <summary> One published row by its slug; a draft or an archived row is a 404, as if it were not there. </summary>
    public static async Task<IResult> PublicBySlugAsync(§CTX context§HTTPPARAM, string slug)
    {
§TENANTSLUG        return await §PUBLICSOURCE.Where(x => x.§SLUG == slug && x.§STATUS == "§PUBLISHED")§PUBLICSELECT.FirstOrDefaultAsync() is { } row ? Results.Ok(row) : Results.NotFound();
    }


""";

    /// <summary> The store, the key rules, the limits and the problems that every asset table shares, written once. </summary>
    /// <summary> An INSERT of the four columns the upload knows, with <c>{0}</c> to <c>{3}</c> for the key, name, type and size: the database fills the others with their defaults (an entity would send the CLR default of
    /// each) and the new key comes back as a column named Value. </summary>
    internal static string AssetInsertSql(TableModel table, AssetShape asset, SqlDialect dialect)
    {
        var di = DialectInfo.For(dialect);
        string columns = string.Join(", ", new[] { asset.StorageKey, asset.FileName, asset.MimeType, asset.Size }.Select(c => di.Quote(c.DbName)));
        string target = di.QuoteTable(table.SchemaName, table.DbTableName);
        string key = di.Quote(asset.Key.DbName), alias = di.Quote("Value");
        const string values = "{0}, {1}, {2}, {3}";
        return dialect switch
        {
            SqlDialect.SqlServer => $"INSERT INTO {target} ({columns}) OUTPUT INSERTED.{key} AS {alias} VALUES ({values})",
            SqlDialect.MySql => $"INSERT INTO {target} ({columns}) VALUES ({values}); SELECT LAST_INSERT_ID() AS {alias}",
            _ => $"INSERT INTO {target} ({columns}) VALUES ({values}) RETURNING {key} AS {alias}"
        };
    }

    private static string AssetShared(ProjectSettings project) =>
        AssetCommonCode(project) + TemplateText.FillAll(AssetProblemText,
            ("§NOFILE_TYPE", AssetWords.NoFileType), ("§NOFILE", AssetWords.NoFile), ("§TOOLARGE_TYPE", AssetWords.TooLargeType), ("§TOOLARGE", AssetWords.TooLarge(project.AssetMaxBytes)),
            ("§NOTALLOWED_TYPE", AssetWords.TypeNotAllowedType), ("§NOTALLOWED", AssetWords.TypeNotAllowed(AssetPlan.AllowedTypes(project))), ("§MISSING_TYPE", AssetWords.FileMissingType), ("§MISSING", AssetWords.FileMissing));

    /// <summary> The store, the key rules and the limits of the asset tables, which carry no ASP.NET type: the API's file and the desktop app's file both start with it. </summary>
    internal static string AssetCommonCode(ProjectSettings project)
    {
        string folder = project.AssetStoreFolder.Replace("\\", "\\\\").Replace("\"", "\\\"");
        string allowed = string.Join(", ", AssetPlan.AllowedTypes(project).Select(t => "\"" + t.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\""));
        return TemplateText.FillAll(AssetCommon, ("§FOLDER", folder), ("§MAXBYTES", project.AssetMaxBytes.ToString()), ("§ALLOWED", allowed), ("§UNATTACHED", AssetWords.UnattachedPrefix), ("§OCTET", AssetWords.OctetStream));
    }

    private const string AssetCommon = """
/// <summary> Where the bytes of an uploaded file are kept; the row holds only the key. The default is a local folder (AssetStoreFolder). To keep files elsewhere (S3, Azure Blob), register your own IAssetStore as a singleton. </summary>
public interface IAssetStore
{
    Task SaveAsync(string key, Stream content, CancellationToken cancel);

    /// <summary> The file, or null when the store has none under that key. </summary>
    Task<Stream?> OpenAsync(string key, CancellationToken cancel);

    /// <summary> Removes the file; a key with no file is not an error. </summary>
    Task DeleteAsync(string key, CancellationToken cancel);
}

/// <summary> The default store: one file per key in a folder. A key that could leave the folder is refused. </summary>
public sealed class LocalFolderAssetStore : IAssetStore
{
    private readonly string _folder;

    public LocalFolderAssetStore(string folder) => _folder = Path.GetFullPath(folder);

    private string PathOf(string key) => AssetKeys.IsSafe(key) ? Path.Combine(_folder, key) : throw new ArgumentException("Not a storage key.", nameof(key));

    public async Task SaveAsync(string key, Stream content, CancellationToken cancel)
    {
        Directory.CreateDirectory(_folder);
        await using var file = new FileStream(PathOf(key), FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);
        await content.CopyToAsync(file, cancel);
    }

    public Task<Stream?> OpenAsync(string key, CancellationToken cancel)
    {
        string path = PathOf(key);
        return Task.FromResult<Stream?>(System.IO.File.Exists(path) ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true) : null);
    }

    public Task DeleteAsync(string key, CancellationToken cancel)
    {
        System.IO.File.Delete(PathOf(key));
        return Task.CompletedTask;
    }
}

/// <summary> The store the routes use: the project's registered IAssetStore, else the local folder. </summary>
public static class AssetStores
{
    private static IServiceProvider? _services;
    private static readonly IAssetStore Default = new LocalFolderAssetStore("§FOLDER");

    public static void Use(IServiceProvider services) => _services = services;

    public static IAssetStore Current => _services?.GetService<IAssetStore>() ?? Default;
}

/// <summary> The storage key of a row about to be deleted, kept for the request's context until the delete is known to have worked. </summary>
public static class AssetPending
{
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<DbContext, string> Keys = new();

    public static void Remember(DbContext context, string key)
    {
        Keys.Remove(context);
        Keys.Add(context, key);
    }

    public static string? Take(DbContext context)
    {
        if (!Keys.TryGetValue(context, out string? key))
            return null;
        Keys.Remove(context);
        return key;
    }
}

/// <summary> The rules for a storage key, a file name and a file type. A key is made by the server, never taken from a request. </summary>
public static class AssetKeys
{
    public const string UnattachedPrefix = "§UNATTACHED";
    public const string OctetStream = "§OCTET";

    /// <summary> The key of a row made without an upload: no file is behind it. </summary>
    public static string Unattached() => UnattachedPrefix + Guid.NewGuid().ToString("N");

    public static bool IsSafe(string key) => key.Length is > 0 and <= 200 && key[0] != '.' && !key.Contains("..") && key.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.');

    public static string Make(string? fileName)
    {
        string extension = Path.GetExtension(fileName ?? "").ToLowerInvariant();
        if (extension.Length is < 2 or > 9 || !extension.Skip(1).All(char.IsAsciiLetterOrDigit))
            extension = "";
        return Guid.NewGuid().ToString("N") + extension;
    }

    public static string CleanType(string? type)
    {
        string text = (type ?? "").Split(';')[0].Trim().ToLowerInvariant();
        return text.Contains('/') && text.Length <= 100 ? text : OctetStream;
    }

    public static string CleanName(string? name, int max)
    {
        string text = Path.GetFileName((name ?? "").Replace('\\', '/'));
        text = new string(text.Where(c => !char.IsControl(c)).ToArray()).Trim();
        return Cut(text.Length == 0 ? "file" : text, max);
    }

    public static string Cut(string text, int max) => text.Length <= max ? text : text[..max];
}

public static class AssetLimits
{
    public const int MaxBytes = §MAXBYTES;
    public static readonly string[] Allowed = [§ALLOWED];

    public static bool Accepts(string mime) =>
        Allowed.Length == 0 || Allowed.Any(a => a.EndsWith("/*", StringComparison.Ordinal) ? mime.StartsWith(a[..^1], StringComparison.OrdinalIgnoreCase) : a.Equals(mime, StringComparison.OrdinalIgnoreCase));
}

""";

    private const string AssetProblemText = """
public static class AssetProblems
{
    public static IResult NoFile() => RowShapeProblems.Problem(400, "§NOFILE_TYPE", "No file", "§NOFILE");
    public static IResult TooLarge() => RowShapeProblems.Problem(413, "§TOOLARGE_TYPE", "File too large", "§TOOLARGE");
    public static IResult TypeNotAllowed() => RowShapeProblems.Problem(415, "§NOTALLOWED_TYPE", "File type not allowed", "§NOTALLOWED");
    public static IResult FileMissing() => RowShapeProblems.Problem(404, "§MISSING_TYPE", "File missing", "§MISSING");
}


""";

    private const string Asset = """
    /// <summary> The storage key, type and size belong to the upload route: a row made through the ordinary create holds an unattached key, and an update keeps what is stored. </summary>
    public static async Task<IResult?> CheckAssetSaveAsync(§CTX context, §T row, bool isNew)
    {
        if (isNew)
        {
            row.§STORAGEKEY = AssetKeys.Unattached();
            return null;
        }
        var stored = await context.Set<§T>().AsNoTracking().Where(x => x.§K == row.§K).Select(x => new { x.§STORAGEKEY, x.§MIMECOL, x.§SIZECOL }).FirstOrDefaultAsync();
        if (stored is not null)
        {
            row.§STORAGEKEY = stored.§STORAGEKEY;
            row.§MIMECOL = stored.§MIMECOL;
            row.§SIZECOL = stored.§SIZECOL;
        }
        return null;
    }

    /// <summary> Before the delete: remembers the storage key of the row, so the file can be removed once the row is gone (a row with no file behind it has nothing to remember). </summary>
    public static async Task RememberFileAsync(§CTX context, §KT id)
    {
        string? key = await context.Set<§T>().AsNoTracking().Where(x => x.§K == id).Select(x => x.§STORAGEKEY).FirstOrDefaultAsync();
        if (key is not null && !key.StartsWith(AssetKeys.UnattachedPrefix, StringComparison.Ordinal))
            AssetPending.Remember(context, key);
    }

    /// <summary> After the delete succeeded: removes the file. A delete the database refused (a row that others refer to) keeps the file. </summary>
    public static async Task AfterDeleteAsync(§CTX context, §KT id)
    {
        if (AssetPending.Take(context) is { } key)
            await AssetStores.Current.DeleteAsync(key, CancellationToken.None);
    }

    /// <summary> Takes a multipart form with a field named file, checks its size and type, writes it to the store under a key the server makes, and answers the new row. </summary>
    public static async Task<IResult> UploadAsync(§CTX context, HttpContext http)
    {
        if (!http.Request.HasFormContentType)
            return AssetProblems.NoFile();
        var form = await http.Request.ReadFormAsync(http.RequestAborted);
        var file = form.Files.GetFile("file") ?? form.Files.FirstOrDefault();
        if (file is null || file.Length == 0)
            return AssetProblems.NoFile();
        if (file.Length > AssetLimits.MaxBytes)
            return AssetProblems.TooLarge();
        string mime = AssetKeys.CleanType(file.ContentType);
        if (!AssetLimits.Accepts(mime))
            return AssetProblems.TypeNotAllowed();
        string key = AssetKeys.Make(file.FileName);
        await using (var content = file.OpenReadStream())
            await AssetStores.Current.SaveAsync(key, content, http.RequestAborted);
        §T row;
        try
        {
            var ids = await context.Database.SqlQueryRaw<§KT>(§INSERTSQL, key, AssetKeys.CleanName(file.FileName, §NAMEMAX), AssetKeys.Cut(mime, §MIMEMAX), (§SIZETYPE)file.Length).ToListAsync(http.RequestAborted);
            §KT id = ids[0];
§URLSET            row = await context.Set<§T>().AsNoTracking().FirstAsync(x => x.§K == id, http.RequestAborted);
        }
        catch
        {
            await AssetStores.Current.DeleteAsync(key, CancellationToken.None);
            throw;
        }
        return Results.Created($"§R/{row.§K}", row);
    }

    /// <summary> Puts a file on a row that exists, with the checks of the upload; the file the row had before is removed once the new one is stored. </summary>
    public static async Task<IResult> AttachFileAsync(§CTX context, HttpContext http, §KT id)
    {
        if (!await context.Set<§T>().AsNoTracking().AnyAsync(x => x.§K == id, http.RequestAborted))
            return Results.NotFound();
        if (!http.Request.HasFormContentType)
            return AssetProblems.NoFile();
        var form = await http.Request.ReadFormAsync(http.RequestAborted);
        var file = form.Files.GetFile("file") ?? form.Files.FirstOrDefault();
        if (file is null || file.Length == 0)
            return AssetProblems.NoFile();
        if (file.Length > AssetLimits.MaxBytes)
            return AssetProblems.TooLarge();
        string mime = AssetKeys.CleanType(file.ContentType);
        if (!AssetLimits.Accepts(mime))
            return AssetProblems.TypeNotAllowed();
        string key = AssetKeys.Make(file.FileName);
        await using (var content = file.OpenReadStream())
            await AssetStores.Current.SaveAsync(key, content, http.RequestAborted);
        string? before = await context.Set<§T>().AsNoTracking().Where(x => x.§K == id).Select(x => x.§STORAGEKEY).FirstOrDefaultAsync(http.RequestAborted);
        try
        {
            string fileName = AssetKeys.CleanName(file.FileName, §NAMEMAX);
            string fileType = AssetKeys.Cut(mime, §MIMEMAX);
            var fileSize = (§SIZETYPE)file.Length;
            await context.Set<§T>().Where(x => x.§K == id).ExecuteUpdateAsync(s => s.SetProperty(x => x.§STORAGEKEY, key).SetProperty(x => x.§FILENAME, fileName).SetProperty(x => x.§MIMECOL, fileType).SetProperty(x => x.§SIZECOL, fileSize), http.RequestAborted);
§URLSET        }
        catch
        {
            await AssetStores.Current.DeleteAsync(key, CancellationToken.None);
            throw;
        }
        if (before is not null && !before.StartsWith(AssetKeys.UnattachedPrefix, StringComparison.Ordinal))
            await AssetStores.Current.DeleteAsync(before, CancellationToken.None);
        return Results.Ok(await context.Set<§T>().AsNoTracking().FirstAsync(x => x.§K == id, http.RequestAborted));
    }

    /// <summary> Streams the file of a row as a download; 404 when there is no such row, and a problem when the row has no file in the store. </summary>
    public static async Task<IResult> DownloadAsync(§CTX context, HttpContext http, §KT id)
    {
        var found = await context.Set<§T>().AsNoTracking().Where(x => x.§K == id).Select(x => new { x.§STORAGEKEY, x.§FILENAME, x.§MIMECOL }).FirstOrDefaultAsync(http.RequestAborted);
        if (found is null)
            return Results.NotFound();
        var stream = found.§STORAGEKEY.StartsWith(AssetKeys.UnattachedPrefix, StringComparison.Ordinal) ? null : await AssetStores.Current.OpenAsync(found.§STORAGEKEY, http.RequestAborted);
        if (stream is null)
            return AssetProblems.FileMissing();
        http.Response.Headers["X-Content-Type-Options"] = "nosniff";
        return Results.File(stream, found.§MIMECOL ?? AssetKeys.OctetStream, found.§FILENAME, enableRangeProcessing: true);
    }


""";

    private const string Approval = """
    /// <summary> Publish for a table that is also in RowApprovals: it asks for a second person's approval instead of publishing. The row comes back as pending (the approval publishes it); a published row is returned as it is,
    /// and a refusal of the request (no such person, a request already waiting, the project's own rule) is the answer. </summary>
    public static async Task<IResult> PublishAsync(§CTX context, System.Security.Claims.ClaimsPrincipal caller, §KT id)
    {
        if (!await context.Set<§T>().AsNoTracking().AnyAsync(x => x.§K == id))
            return Results.NotFound();
        if (!await context.Set<§T>().AsNoTracking().AnyAsync(x => x.§K == id && x.§STATUS == "§PUBLISHED"))
        {
            var asked = await §TApprovals.RequestAsync(context, caller, id, null);
            if (asked is not Microsoft.AspNetCore.Http.HttpResults.Ok<ApprovalView>)
                return asked;
        }
        return Results.Ok(await context.Set<§T>().AsNoTracking().FirstAsync(x => x.§K == id));
    }

    /// <summary> Unpublish and archive: a request that is still waiting for this row is withdrawn first, so the row does not stay pending behind the new state. </summary>
    public static async Task<IResult> LeaveAsync(§CTX context, System.Security.Claims.ClaimsPrincipal caller, §KT id, string status)
    {
        await §TApprovals.WithdrawWaitingAsync(context, id, caller.FindFirst(AuthNames.NameClaim)?.Value);
        return await SetStatusAsync(context, id, status);
    }


""";

    private const string SnapshotCheck = """
    /// <summary> What the row copies of its parents is filled when it is created and put back when an update changed it; the total is worked out on every save. </summary>
    public static async Task<IResult?> CheckSnapshotAsync(§CTX context, §T row, bool isNew)
    {
        if (isNew)
        {
§NEWLINES        }
        else
        {
            var stored = await context.Set<§T>().AsNoTracking().Where(x => x.§K == row.§K).Select(x => new { §STOREDSELECT }).FirstOrDefaultAsync();
            if (stored is not null)
            {
§STOREDLINES            }
        }
§TOTALLINE        return null;
    }


""";

    private const string UploadedFilesCode = """
/// <summary> The files a Browse button sends (UploadUrlColumns): kept in the asset store under a key the server makes, and shown from the address the upload answers. </summary>
public static class UploadedFiles
{
    public static void Map(WebApplication app)
    {
        AssetStores.Use(app.Services);
        app.MapPost("/api/uploads", async (HttpContext http) => { return await UploadAsync(http); })§AUTH;
        app.MapGet("/api/uploads/{key}", (HttpContext http, string key) => DownloadAsync(http, key));
    }

    public static async Task<IResult> UploadAsync(HttpContext http)
    {
        if (!http.Request.HasFormContentType)
            return AssetProblems.NoFile();
        var form = await http.Request.ReadFormAsync(http.RequestAborted);
        var file = form.Files.GetFile("file") ?? form.Files.FirstOrDefault();
        if (file is null || file.Length == 0)
            return AssetProblems.NoFile();
        if (file.Length > AssetLimits.MaxBytes)
            return AssetProblems.TooLarge();
        string mime = AssetKeys.CleanType(file.ContentType);
        if (!AssetLimits.Accepts(mime))
            return AssetProblems.TypeNotAllowed();
        string key = AssetKeys.Make(file.FileName);
        await using (var content = file.OpenReadStream())
            await AssetStores.Current.SaveAsync(key, content, http.RequestAborted);
        return Results.Ok(new { url = "/api/uploads/" + key, fileName = AssetKeys.CleanName(file.FileName, 260) });
    }

    public static async Task<IResult> DownloadAsync(HttpContext http, string key)
    {
        if (!AssetKeys.IsSafe(key))
            return Results.NotFound();
        var stream = await AssetStores.Current.OpenAsync(key, http.RequestAborted);
        if (stream is null)
            return Results.NotFound();
        new Microsoft.AspNetCore.StaticFiles.FileExtensionContentTypeProvider().TryGetContentType(key, out string? type);
        http.Response.Headers["X-Content-Type-Options"] = "nosniff";
        return Results.File(stream, type ?? AssetKeys.OctetStream, enableRangeProcessing: true);
    }
}

""";

    private const string SortedRow = """
    /// <summary> A row's place in its group (§SORT): at least 1 and never past the end, a blank or zero place is the next free one, and a row put on a place another row holds pushes that row and the ones after it down by one. </summary>
    public static async Task<IResult?> CheckSortedAsync(§CTX context, §T row)
    {
        var siblings = context.Set<§T>().Where(x => x.§K != row.§K);
§GROUPLINES        int last = await siblings.Select(x => (int?)x.§SORT).MaxAsync() ?? 0;
        if (row.§SORT < 1 || row.§SORT > last + 1)
            row.§SORT = (§SORTTYPE)(last + 1);
        if (await siblings.AnyAsync(x => x.§SORT == row.§SORT))
        {
            var place = row.§SORT;
            await siblings.Where(x => x.§SORT >= place).ExecuteUpdateAsync(s => s.SetProperty(x => x.§SORT, x => (§SORTTYPE)(x.§SORT + 1)));
        }
        return null;
    }

    /// <summary> The place a new row of the group would take (<c>?productId=3</c> names the group). </summary>
    public static async Task<IResult> NextSortAsync(§CTX context, HttpRequest request)
    {
        var siblings = context.Set<§T>().AsNoTracking().AsQueryable();
§QUERYLINES        int last = await siblings.Select(x => (int?)x.§SORT).MaxAsync() ?? 0;
        return Results.Ok(new { next = last + 1 });
    }

""";

    private const string DefaultRow = """
    /// <summary> Exactly one row of a group is the default: a row saved without the mark becomes the default when its group has none, and a row saved with it while another row of its group holds it is refused (409); Make default moves the mark. </summary>
    public static async Task<IResult?> CheckDefaultAsync(§CTX context, §T row)
    {
        var others = context.Set<§T>().Where(x => x.§K != row.§K);
§GROUPLINES        var stored = await context.Set<§T>().AsNoTracking().FirstOrDefaultAsync(x => x.§K == row.§K);
        if (stored is not null && stored.§FLAG && (§GROUPDIFF))
        {
            // the default row of a group moves: its own group would be left without a default, or the new group would have two
            var before = context.Set<§T>().AsNoTracking().Where(x => x.§K != row.§K);
§OLDLINES            if (await before.AnyAsync())
                return RowShapeProblems.Problem(409, "§MOVED_TYPE", "§MOVED_TITLE", "§LEAVES_TEXT");
            if (await others.AnyAsync(x => x.§FLAG))
                return RowShapeProblems.Problem(409, "§MOVED_TYPE", "§MOVED_TITLE", "§TAKEN_TEXT");
        }
        if (!row.§FLAG)
        {
            if (!await others.AnyAsync(x => x.§FLAG))
                row.§FLAG = true;
            return null;
        }
        return await others.AnyAsync(x => x.§FLAG) ? RowShapeProblems.Problem(409, "§MANY_TYPE", "§MANY_TITLE", "§MANY_TEXT") : null;
    }

    /// <summary> Before the default row of a group is deleted, the mark moves to the next row of the group (the lowest key), in one transaction, so the group keeps its default; the deleted row never keeps it, even as the only row of its group (a soft deleted row would hold the unique index). </summary>
    public static async Task<IResult?> CheckDefaultDeleteAsync(§CTX context, §KT id)
    {
        var row = await context.Set<§T>().AsNoTracking().FirstOrDefaultAsync(x => x.§K == id);
        if (row is null || !row.§FLAG)
            return null;
        var others = context.Set<§T>().AsNoTracking().Where(x => x.§K != row.§K);
§GROUPLINES        var next = await others.OrderBy(x => x.§K).Select(x => (§KT?)x.§K).FirstOrDefaultAsync();
        await using var transaction = await context.Database.BeginTransactionAsync();
        await context.Set<§T>().Where(x => x.§K == id).ExecuteUpdateAsync(s => s.SetProperty(x => x.§FLAG, false));
        if (next is not null)
            await context.Set<§T>().Where(x => x.§K == next).ExecuteUpdateAsync(s => s.SetProperty(x => x.§FLAG, true));
        await transaction.CommitAsync();
        return null;
    }

    /// <summary> Makes the row the default of its group and clears the mark of the others, in one transaction. </summary>
    public static async Task<IResult> MakeDefaultAsync(§CTX context, §KT id)
    {
        var row = await context.Set<§T>().AsNoTracking().FirstOrDefaultAsync(x => x.§K == id);
        if (row is null)
            return Results.NotFound();
        if (row.§FLAG)
            return Results.Ok(row);
        var others = context.Set<§T>().Where(x => x.§K != row.§K);
§GROUPLINES        await using var transaction = await context.Database.BeginTransactionAsync();
        await others.Where(x => x.§FLAG).ExecuteUpdateAsync(s => s.SetProperty(x => x.§FLAG, false));
        await context.Set<§T>().Where(x => x.§K == id).ExecuteUpdateAsync(s => s.SetProperty(x => x.§FLAG, true));
        await transaction.CommitAsync();
        row.§FLAG = true;
        return Results.Ok(row);
    }


""";

    private const string PartyIdentifierCheck = """
    /// <summary> A scheme and value pair is held by one row only: both are trimmed, and a pair another row holds (compared without regard to case) is refused (409). </summary>
    public static async Task<IResult?> CheckIdentifierAsync(§CTX context, §T row)
    {
        row.§SCHEME = (row.§SCHEME ?? "").Trim();
        row.§VALUE = (row.§VALUE ?? "").Trim();
        string scheme = row.§SCHEME.ToLower(), value = row.§VALUE.ToLower();
        bool taken = await context.Set<§T>().AsNoTracking().AnyAsync(x => x.§K != row.§K && x.§SCHEME.ToLower() == scheme && x.§VALUE.ToLower() == value);
        return taken ? RowShapeProblems.IdentifierTaken("§W_TAKEN") : null;
    }


""";

    private const string PartyIdentifierRowsCheck = """
    /// <summary> The same rule for the rows a form of the party saves with it (EditableChildren): the list is the party's rows as they will be, so a pair may not repeat in it nor be held by a row of another party. </summary>
    public static async Task<IResult?> CheckIdentifierRowsAsync(DbContext context, §PKT partyId, List<§T> rows)
    {
        var seen = new HashSet<(string, string)>();
        foreach (var row in rows)
        {
            row.§SCHEME = (row.§SCHEME ?? "").Trim();
            row.§VALUE = (row.§VALUE ?? "").Trim();
            string scheme = row.§SCHEME.ToLower(), value = row.§VALUE.ToLower();
            if (!seen.Add((scheme, value)) || await context.Set<§T>().AsNoTracking().AnyAsync(x => x.§LINK != partyId && x.§SCHEME.ToLower() == scheme && x.§VALUE.ToLower() == value))
                return RowShapeProblems.IdentifierTaken("§W_TAKEN");
        }
        return null;
    }


""";

    private const string RateDocumentCheck = """
    /// <summary> The currency is trimmed and upper case. The rate is the one in force on the day (1 for §BASE), fixed when the row is created and kept while the currency and day stay; the converted amount is the amount times the rate. </summary>
    public static async Task<IResult?> ConvertCurrencyAsync(§CTX context, §T row, bool isNew)
    {
        row.§CUR = (row.§CUR ?? "").Trim().ToUpperInvariant();
        if (row.§CUR.Length == 0)
            return RowShapeProblems.RateInvalid("§W_DOCNEEDS");
        var day = §DAYVALUE;
        bool keep = false;
        if (!isNew)
        {
            var stored = await context.Set<§T>().AsNoTracking().Where(x => x.§K == row.§K).Select(x => new { x.§CUR, x.§RATE§DAYSELECT }).FirstOrDefaultAsync();
            if (stored is not null && (stored.§CUR ?? "").Trim().ToUpperInvariant() == row.§CUR§SAMEDAYSTORED)
            {
                row.§RATE = stored.§RATE;
                keep = true;
            }
        }
        if (!keep)
        {
            if (row.§CUR == "§BASE")
                row.§RATE = §ONEDOC;
            else
            {
                var (found, _) = await §RATECLASS.FindRateAsync(context, row.§CUR, "§BASE", §RATEDAY);
                if (found is null)
                    return RowShapeProblems.RateNeeded($"There is no exchange rate from {row.§CUR} to §BASE on or before {day:yyyy-MM-dd}.");
                row.§RATE = (§RT)found.§FOUNDRATE;
            }
        }
        row.§BASEAMT = (§BT)Math.Round((decimal)row.§AMT * (decimal)row.§RATE, §SCALE, MidpointRounding.AwayFromZero);
        return null;
    }


""";

    private const string RateInverseText = """
        var other = await context.Set<§T>().AsNoTracking().Where(x => x.§FROM.ToUpper() == to && x.§TO.ToUpper() == from && §ONORBEFORE)
            .OrderByDescending(x => x.§DAY).ThenByDescending(x => x.§K).FirstOrDefaultAsync();
        if (other is not null && (row is null || other.§DAY > row.§DAY))
        {
            (other.§FROM, other.§TO) = (other.§TO, other.§FROM);
            other.§RATE = §ONEOF / other.§RATE;
            other.§K = default;
            return (other, true);
        }

""";

    private const string RateCheck = """
    /// <summary> The currencies are trimmed and upper case and differ, the rate is above zero, and no other row holds a rate for the pair on the same day (409). </summary>
    public static async Task<IResult?> CheckRateAsync(§CTX context, §T row)
    {
        row.§FROM = (row.§FROM ?? "").Trim().ToUpperInvariant();
        row.§TO = (row.§TO ?? "").Trim().ToUpperInvariant();
        if (row.§FROM.Length == 0 || row.§TO.Length == 0)
            return RowShapeProblems.RateInvalid("§W_NEEDS");
        if (row.§FROM == row.§TO)
            return RowShapeProblems.RateInvalid("§W_SAME");
        if (row.§RATE <= 0)
            return RowShapeProblems.RateInvalid("§W_POSITIVE");
        string source = row.§FROM, target = row.§TO;
        var day = row.§DAY;
        bool taken = await context.Set<§T>().AsNoTracking().AnyAsync(x => x.§K != row.§K && x.§FROM.ToUpper() == source && x.§TO.ToUpper() == target && §SAMEDAY);
        return taken ? RowShapeProblems.RateTaken("§W_TAKEN") : null;
    }

    /// <summary> The rate in force on a day (today when none is given): the latest row for the pair on or before it. </summary>
    public static async Task<IResult> RateOnAsync(HttpResponse response, §CTX context, string? source, string? target, §DATE? requested)
    {
        if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(target))
            return Results.Problem(statusCode: 400, title: "§W_PAIR");
        string from = source.Trim().ToUpperInvariant(), to = target.Trim().ToUpperInvariant();
        if (from == to)
            return RowShapeProblems.RateInvalid("§W_SAME");
        var day = requested ?? §TODAY;
        var (row, inverted) = await FindRateAsync(context, from, to, day);
        if (row is null)
            return RowShapeProblems.RateMissing($"There is no rate from {from} to {to} on or before that day.");
§INVERTED        return Results.Ok(row);
    }

    /// <summary> The row in force for the pair on a day: the latest one on or before it (the second value is true when it is worked out from the opposite pair). </summary>
    public static async Task<(§T? Row, bool Inverted)> FindRateAsync(§CTX context, string from, string to, §DATE day)
    {
§ENDLINE        var row = await context.Set<§T>().AsNoTracking().Where(x => x.§FROM.ToUpper() == from && x.§TO.ToUpper() == to && §ONORBEFORE)
            .OrderByDescending(x => x.§DAY).ThenByDescending(x => x.§K).FirstOrDefaultAsync();
§INVERSE        return (row, false);
    }


""";

    private const string PartyFind = """
    /// <summary> The rows that hold an identifier with this value (of this scheme, when one is given), compared without regard to case; at most §LIMIT. </summary>
    public static async Task<IResult> ByIdentifierAsync(§CTX context, string? value, string? scheme)
    {
        if (string.IsNullOrWhiteSpace(value))
            return Results.Problem(statusCode: 400, title: "§W_VALUE");
        string wanted = value.Trim().ToLower();
        string? kind = string.IsNullOrWhiteSpace(scheme) ? null : scheme.Trim().ToLower();
        var held = context.Set<§IT>().AsNoTracking().Where(i => i.§VALUE.ToLower() == wanted && (kind == null || i.§SCHEME.ToLower() == kind));
        return Results.Ok(await context.Set<§T>().AsNoTracking().Where(p => held.Any(i => i.§LINK == p.§K)).OrderBy(p => p.§K).Take(§LIMIT).ToListAsync());
    }


""";

    private const string DefaultRowShared = """
public static class DefaultRows
{
    /// <summary> Runs <paramref name="clear"/> (the other rows lose the default mark) in a transaction that the save of the row commits, and rolls back when the save fails; a request that never saves ends the context, which rolls it back too. </summary>
    public static async Task InSaveTransactionAsync(DbContext context, Func<Task> clear)
    {
        if (context.Database.CurrentTransaction is not null)
        {
            await clear();
            return;
        }
        var transaction = await context.Database.BeginTransactionAsync();
        EventHandler<SavedChangesEventArgs>? saved = null;
        EventHandler<SaveChangesFailedEventArgs>? failed = null;
        void Done()
        {
            context.SavedChanges -= saved;
            context.SaveChangesFailed -= failed;
        }
        saved = (_, _) => { Done(); transaction.Commit(); transaction.Dispose(); };
        failed = (_, _) => { Done(); transaction.Rollback(); transaction.Dispose(); };
        context.SavedChanges += saved;
        context.SaveChangesFailed += failed;
        await clear();
    }
}

""";

    private const string Effective = """
    /// <summary> The period must not run backwards and must not overlap another row of the same group (both ends are inclusive; an empty end is open). </summary>
    public static async Task<IResult?> CheckEffectiveAsync(§CTX context, §T row)
    {
        var from = row.§FROM;
        var to = row.§TO;
        if (§RANGETEST)
            return RowShapeProblems.BadRange("§W_RANGE");
        var others = context.Set<§T>().AsNoTracking().Where(x => x.§K != row.§K);
§GROUPLINES        return await others.AnyAsync(x => §OVERLAPTEST) ? RowShapeProblems.Overlap("§W_OVERLAP") : null;
    }

    /// <summary> The rows in effect on a day (today when none is given), narrowed by the group columns that are given. </summary>
    public static async Task<IResult> CurrentAsync(§CTX context, §DATE? requested§SIGNATURE)
    {
        var day = requested ?? §TODAY;
        var rows = context.Set<§T>().AsNoTracking().Where(x => §CURRENTTEST);
§CURRENTLINES        return Results.Ok(await rows.OrderByDescending(x => x.§FROM).ThenBy(x => x.§K).ToListAsync());
    }


""";
}
