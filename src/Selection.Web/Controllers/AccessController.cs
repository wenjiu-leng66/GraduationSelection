using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;

namespace Selection.Controllers;

/// <summary>
/// RBAC0 的配置入口。维护用户、角色与权限点，并写入用户到角色、角色到权限两组多对多关系。
/// 这里决定用户拥有哪些权限。调用具体业务接口时，由 AccessFilter 和 Actor 读取配置并核验。
/// </summary>
[ApiController, Route("api")]
public class AccessController(Database db, Actor actor, PasswordHasher<string> hasher) : ControllerBase
{
    // 多个权限是“或”的关系。持有 user.manage 或 user.assign 的任意一项，就能读取用户列表。
    [HttpGet("users"), Need("user.manage", "user.assign")]
    public object Users() => db.Query("""
        SELECT u.Id,u.Number,u.Name,u.Major,u.Enabled,STRING_AGG(r.Name,N'、') Roles,
          STRING_AGG(CAST(r.Id AS varchar(max)),',') RoleIds
        FROM Users u LEFT JOIN UserRoles ur ON ur.UserId=u.Id LEFT JOIN Roles r ON r.Id=ur.RoleId
        GROUP BY u.Id,u.Number,u.Name,u.Major,u.Enabled ORDER BY u.Id
        """);

    [HttpPost("users"), Need("user.manage")]
    public object CreateUser(Account input)
    {
        string number = Field(input.Number, "账号", 32);
        Ensure(Regex.IsMatch(number, @"^[a-zA-Z0-9_.-]+$"), "账号只能包含字母、数字、下划线、点或短横线", 400);
        Password(input.Password);
        int id = db.Number("""
            INSERT Users(Number,Name,Major,PasswordHash) OUTPUT inserted.Id VALUES(@number,@name,@major,@hash)
            """, new
        {
            number,
            name = Field(input.Name, "姓名", 40),
            major = Field(input.Major, "专业", 80, false),
            hash = hasher.HashPassword(number, input.Password)
        });
        actor.Log("新增账号", number);
        if (input.RoleIds?.Length > 0)
        {
            // 在类内直接调用 SetRoles 不会再次触发 MVC 过滤器，所以创建账号时若要一并授权，必须在此额外校验。
            Allow(actor.Can("user.assign"));
            SetRoles(id, new Grant(input.RoleIds));
        }
        return new { id };
    }

    [HttpPost("users/{id:int}/enabled"), Need("user.manage")]
    public void Enable(int id, Toggle input)
    {
        Ensure(id != actor.Id, "不能停用自己的账号");
        Ensure(db.Execute("UPDATE Users SET Enabled=@Enabled,Stamp=NEWID() WHERE Id=@id", new { id, input.Enabled }) == 1, "账号不存在", 404);
        CheckAdministration();
        actor.Log(input.Enabled ? "启用账号" : "停用账号", $"账号 #{id}");
    }

    [HttpPost("users/{id:int}/reset"), Need("user.manage")]
    public void ResetPassword(int id, Reset input)
    {
        Password(input.Password);
        var number = db.One("SELECT Number FROM Users WHERE Id=@id", new { id }).Text("Number");
        db.Execute("UPDATE Users SET PasswordHash=@hash,Stamp=NEWID() WHERE Id=@id",
            new { id, hash = hasher.HashPassword(number, input.Password) });
        actor.Log("重置密码", number);
    }

    // 用户授权。将目标用户的角色替换为本次提交的去重集合，同一用户可同时拥有多个角色。
    [HttpPost("users/{id:int}/roles"), Need("user.assign")]
    public void SetRoles(int id, Grant input)
    {
        var number = db.One("SELECT Number FROM Users WHERE Id=@id", new { id }).Text("Number");
        db.Execute("DELETE UserRoles WHERE UserId=@id", new { id });
        foreach (var role in input.Ids.Distinct())
            db.Execute("INSERT UserRoles(UserId,RoleId) VALUES(@id,@role)", new { id, role });
        CheckAdministration();
        actor.Log("分配角色", number, "角色 ID " + string.Join(",", input.Ids));
    }

    [HttpGet("roles"), Need("user.assign", "role.manage", "role.grant", "user.manage")]
    public object Roles() => db.Query("""
        SELECT r.Id,r.Name,r.Note,STRING_AGG(CAST(rp.PermissionId AS varchar(max)),',') PermissionIds,
            (SELECT COUNT(*) FROM UserRoles ur WHERE ur.RoleId=r.Id) MemberCount
        FROM Roles r LEFT JOIN RolePermissions rp ON rp.RoleId=r.Id GROUP BY r.Id,r.Name,r.Note ORDER BY r.Id
        """);

