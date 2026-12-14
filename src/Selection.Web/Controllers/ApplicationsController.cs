namespace Selection.Controllers;

[ApiController, Route("api")]
public class ApplicationsController(EnrollmentService service) : ControllerBase
{
    [HttpGet("mine"), Need("apply.own")]
    public object Mine() => service.Mine();

    [HttpGet("topics/{id:int}/roster"), Need("topic.guide")]
    public object List(int id) => service.Roster(id);

    [HttpGet("students"), Need("topic.guide")]
    public object Students(int batchId) => service.Students(batchId);

    [HttpPost("topics/{id:int}/apply"), Need("apply.own"), RequestSizeLimit(7500000)]
    public object Submit(int id, ApplicationEdit input) => new { id = service.Submit(id, input) };

    [HttpPost("applications/{id:int}/edit"), Need("apply.own"), RequestSizeLimit(7500000)]
    public void Update(int id, ApplicationEdit input) => service.Update(id, input);

    [HttpGet("applications/{id:int}/file"), Need("apply.own", "topic.guide")]
    public IActionResult Download(int id)
    {
        var row = service.Download(id);
        return File((byte[])row["Content"]!, "application/octet-stream", row.Text("FileName"));
    }

    [HttpPost("applications/{id:int}/withdraw"), Need("apply.own")]
    public void Withdraw(int id) => service.Update(id, null);

    [HttpPost("applications/{id:int}/review"), Need("review.decide")]
    public void Decide(int id, Decision input) => service.Review(id, input);

    [HttpPost("applications/{id:int}/exit"), Need("review.exit")]
    public void Exit(int id, ReasonInput input) => service.Release(id, input, false);

    [HttpPost("applications/{id:int}/revoke"), Need("result.revoke")]
    public void Revoke(int id, ReasonInput input) => service.Release(id, input, true);
}
