using CodeGenNew.Core.Python;

namespace CodeGenNew.Core.Cart;

/// <summary> The Python counterpart of <see cref="AccessRequestWriter"/>: the access request routes and the credit application download in the cart routes module. </summary>
public static class PythonAccessRequest
{
    public const string Router = "apply_router";

    /// <summary> The tables the routes read or write beyond those of the cart. </summary>
    public static IEnumerable<PythonTable> Models(AccessRequestShape? a, CreditApplicationShape? credit, ProjectSettings project)
    {
        var list = new List<PythonTable>();
        if (a is not null)
        {
            list.Add(PythonTable.Of(a.Table, project));
            list.Add(PythonTable.Of(a.User.Table, project));
            list.Add(PythonTable.Of(a.BuyerTable, project));
        }
        if (credit is not null)
            list.Add(PythonTable.Of(credit.Asset.Table, project));
        return list;
    }

    public static IEnumerable<string> Imports(AccessRequestShape? a, CreditApplicationShape? credit, ProjectSettings project)
    {
        if (a is not null)
        {
            yield return "import time";
            yield return "from sqlalchemy import insert";
            yield return "from fastapi import Body, Request";
            if (a.Link is not null)
            {
                yield return "from sqlalchemy import Boolean, DateTime, Integer, String, column, insert, table";
                yield return "import hashlib";
                yield return "import secrets";
            }
        }
        if (credit is not null)
            yield return "from app.routes.asset_files import SPECS, send_file";
    }

    public static string Code(AccessRequestShape? a, CreditApplicationShape? credit, ProjectSettings project)
    {
        string target = project.ApiAuth ? Router : "router";
        string routerLine = project.ApiAuth ? $"{Router} = APIRouter()   # main.py includes it without the sign-in check\n\n\n" : "";
        string text = "\n";
        if (a is not null)
            text += Request(a, project, target, routerLine);
        else if (credit is not null && project.ApiAuth)
            text += "\n" + routerLine;
        if (credit is not null)
        {
            var asset = PythonTable.Of(credit.Asset.Table, project);
            text += $$""""

@{{target}}.get("{{AccessRequestWords.CreditPath}}")
def credit_application(session: Session = Depends(get_session)):
    """The credit application form of the branch, for anyone: the file of the asset row CreditApplicationAsset names."""
    return send_file(next(spec for spec in SPECS if spec.row is {{asset.Class}}), session, {{credit.KeyText}})

"""";
        }
        return text;
    }

