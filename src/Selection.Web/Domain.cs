global using Selection.Infrastructure;
global using Selection.Services;
global using Microsoft.AspNetCore.Mvc;
global using static Selection.Check;

namespace Selection;

public sealed class Rule(string message, int status = 400) : Exception(message)
{
    public int Status => status;
}

public static class Check
{
    public static void Ensure(bool ok, string reason, int status = 409)
    {
        if (!ok) throw new Rule(reason, status);
    }
    public static void Allow(bool ok) => Ensure(ok, "没有此项操作权限或不在本课题指导团队中", 403);
    public static string Field(string? value, string label, int max, bool required = true)
    {
        string s = (value ?? "").Trim();
        Ensure(!required || s.Length > 0, $"请填写{label}", 400);
        Ensure(s.Length <= max, $"{label}不能超过 {max} 个字符", 400);
        return s;
    }
    public static void Password(string value) =>
        Ensure(value.Length is >= 8 and <= 100, "密码长度应为 8 至 100 个字符", 400);
}

public record Credentials(string Number, string Password);
public record PasswordChange(string OldPassword, string Password);
public record Reset(string Password);
public record Account(string Number, string Name, string? Major, string Password, int[]? RoleIds);
public record Toggle(bool Enabled);
public record RoleEdit(string Name, string? Note);
public record Grant(int[] Ids);
public record PermissionEdit(string Code, string Name);
public record BatchEdit(int SchoolYear, DateTime ApplyStart, DateTime ApplyEnd,
    DateTime ReviewStart, DateTime ReviewEnd, int MaxChoices, bool IsOpen);
public record TopicEdit(int BatchId, string Title, string Intro, string Requirements, string Major, int Capacity);
public record ReasonInput(string? Reason, bool Confirmed = false);
public record TeacherInput(int TeacherId);
public record Reply(bool Accept);
public record ApplicationEdit(string Statement, string? FileName = null, string? FileData = null, bool RemoveFile = false);
public record Decision(bool Accept, string? Reason);
