namespace Selection.Controllers;

/// <summary>
/// 批次管理和结果发布分别要求 batch.manage 和 result.publish，可将两项工作分配给不同角色。
/// </summary>
[ApiController, Route("api/batches")]
public class BatchesController(Database db, Actor actor) : ControllerBase
{
    [HttpPost("{id:int}"), Need("batch.manage")]
    public object Save(int id, BatchEdit input)
    {
        Ensure(input.SchoolYear is >= 2000 and <= 2199 && input.MaxChoices is >= 1 and <= 50,
            "学年范围为 2000 至 2199，志愿上限为 1 至 50", 400);
        Ensure(input.ApplyStart < input.ApplyEnd && input.ReviewStart < input.ReviewEnd &&
            input.ApplyStart <= input.ReviewStart && input.ApplyEnd <= input.ReviewEnd,
            "起始时间须早于结束时间，审核开始和结束时间分别不得早于报名开始和结束时间", 400);
        var args = new
        {
            id,
            input.SchoolYear,
            input.ApplyStart,
            input.ApplyEnd,
            input.ReviewStart,
            input.ReviewEnd,
            input.MaxChoices,
            input.IsOpen
        };
        if (id == 0)
            id = db.Number("""
                INSERT Batches(SchoolYear,ApplyStart,ApplyEnd,ReviewStart,ReviewEnd,MaxChoices,IsOpen)
                OUTPUT inserted.Id VALUES(@SchoolYear,@ApplyStart,@ApplyEnd,@ReviewStart,@ReviewEnd,@MaxChoices,@IsOpen)
                """, args);
        else
        {
            Ensure(db.Number("""
                SELECT COALESCE(MAX(n),0) FROM (SELECT COUNT(*) n FROM Applications a JOIN Topics t ON t.Id=a.TopicId
                WHERE t.BatchId=@id AND a.State IN ('Pending','Invalid','Accepted') GROUP BY a.StudentId) counts
                """, args) <= input.MaxChoices, "上限低于现有志愿数，不能保存");
            Ensure(db.Execute("""
                UPDATE Batches SET SchoolYear=@SchoolYear,ApplyStart=@ApplyStart,ApplyEnd=@ApplyEnd,
                  ReviewStart=@ReviewStart,ReviewEnd=@ReviewEnd,MaxChoices=@MaxChoices,IsOpen=@IsOpen
                WHERE Id=@id AND PublishedAt IS NULL
                """, args) == 1, "批次不存在或结果已公布");
        }
        actor.Log("配置批次", $"批次 #{id}", $"{input.SchoolYear} 学年，志愿上限 {input.MaxChoices}，开放 {input.IsOpen}");
        return new { id };
    }

    [HttpPost("{id:int}/toggle"), Need("batch.manage")]
    public void Toggle(int id, Toggle input)
    {
        Ensure(db.Execute("UPDATE Batches SET IsOpen=@Enabled WHERE Id=@id AND PublishedAt IS NULL", new { id, input.Enabled }) == 1,
            "批次不存在或结果已公布");
        actor.Log(input.Enabled ? "开放批次" : "关闭批次", $"批次 #{id}");
    }

    [HttpPost("{id:int}/delete"), Need("batch.manage")]
    public void Delete(int id)
    {
        Ensure(db.Execute("""
            DELETE Batches WHERE Id=@id AND PublishedAt IS NULL AND NOT EXISTS(SELECT 1 FROM Topics WHERE BatchId=@id)
            """, new { id }) == 1, "只能删除尚未创建课题且未公布结果的批次");
        actor.Log("删除空批次", $"批次 #{id}");
    }

    [HttpPost("{id:int}/publish"), Need("result.publish")]
    public void Publish(int id)
    {
        var args = new { id, now = Database.Now, uid = actor.Id };
        Ensure(db.Execute("""
            UPDATE Batches SET PublishedAt=@now,IsOpen=0 WHERE Id=@id AND PublishedAt IS NULL AND ReviewEnd<=@now
            """, args) == 1, "审核期尚未结束或结果已公布");
        db.Execute("""
            UPDATE a SET State='Rejected',Reason=N'批次结束，未获录取',ChangedBy=@uid,ChangedAt=@now
            FROM Applications a JOIN Topics t ON t.Id=a.TopicId WHERE t.BatchId=@id AND a.State='Pending';
            UPDATE i SET State='Cancelled',HandledAt=@now FROM Invitations i
            JOIN Topics t ON t.Id=i.TopicId WHERE t.BatchId=@id AND i.State='Pending';
            """, args);
        actor.Log("统一公布录取结果", $"批次 #{id}");
    }
}
