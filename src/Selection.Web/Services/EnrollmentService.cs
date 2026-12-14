namespace Selection.Services;

/// <summary>
/// 报名和审核的业务服务。处理本人报名、指导教师审核与退出等操作，并按记录核对访问范围。
/// </summary>
public sealed class EnrollmentService(Database db, Actor actor, TopicService topics)
{
    // 用当前登录用户的 ID 筛选，学生不能通过传入其他学号查看别人的报名。
    public object Mine() => db.Query("SELECT * FROM ApplicationInfo WHERE StudentId=@uid ORDER BY Id DESC",
        new { uid = actor.Id });

    public object Roster(int topicId)
    {
        topics.ForGuide(topicId);
        return db.Query("SELECT * FROM ApplicationInfo WHERE TopicId=@topicId ORDER BY Id DESC", new { topicId });
    }

    public object Students(int batchId) => db.Query("""
        SELECT a.*,g.IsLead FROM ApplicationInfo a JOIN Guides g ON g.TopicId=a.TopicId
        WHERE g.UserId=@uid AND a.BatchId=@batchId AND a.State='Accepted' ORDER BY a.Id DESC
        """, new { uid = actor.Id, batchId });

    private static void ApplyWindow(Row t)
    {
        TopicService.Active(t);
        var now = Database.Now;
        Ensure(t.Flag("IsOpen") && now >= t.Date("ApplyStart") && now < t.Date("ApplyEnd"), "当前不在报名开放期内");
    }

    public int Submit(int topicId, ApplicationEdit input)
    {
        var t = db.One("SELECT * FROM TopicInfo WHERE Id=@topicId", new { topicId });
        ApplyWindow(t);
        Ensure(t.Text("State") == "Open", "该课题已提前关闭报名");
        Ensure(t.Int("Accepted") < t.Int("Capacity"), "该课题名额已满");
        var args = new { topicId, uid = actor.Id, batchId = t.Int("BatchId"), statement = Field(input.Statement, "个人陈述", 2000) };
        Ensure(db.Number("SELECT COUNT(*) FROM Applications WHERE StudentId=@uid AND State='Accepted'", args) == 0,
            "你已被录取，不能再提交报名");
        Ensure(db.Number("SELECT COUNT(*) FROM Applications WHERE StudentId=@uid AND TopicId=@topicId", args) == 0,
            "已报名过该课题，不能重复报名");
        Ensure(db.Number("""
            SELECT COUNT(*) FROM Applications a JOIN Topics t ON t.Id=a.TopicId
            WHERE a.StudentId=@uid AND t.BatchId=@batchId AND a.State='Pending'
            """, args) < t.Int("MaxChoices"), "本批次志愿数已满，请先撤回一份待审核报名");
        int id = db.Number("""
            INSERT Applications(TopicId,StudentId,Statement,ChangedBy) OUTPUT inserted.Id
            VALUES(@topicId,@uid,@statement,@uid)
            """, args);
        Attachment(id, input);
        actor.Log("提交报名", $"报名 #{id}", $"课题 #{topicId}");
        return id;
    }

