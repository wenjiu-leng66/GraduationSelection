using Microsoft.AspNetCore.Mvc.Filters;
using System.Security.Claims;

namespace Selection.Services;

/// <summary>
/// RBAC0 的接口权限声明。方法上的 [Need("review.decide")] 会生成这个特性的元数据。
/// Codes 保存允许调用的权限代码。特性只描述要求，由 AccessFilter 读取并执行检查。
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class NeedAttribute(params string[] codes) : Attribute
{
    public string[] Codes => codes;
}

/// <summary>
/// 当前请求的用户。Load 根据登录身份查询账号及其所有角色授予的权限，Can 判断是否持有指定权限。
/// 同一请求的过滤器和业务服务共用这个实例。角色名称只用于显示，改名不会改变授权结果。
/// </summary>
public sealed class Actor(Database db)
{
    public int Id { get; private set; }
    public Row Profile { get; private set; } = new();
    public HashSet<string> Rights { get; private set; } = [];
    // 每次检查一个权限代码。HashSet 中命中返回 true，未命中返回 false。
    public bool Can(string code) => Rights.Contains(code);

    public void Load(ClaimsPrincipal principal)
    {
        // 从认证中间件还原的身份取用户 ID。没有有效登录身份时抛出 401，不接受客户端自报的操作人。
        if (!int.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
            throw new Rule("请先登录", 401);
        var rows = db.Query("""
            SELECT Id,Number,Name,Major,Stamp,
                (SELECT STRING_AGG(r.Name,N' / ') FROM Roles r JOIN UserRoles ur ON ur.RoleId=r.Id
                 WHERE ur.UserId=u.Id) Roles FROM Users u WHERE Id=@id AND Enabled=1
            """, new { id });
        // 查不到启用的用户，或改密、重置、停用后安全标记已变，旧 Cookie 均按失效处理。
        if (rows.Count == 0 || rows[0].Text("Stamp") != principal.FindFirstValue("stamp"))
            throw new Rule("登录已失效，请重新登录", 401);
        Id = id;
        Profile = rows[0];
        Profile.Remove("Stamp");
        // UserPermissions 沿 UserRoles、RolePermissions 找出权限代码并去重。
        // 每个受保护请求都重查，所以管理员撤销授权后，下一次请求就会使用新的权限集合。
        Rights = db.Query("SELECT Code FROM UserPermissions WHERE UserId=@id", new { id })
            .Select(r => r.Text("Code")).ToHashSet();
    }

    public void Log(string action, string target, string detail = "") =>
        db.Execute("INSERT AuditLog(ActorId,Action,Target,Detail) VALUES(@Id,@action,@target,@detail)",
            new { Id, action, target, detail });
}

/// <summary>
/// 全局 MVC 动作过滤器。进入控制器方法前，加载请求者身份并核对目标方法声明的权限。
/// 校验失败时抛出 Rule，中断当前调用。校验通过才继续执行后续过滤器和控制器动作。
/// 只有标记 AllowAnonymous 的动作跳过身份校验，没有 Need 的普通动作仍要求登录。
/// 受保护的写请求在同一个事务内完成授权检查和业务修改。
/// </summary>
public sealed class AccessFilter(Database db, Actor actor) : IAsyncActionFilter
{
    // [RBAC-拦截] MVC 在动作执行阶段调用该方法。next 表示剩余的动作执行流程。
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var http = context.HttpContext;
        bool write = !HttpMethods.IsGet(http.Request.Method);
        if (write)
            // 写请求先检查自定义请求头和 JSON 格式。这里的 403 属于请求格式检查。
            Ensure(http.Request.Headers["X-Selection"] == "web" && http.Request.HasJsonContentType(),
                "请求格式无效，请从本系统提交", 403);
        // 登录和演示模式查询标有 AllowAnonymous，走这个分支。审核接口走下面的受保护分支。
        if (http.GetEndpoint()?.Metadata.GetMetadata<Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute>() != null)
        {
            await next();
            return;
        }
        if (write) db.BeginWrite();
        // 先校验登录并装入当前权限。普通接口即使没有声明 Need，也会执行这一步。
        actor.Load(http.User);
        // 从路由选中的端点读取 NeedAttribute。例如审核接口的 Codes 只有 review.decide。
        var need = http.GetEndpoint()?.Metadata.GetMetadata<NeedAttribute>();
        // [RBAC-判定] Any 表示命中任意一个权限即可。没有一项命中时，Allow(false) 通过 Ensure 抛出携带 403 的 Rule。
        // 一旦抛出，下面的 next 不会执行，控制器方法也不会被调用。
        if (need != null) Allow(need.Codes.Any(actor.Can));
        // [RBAC-放行] 受保护请求通过接口检查，继续执行。审核请求接着进入 Decide，再检查课题归属。
        var result = await next();
        // 控制器及业务检查成功后才提交写事务。异常或取消时跳过提交，由 Database.Dispose 回滚。
        if (write && result.Exception == null && !result.Canceled) db.Commit();
    }
}