    private static string Request(AccessRequestShape a, ProjectSettings project, string target, string routerLine)
    {
        var applicant = PythonTable.Of(a.Table, project);
        var user = PythonTable.Of(a.User.Table, project);
        var buyer = PythonTable.Of(a.BuyerTable, project);
        string F(PythonTable table, ColumnModel column) => table.FieldOf(column).Name;
        var boxes = a.Boxes;
        string Var(AccessRequestField b) => "box_" + b.Column.Name.ToLowerInvariant();
        string reads = string.Concat(boxes.Select(b => $"    {Var(b)} = read(\"{b.Json}\")\n"));
        string missing = string.Join(" or ", boxes.Where(b => b.Required).Select(b => $"{Var(b)} is None"));
        string lengths = string.Concat(boxes.Where(b => b.Max > 0).Select(b => $"    if {Var(b)} is not None and len({Var(b)}) > {b.Max}:\n        raise ApiError(400, \"{AccessRequestWords.InvalidTitle}\", problem_type=\"{AccessRequestWords.InvalidType}\", detail=\"{AccessRequestWords.TooLong(b.Label, b.Max)}\")\n"));
        string fill = string.Join(", ", boxes.Select(b => $"{applicant.Class}.{F(applicant, b.Column)}: {Var(b)}"));
        var buyerSet = new List<string>();
        if (a.BuyerName is not null)
            buyerSet.Add($"{buyer.Class}.{F(buyer, a.BuyerName)}: row.{F(applicant, a.Name)}");
        if (a.BuyerEmail is not null)
            buyerSet.Add($"{buyer.Class}.{F(buyer, a.BuyerEmail)}: row.{F(applicant, a.Email)}");
        var userSet = new List<string> { $"{user.Class}.{F(user, a.User.UserName)}: login", $"{user.Class}.{F(user, a.User.PasswordHash)}: \"{AccessRequestWords.NoPassword}\"" };
        if (a.UserBuyer is not null)
            userSet.Add($"{user.Class}.{F(user, a.UserBuyer)}: customer");
        string tokenCode = "";
        string resetTable = "";
        string token = "None";
        if (a.Link is { } link)
        {
            var t = link.Token;
            var set = new List<string> { $"\"{t.Hash.DbName}\": hashlib.sha256(token.encode(\"utf-8\")).hexdigest()", $"\"{t.Expiry.DbName}\": datetime.now() + timedelta(days={AccessRequestWords.LinkDays})", $"\"{t.Person!.DbName}\": person" };
            set.AddRange(t.Ends.Where(e => e.IsBooleanColumn).Select(e => $"\"{e.DbName}\": False"));
            var columns = new List<string> { $"column(\"{t.Hash.DbName}\", String)", $"column(\"{t.Expiry.DbName}\", DateTime)", $"column(\"{t.Person.DbName}\", Integer)" };
            columns.AddRange(t.Ends.Where(e => e.IsBooleanColumn).Select(e => $"column(\"{e.DbName}\", Boolean)"));
            resetTable = $"\n\n_reset_tokens = table(\"{t.Table.DbTableName}\", {string.Join(", ", columns)})\n";
            tokenCode = $"        token = secrets.token_hex(32)\n        session.execute(insert(_reset_tokens).values({{{string.Join(", ", set)}}}))\n";
            token = "token";
        }
        return $$""""

APPLIES_PER_MINUTE = {{project.CartVisitorPerMinute}}{{resetTable}}
_applies: dict[str, tuple[int, int]] = {}


def limit_apply(request: Request) -> None:
    """One address sends at most APPLIES_PER_MINUTE access requests a minute (CartVisitorPerMinute); the count is of this process."""
    address = request.client.host if request.client else ""
    minute = int(time.time() // 60)
    if len(_applies) > 10000:
        _applies.clear()
    seen, count = _applies.get(address, (minute, 0))
    count = count + 1 if seen == minute else 1
    _applies[address] = (minute, count)
    if count > APPLIES_PER_MINUTE:
        raise ApiError(429, "{{CartWords.BusyTitle}}", problem_type="{{CartWords.BusyType}}", detail="{{CartWords.Busy}}")


{{routerLine}}@{{target}}.post("{{AccessRequestWords.Path}}", status_code=201, dependencies=[Depends(limit_apply)])
def request_access(body: dict[str, str | None] | None = Body(None), session: Session = Depends(get_session)):
    """A person asks for access: a row of {{applicant.Class}} with the status {{AccessRequestWords.Pending}}. Nobody is signed in."""
    def read(name: str) -> str | None:
        value = (body or {}).get(name)
        return value.strip() if isinstance(value, str) and value.strip() else None

{{reads}}    if {{missing}}:
        raise ApiError(400, "{{AccessRequestWords.InvalidTitle}}", problem_type="{{AccessRequestWords.InvalidType}}", detail="{{AccessRequestWords.Required}}")
    if "@" not in {{Var(boxes[1])}}:
        raise ApiError(400, "{{AccessRequestWords.InvalidTitle}}", problem_type="{{AccessRequestWords.InvalidType}}", detail="{{AccessRequestWords.BadEmail}}")
{{lengths}}    session.execute(insert({{applicant.Class}}).values({ {{fill}}, {{applicant.Class}}.{{F(applicant, a.Status)}}: "{{AccessRequestWords.Pending}}" }))
    session.commit()
    return {"message": "{{AccessRequestWords.Received}}"}


def decide_request(session: Session, id: int, approve: bool) -> dict:
    """An administrator approves or refuses a request. Approving makes the customer and the person (with no password) and, with a password reset token table, a token for the person to set one."""
    row = session.get({{applicant.Class}}, id)
    if row is None:
        raise ApiError(404, "{{AccessRequestWords.UnknownTitle}}", problem_type="{{AccessRequestWords.UnknownType}}", detail="{{AccessRequestWords.Unknown}}")
    if (row.{{F(applicant, a.Status)}} or "").strip().lower() != "{{AccessRequestWords.Pending}}":
        raise ApiError(409, "{{AccessRequestWords.DecidedTitle}}", problem_type="{{AccessRequestWords.DecidedType}}", detail="{{AccessRequestWords.Decided}}")
    if not approve:
        row.{{F(applicant, a.Status)}} = "{{AccessRequestWords.Refused}}"
        session.commit()
        return {"status": "{{AccessRequestWords.Refused}}", "customer": None, "user": None, "token": None}
    login = row.{{F(applicant, a.Email)}}.strip()
    if session.scalar(select(func.count()).select_from({{user.Class}}).where(func.lower({{user.Class}}.{{F(user, a.User.UserName)}}) == login.lower())):
        raise ApiError(409, "{{AccessRequestWords.TakenTitle}}", problem_type="{{AccessRequestWords.TakenType}}", detail="{{AccessRequestWords.Taken}}")
    try:
        customer = session.execute(insert({{buyer.Class}}).values({ {{string.Join(", ", buyerSet)}} })).inserted_primary_key[0]
        person = session.execute(insert({{user.Class}}).values({ {{string.Join(", ", userSet)}} })).inserted_primary_key[0]
{{tokenCode}}        row.{{F(applicant, a.Status)}} = "{{AccessRequestWords.Approved}}"
        session.commit()
    except Exception:
        session.rollback()
        raise
    return {"status": "{{AccessRequestWords.Approved}}", "customer": customer, "user": person, "token": {{token}}}


{{AdminRoute(project, "approve", "True")}}


{{AdminRoute(project, "refuse", "False")}}

"""";
    }

    private static string AdminRoute(ProjectSettings project, string verb, string approve) =>
        $"@router.post(\"{AccessRequestWords.Path}/{{id}}/{verb}\", dependencies=[Depends(require_roles((ADMIN_ROLE,), True))])\ndef {verb}_request(id: int, session: Session = Depends(get_session)):\n    \"\"\"An administrator {verb}s an access request.\"\"\"\n    return decide_request(session, id, {approve})";
}