    private void Attachment(int id, ApplicationEdit input)
    {
        if (input.FileData == null && !input.RemoveFile) return;
        db.Execute("DELETE Attachments WHERE ApplicationId=@id", new { id });
        if (input.FileData == null) return;
        string name = Field(Path.GetFileName(input.FileName), "附件名", 120);
        Ensure(name.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) && input.FileData.Length <= 6990508,
            "请上传不超过 5 MB 的 PDF 文件", 400);
        byte[] data;
        try { data = Convert.FromBase64String(input.FileData); }
        catch (FormatException) { throw new Rule("附件编码有误"); }
        Ensure(data.Length <= 5 * 1024 * 1024 && data.AsSpan().StartsWith("%PDF-"u8), "文件不是有效的 PDF 格式或超过 5 MB", 400);
        db.Execute("INSERT Attachments(ApplicationId,FileName,Content) VALUES(@id,@name,@data)", new { id, name, data });
    }

    public Row Download(int id)
    {
        var a = db.One("SELECT StudentId,TopicId FROM Applications WHERE Id=@id", new { id });
        Allow((actor.Can("apply.own") && actor.Id == a.Int("StudentId")) ||
              (actor.Can("topic.guide") && topics.Guides(a.Int("TopicId"))));
        return db.One("SELECT FileName,Content FROM Attachments WHERE ApplicationId=@id", new { id });
    }

    public void Update(int id, ApplicationEdit? input)
    {
        var a = db.One("SELECT * FROM Applications WHERE Id=@id", new { id });
        Allow(a.Int("StudentId") == actor.Id);
        Ensure(a.Text("State") == "Pending", "仅可变更待审核的报名");
        var t = db.One("SELECT * FROM TopicInfo WHERE Id=@topic", new { topic = a.Int("TopicId") });
        ApplyWindow(t);
        if (input == null)
        {
            db.Execute("""
                UPDATE Applications SET State='Withdrawn',Reason=N'学生主动撤回',ChangedAt=@now,ChangedBy=@uid WHERE Id=@id
                """, new { id, now = Database.Now, uid = actor.Id });
            actor.Log("撤回报名", $"报名 #{id}");
        }
        else
        {
            db.Execute("UPDATE Applications SET Statement=@statement,ChangedAt=@now,ChangedBy=@uid WHERE Id=@id",
                new { id, statement = Field(input.Statement, "个人陈述", 2000), now = Database.Now, uid = actor.Id });
            Attachment(id, input);
            actor.Log("修改报名", $"报名 #{id}");
        }
    }

    // 通过接口权限检查后，从报名记录读取真实的 TopicId，交给 ForGuide 验证当前教师与课题的关系。
    public void Review(int id, Decision input)
    {
        var a = db.One("SELECT * FROM Applications WHERE Id=@id", new { id });
        // 此时用户有审核权限。若未参与本题指导，ForGuide 在任何审核写入发生前抛出 403。
        var t = topics.ForGuide(a.Int("TopicId"));
        TopicService.Active(t);
        var now = Database.Now;
        // 身份、权限和课题范围均满足后再检查审核期及报名状态。这些业务条件冲突时返回 409。
        Ensure(t.Flag("IsOpen") && now >= t.Date("ReviewStart") && now < t.Date("ReviewEnd"), "当前不在审核开放期内");
        Ensure(a.Text("State") == "Pending", "该报名已处理或失效，请刷新名单");
        var args = new
        {
            id,
            now,
            uid = actor.Id,
            student = a.Int("StudentId"),
            topic = a.Int("TopicId"),
            reason = Field(input.Reason, "审核理由", 500, false)
        };
        // 教师选择“不通过”是一次正常的审核决定，仍会写入业务记录。权限被拒绝时则执行不到这里。
        if (!input.Accept)
        {
            db.Execute("""
                UPDATE Applications SET State='Rejected',Reason=@reason,ChangedAt=@now,ChangedBy=@uid WHERE Id=@id
                """, args);
            actor.Log("审核不通过", $"报名 #{id}", args.reason);
            return;
        }

        // R5 / R7：已在 AccessFilter 中获取事务锁，至失效联动及日志写完才提交。
        Ensure(db.Number("SELECT COUNT(*) FROM Users WHERE Id=@student AND Enabled=1", args) == 1, "学生账号已停用");
        Ensure(db.Number("SELECT COUNT(*) FROM Applications WHERE StudentId=@student AND State='Accepted'", args) == 0,
            "该学生已被其他课题录取");
        Ensure(t.Int("Accepted") < t.Int("Capacity"), "课题名额已满，不能继续录取");
        db.Execute("""
            UPDATE Applications SET State='Accepted',Reason=NULL,ChangedAt=@now,ChangedBy=@uid WHERE Id=@id
            """, args);
        int count = db.Execute("""
            UPDATE Applications SET State='Invalid',Reason=N'已被其他课题录取',InvalidatedBy=@id,
                ChangedAt=@now,ChangedBy=@uid WHERE StudentId=@student AND State='Pending'
            """, args);
        actor.Log("审核通过", $"报名 #{id}", $"课题 #{args.topic}，其他 {count} 份待审核报名失效");
    }

    public void Release(int id, ReasonInput input, bool revoke)
    {
        var a = db.One("SELECT * FROM Applications WHERE Id=@id", new { id });
        if (!revoke) topics.ForGuide(a.Int("TopicId"));
        Ensure(a.Text("State") == "Accepted", "只能处理已录取的报名");
        Ensure(input.Confirmed, "请完成二次确认", 400);
        var args = new
        {
            id,
            uid = actor.Id,
            now = Database.Now,
            reason = Field(input.Reason, "办理理由", 500),
            state = revoke ? "Revoked" : "Exited"
        };
        db.Execute("""
            UPDATE Applications SET State=@state,Reason=@reason,ChangedAt=@now,ChangedBy=@uid WHERE Id=@id
            """, args);
        // 只恢复由这一笔录取导致的失效，已撤回、已拒绝和已公布批次不受影响。
        int restored = db.Execute("""
            UPDATE a SET State='Pending',Reason=NULL,InvalidatedBy=NULL,ChangedAt=@now,ChangedBy=@uid
            FROM Applications a JOIN Topics t ON t.Id=a.TopicId JOIN Batches b ON b.Id=t.BatchId
            WHERE a.InvalidatedBy=@id AND a.State='Invalid' AND t.State<>'Withdrawn' AND b.PublishedAt IS NULL
            """, args);
        actor.Log(revoke ? "撤销录取" : "办理退出", $"报名 #{id}", $"{args.reason}，恢复 {restored} 份志愿");
    }
}
