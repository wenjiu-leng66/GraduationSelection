using System.Text.Json;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Selection;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddScoped<Database>();
builder.Services.AddScoped<Actor>();
builder.Services.AddScoped<TopicService>();
builder.Services.AddScoped<EnrollmentService>();
builder.Services.AddScoped<ReportService>();
builder.Services.AddScoped<PasswordHasher<string>>();
builder.Services.Configure<PasswordHasherOptions>(x => x.IterationCount = 120_000);
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o =>
{
    o.Cookie.Name = "GraduationSelection.Auth";
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Strict;
    o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    o.ExpireTimeSpan = TimeSpan.FromHours(8);
    o.SlidingExpiration = false;
});
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = 429;
    options.AddPolicy("login", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "local",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 40, Window = TimeSpan.FromMinutes(1) }));
});
builder.Services.AddControllers(o => o.Filters.Add<AccessFilter>())
    .AddJsonOptions(o => o.JsonSerializerOptions.DictionaryKeyPolicy = JsonNamingPolicy.CamelCase)
    .ConfigureApiBehaviorOptions(o => o.InvalidModelStateResponseFactory = _ =>
        new BadRequestObjectResult(new { message = "请检查必填项、日期和数字格式" }));

var app = builder.Build();
using (var scope = app.Services.CreateScope())
    scope.ServiceProvider.GetRequiredService<Database>().Initialize();

app.Use(async (http, next) =>
{
    var headers = http.Response.Headers;
    headers["X-Content-Type-Options"] = "nosniff";
    headers["Content-Security-Policy"] = "default-src 'self'; frame-ancestors 'none'; base-uri 'none'; object-src 'none'; form-action 'self'";
    headers["Referrer-Policy"] = "no-referrer";
    headers.CacheControl = "no-store";
    try { await next(); }
    catch (Exception ex) when (!http.Response.HasStarted)
    {
        var (status, message) = ex switch
        {
            Rule r => (r.Status, r.Message),
            SqlException { Number: 2601 or 2627 } => (409, "记录已存在，请检查重复的账号、学年、授权或报名"),
            SqlException { Number: 547 } => (409, "记录已被引用或不符合数据约束"),
            BadHttpRequestException b => (b.StatusCode, "请求格式或大小不符合要求"),
            _ => (500, "服务暂时不可用，请稍后重试")
        };
        if (status == 500) app.Logger.LogError(ex, "处理请求失败 {Path}", http.Request.Path);
        http.Response.StatusCode = status;
        await http.Response.WriteAsJsonAsync(new { message });
    }
});
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.MapControllers();
app.Run();
