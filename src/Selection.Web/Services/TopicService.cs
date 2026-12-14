namespace Selection.Services;

/// <summary>
/// 核验课题级数据权限。Guides 查询当前用户是否指导该题，ForGuide 按操作要求进一步检查主指导身份。
/// </summary>
public sealed class TopicService(Database db, Actor actor)
{
    public List<Row> List(int batchId, bool mine)
    {
        // 未获全院浏览授权时，从查询开始就只返回当前指导范围。
        bool all = !mine && actor.Can("catalog.read");
        return db.Query("""
            SELECT t.*,m.IsLead FROM TopicInfo t
            LEFT JOIN Guides m ON m.TopicId=t.Id AND m.UserId=@uid
            WHERE t.BatchId=@batchId AND (@all=1 OR m.UserId IS NOT NULL)
              AND (t.State<>'Withdrawn' OR m.UserId IS NOT NULL OR @history=1)
            ORDER BY t.Id DESC
            """, new { batchId, all, uid = actor.Id, history = actor.Can("batch.manage") });
    }

    // Guides 视图只含主指导和已接受邀请的联指。查询必须同时匹配课题 ID 和当前用户 ID。
    public bool Guides(int id) => db.Number("SELECT COUNT(*) FROM Guides WHERE TopicId=@id AND UserId=@uid",
        new { id, uid = actor.Id }) > 0;

    public Row ForGuide(int id, bool leadOnly = false)
    {
        // [RBAC-范围] 即使持有 review.decide，非本题指导教师仍会在这里被拒绝并返回 403。
        Allow(Guides(id));
        var topic = db.One("SELECT * FROM TopicInfo WHERE Id=@id", new { id });
        // 审核允许本题任一指导教师操作。移交等操作传入 leadOnly=true，只有主指导可继续。
        Allow(!leadOnly || topic.Int("LeadId") == actor.Id);
        return topic;
    }

    public static void Active(Row t)
    {
        Ensure(t.Text("State") != "Withdrawn", "课题已撤回");
        Ensure(t["PublishedAt"] == null, "该批次结果已公布");
    }

    public int Save(int id, TopicEdit input)
    {
        var fields = new
        {
            id,
            uid = actor.Id,
            input.BatchId,
            input.Capacity,
            title = Field(input.Title, "题目", 100),
            intro = Field(input.Intro, "简介", 2000),
            major = Field(input.Major, "面向专业", 80),
            requirements = Field(input.Requirements, "学生要求", 1000)
        };
        Ensure(input.Capacity is >= 1 and <= 9999, "名额应为 1 至 9999 的整数", 400);
        if (id == 0)
        {
            Allow(actor.Can("topic.publish") && actor.Can("topic.guide"));
            var b = db.One("SELECT * FROM Batches WHERE Id=@BatchId", fields);
            Ensure(b["PublishedAt"] == null && Database.Now < b.Date("ApplyEnd"), "已过报名截止时间，不能发布课题");
            id = db.Number("""
                INSERT Topics(BatchId,LeadId,Title,Intro,Requirements,Major,Capacity) OUTPUT inserted.Id
                VALUES(@BatchId,@uid,@title,@intro,@requirements,@major,@Capacity)
                """, fields);
            actor.Log("发布课题", $"课题 #{id}", fields.title);
        }
        else
        {
            Allow(actor.Can("topic.manage"));
            var t = ForGuide(id, true);
            Active(t);
            Ensure(t.Int("BatchId") == input.BatchId, "课题不能跨批次移动");
            Ensure(t.Int("Accepted") == 0, "已有学生录取，不能编辑课题");
            db.Execute("""
                UPDATE Topics SET Title=@title,Intro=@intro,Requirements=@requirements,
                    Major=@major,Capacity=@Capacity WHERE Id=@id
                """, fields);
            actor.Log("编辑课题", $"课题 #{id}", fields.title);
        }
        return id;
    }

    public void ChangeState(int id, string action, ReasonInput input)
    {
        var t = ForGuide(id, true);
        Active(t);
        var reason = Field(input.Reason, "撤回原因", 500, action == "withdraw");
        var args = new { id, uid = actor.Id, now = Database.Now, reason };
        switch (action)
        {
            case "withdraw":
                Ensure(t.Int("Accepted") == 0, "已有学生录取，不能撤回课题");
                db.Execute("""
                    UPDATE Topics SET State='Withdrawn' WHERE Id=@id;
                    UPDATE Applications SET State='Rejected',Reason=N'课题已撤回',InvalidatedBy=NULL,
                      ChangedAt=@now,ChangedBy=@uid WHERE TopicId=@id AND State IN ('Pending','Invalid');
                    UPDATE Invitations SET State='Cancelled',HandledAt=@now WHERE TopicId=@id AND State='Pending';
                    """, args);
                actor.Log("撤回课题", $"课题 #{id}", reason);
                break;
            case "close":
            case "open":
                bool close = action == "close";
                Ensure(t.Text("State") == (close ? "Open" : "Closed"), "课题状态已变化，请刷新");
                db.Execute("UPDATE Topics SET State=@state WHERE Id=@id", new { id, state = close ? "Closed" : "Open" });
                actor.Log(close ? "提前关闭报名" : "重新开放报名", $"课题 #{id}");
                break;
            default: throw new Rule("操作不存在", 404);
        }
    }

