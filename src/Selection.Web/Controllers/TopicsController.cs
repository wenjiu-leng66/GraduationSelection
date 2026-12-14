namespace Selection.Controllers;

/// <summary>
/// 课题与联合指导接口。Need 检查能否进入动作，TopicService 根据具体操作区分主指导、联指和受邀人。
/// </summary>
[ApiController, Route("api")]
public class TopicsController(TopicService topics) : ControllerBase
{
    [HttpGet("topics"), Need("catalog.read", "topic.guide")]
    public object List(int batchId, bool mine = false) => topics.List(batchId, mine);

    [HttpPost("topics/{id:int}"), Need("topic.publish", "topic.manage")]
    public object Save(int id, TopicEdit input) => new { id = topics.Save(id, input) };

    [HttpPost("topics/{id:int}/state/{actionName}"), Need("topic.manage")]
    public void State(int id, string actionName, ReasonInput input) => topics.ChangeState(id, actionName, input);

    [HttpGet("topics/{id:int}/team"), Need("topic.guide")]
    public object Team(int id) => topics.Team(id);

    [HttpGet("topics/{id:int}/teachers"), Need("team.manage")]
    public object Teachers(int id, string? q = null) => topics.FindTeachers(id, q);

    [HttpPost("topics/{id:int}/invite"), Need("team.manage")]
    public void Invite(int id, TeacherInput input) => topics.Invite(id, input.TeacherId);

    [HttpGet("invitations"), Need("team.join")]
    public object Inbox() => topics.Inbox();

    [HttpPost("invitations/{id:int}"), Need("team.join")]
    public void Reply(int id, Reply input) => topics.Respond(id, input.Accept);

    [HttpPost("topics/{id:int}/team/{operation}"), Need("team.manage", "team.join")]
    public void TeamAction(int id, string operation, TeacherInput input) => topics.Membership(id, operation, input.TeacherId);
}
