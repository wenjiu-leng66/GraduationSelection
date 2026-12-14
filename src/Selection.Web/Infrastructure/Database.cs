using System.Data;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

namespace Selection.Infrastructure;

public sealed class Row() : Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
{
    public int Int(string key) => Convert.ToInt32(this[key]);
    public bool Flag(string key) => Convert.ToBoolean(this[key]);
    public string Text(string key) => this[key]?.ToString() ?? "";
    public DateTime Date(string key) => (DateTime)this[key]!;
}

// 每次 HTTP 请求一个连接。SQL 标识符来自程序常量，业务数据全部绑定为参数。
/// <summary>
/// 为一个请求提供数据库连接和事务。受保护的写请求先取得事务锁，再读取权限并写入业务数据。
/// </summary>
public sealed class Database(IConfiguration config) : IDisposable
{
    private readonly SqlConnection connection = new(config.GetConnectionString("Selection"));
    private SqlTransaction? transaction;
    public static DateTime Now => DateTime.SpecifyKind(DateTime.UtcNow.AddHours(8), DateTimeKind.Unspecified);

    private SqlCommand Command(string sql, object? args)
    {
        if (connection.State != ConnectionState.Open) connection.Open();
        var cmd = new SqlCommand(sql, connection, transaction);
        if (args == null) return cmd;
        foreach (var prop in args.GetType().GetProperties())
        {
            var value = prop.GetValue(args);
            var param = cmd.Parameters.AddWithValue("@" + prop.Name, value ?? DBNull.Value);
            if (value is DateTime) param.SqlDbType = SqlDbType.DateTime2;
        }
        return cmd;
    }

    public List<Row> Query(string sql, object? args = null)
    {
        using var cmd = Command(sql, args);
        using var reader = cmd.ExecuteReader();
        List<Row> rows = [];
        while (reader.Read())
        {
            var row = new Row();
            for (int i = 0; i < reader.FieldCount; i++)
                row.Add(reader.GetName(i), reader.IsDBNull(i) ? null : reader.GetValue(i));
            rows.Add(row);
        }
        return rows;
    }

    public Row One(string sql, object? args = null) =>
        Query(sql, args).FirstOrDefault() ?? throw new Rule("记录不存在或已被删除", 404);

    public int Number(string sql, object? args = null)
    {
        using var cmd = Command(sql, args);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    public int Execute(string sql, object? args = null)
    {
        using var cmd = Command(sql, args);
        return cmd.ExecuteNonQuery();
    }

    public void BeginWrite()
    {
        if (connection.State != ConnectionState.Open) connection.Open();
        transaction = connection.BeginTransaction(IsolationLevel.ReadCommitted);
        // 锁由 SQL Server 持有，跨连接、跨应用实例。写请求始终先取同一资源，避免反向加锁。
        var rc = Number("""
            DECLARE @r int;
            EXEC @r=sys.sp_getapplock @Resource=N'Selection.Write', @LockMode='Exclusive',
                @LockOwner='Transaction', @LockTimeout=10000;
            SELECT @r;
            """);
        if (rc < 0) throw new Rule("其他操作正在提交，请稍后重试", 409);
    }

    public void Commit()
    {
        transaction!.Commit();
        transaction.Dispose();
        transaction = null;
    }

    public void Dispose()
    {
        // 写请求若因权限不足提前抛出异常，未提交的事务在请求结束时释放并回滚，同时解除事务锁。
        transaction?.Dispose(); // 异常路径回滚
        connection.Dispose();
    }

    public void Initialize()
    {
        if (!config.GetValue<bool>("Database:Initialize")) return;
        var builder = new SqlConnectionStringBuilder(connection.ConnectionString);
        string dbName = builder.InitialCatalog;
        if (!Regex.IsMatch(dbName, @"^GraduationSelection[A-Za-z0-9_]{0,64}$"))
            throw new InvalidOperationException("自动建库只支持 GraduationSelection 前缀。已有库请关闭 Database:Initialize。");
        builder.InitialCatalog = "master";
        using (var master = new SqlConnection(builder.ConnectionString))
        {
            master.Open();
            using var create = new SqlCommand("IF DB_ID(@name) IS NULL EXEC(N'CREATE DATABASE '+@quoted)", master);
            create.Parameters.AddWithValue("@name", dbName);
            create.Parameters.AddWithValue("@quoted", "[" + dbName + "]");
            create.ExecuteNonQuery();
        }
        BeginWrite();
        if (Number("SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped=0") == 0)
        {
            RunScript("01-schema.sql");
            if (config.GetValue<bool>("Database:SeedDemo")) RunScript("02-seed.sql");
        }
        else if (Number("SELECT COUNT(*) FROM sys.tables WHERE object_id=OBJECT_ID('dbo.Applications')") == 0)
            throw new InvalidOperationException("目标库已有其他表，初始化已停止。请使用独立空库。");
        Commit();
    }

    private void RunScript(string name)
    {
        var assembly = typeof(Database).Assembly;
        var path = assembly.GetManifestResourceNames().Single(n => n.EndsWith(name, StringComparison.Ordinal));
        using var reader = new StreamReader(assembly.GetManifestResourceStream(path)!);
        foreach (var sql in Regex.Split(reader.ReadToEnd(), @"(?im)^\s*GO\s*$"))
            if (!string.IsNullOrWhiteSpace(sql)) Execute(sql);
    }
}