    public object Team(int id)
    {
        ForGuide(id);
        return db.Query("""
            SELECT u.Id,u.Name,u.Number,g.IsLead FROM Guides g JOIN Users u ON u.Id=g.UserId
            WHERE g.TopicId=@id ORDER BY g.IsLead DESC,u.Id
            """, new { id });
    }

    public object FindTeachers(int id, string? q)
    {
        ForGuide(id, true);
        return db.Query("""
            SELECT u.Id,u.Number,u.Name,u.Major FROM Users u WHERE u.Enabled=1
            AND (@q=N'' OR CHARINDEX(@q,u.Name)>0 OR CHARINDEX(@q,u.Number)>0)
            AND 2=(SELECT COUNT(*) FROM UserPermissions WHERE UserId=u.Id AND Code IN ('team.join','topic.guide'))
            AND NOT EXISTS(SELECT 1 FROM Guides WHERE TopicId=@id AND UserId=u.Id)
            AND NOT EXISTS(SELECT 1 FROM Invitations i WHERE i.TopicId=@id AND i.TeacherId=u.Id AND State='Pending')
            ORDER BY u.Number
            """, new { id, q = Field(q, "查询词", 80, false) });
    }

    public void Invite(int id, int teacherId)
    {
        var t = ForGuide(id, true);
        Active(t);
        Ensure(teacherId != actor.Id, "不能邀请自己");
        var args = new { id, uid = actor.Id, teacherId };
        Ensure(db.Number("""
            SELECT COUNT(*) FROM Users u JOIN UserPermissions p ON p.UserId=u.Id
            WHERE u.Id=@teacherId AND Enabled=1 AND Code IN ('team.join','topic.guide')
            """, args) == 2, "对方没有联合指导权限或账号已停用");
        db.Execute("INSERT Invitations(TopicId,SenderId,TeacherId) VALUES(@id,@uid,@teacherId)", args);
        actor.Log("邀请联合指导", $"课题 #{id}", $"受邀账号 #{teacherId}");
    }

    public object Inbox() => db.Query("""
        SELECT i.*,t.Title,t.BatchId,t.PublishedAt,u.Name AS SenderName FROM Invitations i
        JOIN TopicInfo t ON t.Id=i.TopicId JOIN Users u ON u.Id=i.SenderId
        WHERE i.TeacherId=@uid ORDER BY i.Id DESC
        """, new { uid = actor.Id });

    public void Respond(int id, bool accept)
    {
        var args = new { id, uid = actor.Id, now = Database.Now, state = accept ? "Accepted" : "Declined" };
        var i = db.One("""
            SELECT i.TeacherId,i.State AS InvitationState,t.State,t.PublishedAt,t.LeadId
            FROM Invitations i JOIN TopicInfo t ON t.Id=i.TopicId WHERE i.Id=@id
            """, args);
        Allow(i.Int("TeacherId") == actor.Id && (!accept || actor.Can("topic.guide")));
        Active(i);
        Ensure(i.Text("InvitationState") == "Pending" && i.Int("LeadId") != actor.Id, "邀请已失效");
        db.Execute("UPDATE Invitations SET State=@state,HandledAt=@now WHERE Id=@id", args);
        actor.Log(accept ? "接受联合指导" : "拒绝联合指导", $"邀请 #{id}");
    }

    public void Membership(int id, string action, int teacherId)
    {
        bool leave = action == "leave";
        Allow(leave ? actor.Can("team.join") && actor.Id == teacherId : actor.Can("team.manage"));
        var t = ForGuide(id, !leave);
        Active(t);
        Ensure(t.Int("LeadId") != teacherId, "主指导不能直接退出，请先移交");
        string state = action switch
        {
            "leave" => "Left",
            "remove" => "Removed",
            "transfer" => "Promoted",
            _ => throw new Rule("操作不存在", 404)
        };
        var args = new { id, teacherId, state, now = Database.Now, uid = actor.Id };
        Ensure(db.Execute("""
            UPDATE Invitations SET State=@state,HandledAt=@now
            WHERE TopicId=@id AND TeacherId=@teacherId AND State='Accepted'
            """, args) == 1, "该教师不再是本题联指");
        if (action == "transfer")
        {
            Ensure(db.Number("""
                SELECT COUNT(*) FROM Users u JOIN UserPermissions p ON p.UserId=u.Id
                WHERE u.Id=@teacherId AND Enabled=1 AND Code IN ('topic.guide','team.manage','topic.manage')
                """, args) == 3, "接任人缺少主指导管理权限");
            // LeadId 始终非空。原主指导在同一事务中转为联指。
            db.Execute("""
                UPDATE Topics SET LeadId=@teacherId WHERE Id=@id;
                INSERT Invitations(TopicId,SenderId,TeacherId,State,HandledAt)
                VALUES(@id,@teacherId,@uid,'Accepted',@now);
                """, args);
        }
        actor.Log(leave ? "退出联合指导" : action == "transfer" ? "移交主指导" : "移除联指", $"课题 #{id}", $"账号 #{teacherId}");
    }
}
