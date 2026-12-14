namespace Selection.Services;

/// <summary>
/// 汇总双选结果。统计未匹配学生时，依据用户是否拥有 apply.own 权限确定候选人，角色改名不影响查询。
/// </summary>
public sealed class ReportService(Database db, Actor actor)
{
    public List<Row> Matches(int batchId) => db.Query("""
        SELECT a.Id,a.StudentId,a.StudentNumber,a.StudentName,a.StudentMajor,a.Title,a.Teachers,a.ChangedAt
        FROM ApplicationInfo a WHERE a.BatchId=@batchId AND a.State='Accepted' ORDER BY a.StudentNumber
        """, new { batchId });

    public List<Row> Missing(int batchId) => db.Query("""
        SELECT u.Id,u.Number AS StudentNumber,u.Name AS StudentName,u.Major AS StudentMajor
        FROM Users u JOIN UserPermissions p ON p.UserId=u.Id AND p.Code='apply.own'
        WHERE u.Enabled=1 AND NOT EXISTS(SELECT 1 FROM Applications a JOIN Topics t ON t.Id=a.TopicId
          WHERE a.StudentId=u.Id AND a.State='Accepted' AND t.BatchId=@batchId) ORDER BY u.Number
        """, new { batchId });

    public object Statistics(int batchId) => new
    {
        topics = db.Number("SELECT COUNT(*) FROM Topics WHERE BatchId=@batchId AND State<>'Withdrawn'", new { batchId }),
        applications = db.Number("""
            SELECT COUNT(*) FROM Applications a JOIN Topics t ON t.Id=a.TopicId WHERE t.BatchId=@batchId
            """, new { batchId }),
        matches = Matches(batchId),
        missing = Missing(batchId)
    };

    public object Exits(int batchId) => db.Query("""
        SELECT Id,StudentName,StudentNumber,Title,OperatorName,OperatorNumber,ChangedAt,Reason,State
        FROM ApplicationInfo WHERE BatchId=@batchId AND State IN ('Exited','Revoked') ORDER BY ChangedAt DESC
        """, new { batchId });

    public byte[] Export(int batchId)
    {
        int year = db.One("SELECT SchoolYear FROM Batches WHERE Id=@batchId", new { batchId }).Int("SchoolYear");
        var lines = new List<string[]> { new[] { "学年", "学号", "姓名", "专业", "录取状态", "课题", "指导教师" } };
        foreach (var student in Matches(batchId).Concat(Missing(batchId)))
        {
            bool admitted = student.ContainsKey("Title");
            lines.Add([year.ToString(),student.Text("StudentNumber"),student.Text("StudentName"),student.Text("StudentMajor"),
                admitted?"已录取":"未匹配",admitted?student.Text("Title"):"",admitted?student.Text("Teachers"):""]);
        }
        actor.Log("导出名单", $"批次 #{batchId}", $"{lines.Count - 1} 人");
        return Workbook.Create(lines);
    }
}
