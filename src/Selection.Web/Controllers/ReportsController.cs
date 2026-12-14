namespace Selection.Controllers;

/// <summary>
/// 查询、异常处理和导出分别授权。仅获授 report.read 时可以查看统计，导出还需 report.export。
/// </summary>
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