    // 角色本身是数据。新增角色后，使用 SetPermissions 配置其可执行的操作。
    [HttpPost("roles/{id:int}"), Need("role.manage")]
    public object Role(int id, RoleEdit input)
    {
        var args = new { id, name = Field(input.Name, "角色名称", 40), note = Field(input.Note, "说明", 150, false) };
        if (id == 0)
            id = db.Number("INSERT Roles(Name,Note) OUTPUT inserted.Id VALUES(@name,@note)", args);
        else Ensure(db.Execute("UPDATE Roles SET Name=@name, Note=@note WHERE Id=@id", args) == 1, "角色不存在", 404);
        actor.Log("保存角色", $"角色 #{id}", args.name);
        return new { id };
    }

    [HttpPost("roles/{id:int}/delete"), Need("role.manage")]
    public void DeleteRole(int id)
    {
        Ensure(db.Number("SELECT COUNT(*) FROM UserRoles WHERE RoleId=@id", new { id }) == 0, "请先解除所有账号对该角色的引用");
        db.Execute("DELETE RolePermissions WHERE RoleId=@id", new { id });
        Ensure(db.Execute("DELETE Roles WHERE Id=@id", new { id }) == 1, "角色不存在", 404);
        actor.Log("删除角色", $"角色 #{id}");
    }

    // 角色授权。更新角色与权限点的关联，所有持有该角色的用户在下一次请求时获得新的生效权限。
    [HttpPost("roles/{id:int}/permissions"), Need("role.grant")]
    public void SetPermissions(int id, Grant input)
    {
        var role = db.One("SELECT Name FROM Roles WHERE Id=@id", new { id });
        db.Execute("DELETE RolePermissions WHERE RoleId=@id", new { id });
        foreach (var point in input.Ids.Distinct())
            db.Execute("INSERT RolePermissions(RoleId,PermissionId) VALUES(@id,@point)", new { id, point });
        CheckAdministration();
        actor.Log("分配权限", role.Text("Name"), "权限点 ID " + string.Join(",", input.Ids));
    }

    // 防止误操作导致整个系统无法再授权。判断依据是权限集合，与角色名称无关。
    private void CheckAdministration()
    {
        Ensure(db.Number("""
            SELECT COUNT(*) FROM Users u WHERE u.Enabled=1 AND
            (SELECT COUNT(*) FROM UserPermissions p WHERE p.UserId=u.Id AND Code IN ('user.assign','role.grant'))=2
            """) > 0, "至少保留一个同时拥有用户授权和角色授权的可用账号");
    }

    [HttpGet("permissions"), Need("permission.manage", "role.grant", "role.manage")]
    public object Points() => db.Query("SELECT * FROM Permissions ORDER BY Id");

    // 内置权限代码与接口的 Need 声明对应。自定义权限点可以分配给角色，业务代码引用它后才有实际效果。
    [HttpPost("permissions/{id:int}"), Need("permission.manage")]
    public object Permission(int id, PermissionEdit input)
    {
        var code = Field(input.Code, "权限代码", 64);
        Ensure(Regex.IsMatch(code, @"^[a-z][a-z0-9_.-]*$"), "代码需以小写字母开头，仅使用小写字母、数字、点、横线或下划线", 400);
        var args = new { id, code, name = Field(input.Name, "权限名称", 60) };
        if (id == 0) id = db.Number("INSERT Permissions(Code,Name) OUTPUT inserted.Id VALUES(@code,@name)", args);
        else Ensure(db.Execute("UPDATE Permissions SET Name=@name,Code=@code WHERE Id=@id AND (BuiltIn=0 OR Code=@code)", args) == 1,
            "系统权限点的代码不可变更");
        actor.Log("保存权限点", code, args.name);
        return new { id };
    }

    [HttpPost("permissions/{id:int}/delete"), Need("permission.manage")]
    public void DeletePermission(int id)
    {
        Ensure(db.Execute("DELETE Permissions WHERE Id=@id AND BuiltIn=0", new { id }) == 1, "内置权限点不能删除");
        actor.Log("删除权限点", $"权限点 #{id}");
    }

    [HttpGet("logs"), Need("audit.read")]
    public object Logs() => db.Query("""
        SELECT a.*,u.Number,u.Name FROM AuditLog a JOIN Users u ON u.Id=a.ActorId ORDER BY a.Id DESC
        """);
}
