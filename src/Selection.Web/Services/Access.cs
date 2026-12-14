using Microsoft.AspNetCore.Mvc.Filters;
using System.Security.Claims;

namespace Selection.Services;

[AttributeUsage(AttributeTargets.Method)]
public sealed class NeedAttribute(params string[] codes) : Attribute
{
    public string[] Codes => codes;
}

public sealed class Actor(Database db)
{
    public int Id { get; private set; }
    public Row Profile { get; private set; } = new();
    public HashSet<string> Rights { get; private set; } = [];
    public bool Can(string code) => Rights.Contains(code);

    public void Load(ClaimsPrincipal principal)
    {
        if (!int.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
            throw new Rule("请先登录", 401);
        var rows = db.Query("""
            SELECT Id,Number,Name,Major,Stamp,
                (SELECT STRING_AGG(r.Name,N' / ') FROM Roles r JOIN UserRoles ur ON ur.RoleId=r.Id
                 WHERE ur.UserId=u.Id) Roles FROM Users u WHERE Id=@id AND Enabled=1
            """, new { id });
        if (rows.Count == 0 || rows[0].Text("Stamp") != principal.FindFirstValue("stamp"))
            throw new Rule("登录已失效，请重新登录", 401);
        Id = id;
        Profile = rows[0];
        Profile.Remove("Stamp");
        Rights = db.Query("SELECT Code FROM UserPermissions WHERE UserId=@id", new { id })
            .Select(r => r.Text("Code")).ToHashSet();
    }

    public void Log(string action, string target, string detail = "") =>
        db.Execute("INSERT AuditLog(ActorId,Action,Target,Detail) VALUES(@Id,@action,@target,@detail)",
            new { Id, action, target, detail });
}

// 所有控制器默认需登录。除登录外的写操作在同一个事务中重新校验身份、权限和业务前置条件。
public sealed class AccessFilter(Database db, Actor actor) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var http = context.HttpContext;
        bool write = !HttpMethods.IsGet(http.Request.Method);
        if (write)
            Ensure(http.Request.Headers["X-Selection"] == "web" && http.Request.HasJsonContentType(),
                "请求格式无效，请从本系统提交", 403);
        if (http.GetEndpoint()?.Metadata.GetMetadata<Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute>() != null)
        {
            await next();
            return;
        }
        if (write) db.BeginWrite();
        actor.Load(http.User);
        var need = http.GetEndpoint()?.Metadata.GetMetadata<NeedAttribute>();
        if (need != null) Allow(need.Codes.Any(actor.Can));
        var result = await next();
        if (write && result.Exception == null && !result.Canceled) db.Commit();
    }
}
