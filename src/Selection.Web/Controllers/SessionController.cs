using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;

namespace Selection.Controllers;

[ApiController, Route("api")]
public class SessionController(Database db, Actor actor, PasswordHasher<string> hasher) : ControllerBase
{
    [HttpGet("mode"), AllowAnonymous]
    public object Mode() => new { demo = HttpContext.RequestServices.GetRequiredService<IConfiguration>().GetValue<bool>("Database:SeedDemo") };

    [HttpPost("login"), AllowAnonymous, EnableRateLimiting("login")]
    public async Task<object> Login(Credentials input)
    {
        string number = Field(input.Number, "账号", 32);
        var row = db.Query("SELECT Id,Stamp,PasswordHash FROM Users WHERE Number=@number AND Enabled=1", new { number }).SingleOrDefault();
        if (input.Password.Length > 100 || row == null ||
            hasher.VerifyHashedPassword(number, row.Text("PasswordHash"), input.Password) == PasswordVerificationResult.Failed)
            throw new Rule("账号或密码错误，或账号已停用", 401);
        var identity = new ClaimsIdentity(new[] {
            new Claim(ClaimTypes.NameIdentifier,row.Text("Id")), new Claim("stamp",row.Text("Stamp"))
        }, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(new ClaimsPrincipal(identity));
        db.Execute("INSERT AuditLog(ActorId,Action,Target) VALUES(@id,N'登录',@number)", new { id = row.Int("Id"), number });
        return new { ok = true };
    }

    [HttpPost("logout")]
    public async Task Logout()
    {
        actor.Log("退出登录", actor.Profile.Text("Number"));
        await HttpContext.SignOutAsync();
    }

    [HttpPost("password")]
    public async Task ChangePassword(PasswordChange input)
    {
        Password(input.Password);
        var user = db.One("SELECT Number,PasswordHash FROM Users WHERE Id=@Id", new { actor.Id });
        var number = user.Text("Number");
        Ensure(input.OldPassword.Length <= 100 &&
            hasher.VerifyHashedPassword(number, user.Text("PasswordHash"), input.OldPassword) != PasswordVerificationResult.Failed,
            "原密码不正确", 400);
        Ensure(input.Password != input.OldPassword, "新密码不能与原密码相同", 400);
        db.Execute("UPDATE Users SET PasswordHash=@hash, Stamp=NEWID() WHERE Id=@Id",
            new { actor.Id, hash = hasher.HashPassword(number, input.Password) });
        actor.Log("修改密码", number);
        await HttpContext.SignOutAsync();
    }

    [HttpGet("session")]
    public object Session() => new
    {
        user = actor.Profile,
        rights = actor.Rights,
        now = Database.Now,
        batches = db.Query("SELECT * FROM Batches ORDER BY SchoolYear DESC"),
        demo = HttpContext.RequestServices.GetRequiredService<IConfiguration>().GetValue<bool>("Database:SeedDemo")
    };
}
