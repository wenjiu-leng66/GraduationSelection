namespace Selection.Controllers;

[ApiController, Route("api")]
public class ReportsController(ReportService reports) : ControllerBase
{
    [HttpGet("reports"), Need("report.read")]
    public object Reports(int batchId) => reports.Statistics(batchId);

    [HttpGet("matches"), Need("result.revoke", "report.read")]
    public object Matches(int batchId) => reports.Matches(batchId);

    [HttpGet("exits"), Need("exit.read")]
    public object Exits(int batchId) => reports.Exits(batchId);

    [HttpGet("export"), Need("report.export")]
    public IActionResult Export(int batchId) => File(reports.Export(batchId),
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "毕设双选名单.xlsx");
}
