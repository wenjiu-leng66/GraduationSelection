# GraduationSelection · 知选

毕设报名管理系统 · ASP.NET Core 8 / SQL Server · 师生双选、联合指导与 RBAC0

[RBAC0 课堂检查定位（下载后可离线查看和打印）](docs/RBAC0-课堂检查定位.html)

[设计说明与状态机](docs/设计说明.md)　[8 分钟答辩演示](docs/答辩演示.md)　[测试记录](docs/测试记录.md)　[数据库脚本](database/)

学生可以在同一批次提交多份志愿。任一指导教师录取该生时，系统会在同一个事务中使其他待审核志愿失效。教师确认退出后，系统释放名额并恢复符合条件的志愿。管理员可维护时间窗口、授权、异常处理和录取统计。

![课题广场](docs/images/student.png)

## 1. 在 Windows 上运行

需要 .NET 8 SDK 或更高版本的 SDK、ASP.NET Core 8 运行时以及 SQL Server LocalDB（实例 `MSSQLLocalDB`）。首次还原依赖需要访问 NuGet。前端随 Web 进程启动，不需要 Node.js 或独立前端服务。

**最短路径**　双击 [Start.cmd](Start.cmd)，等待终端显示监听地址，再打开 [http://localhost:5288](http://localhost:5288)。关闭服务请按 Ctrl+C。也可从 Visual Studio 打开 [GraduationSelection.sln](GraduationSelection.sln)，选择 `Selection.Web` 作为启动项目后运行。

命令行方式，在仓库根目录执行以下命令。

```powershell
dotnet restore GraduationSelection.sln --locked-mode
dotnet build GraduationSelection.sln -c Release --no-restore
dotnet run --project src/Selection.Web -c Release --no-build --no-launch-profile --urls http://localhost:5288
```

首次启动自动在 `(localdb)\MSSQLLocalDB` 建立 `GraduationSelection` 项目库。只有空库才执行建表与种子脚本。默认库中有 3 个角色、21 个权限点、12 个虚构账号、9 个示例课题和 7 条报名记录。重启保留数据，不覆盖已有记录。

| 登录身份 | 账号 | 使用建议 |
|---|---|---|
| 管理员 | `admin` | 编辑批次、授权、查询退出与操作日志、导出名单 |
| 教师 | `T001` 陈明远、`T002` 许知夏、`T003` 周子墨 | 用 T001 发布新题，邀请 T002 联合指导 |
| 学生 | `S001` 至 `S008` | S001 初始无报名，适合全流程。S002、S006 已录取，适合验证禁报 |

**统一演示密码为 `Campus@2026`。** 登录页有三个演示填入按钮。密码列储存独立加盐哈希。演示库按首次初始化当天设置报名、审核窗口并允许两者交叠。若要分阶段运行或日期已过，请在“批次管理”修改两个时间窗口并开启批次。

同时演示多个角色时请用独立浏览器或独立配置文件。学生进入“我的报名”查看状态，教师在“指导课题 → 管理课题”审核，管理员在“退出记录”查看原因和经办人。角色切换后可点右上角刷新。

<details>
<summary>查看教师、学生和管理端截图</summary>

![联合指导教师审核名单](docs/images/teacher.png)

![学生查看录取与其他志愿失效](docs/images/mine.png)

![批次统计与名单](docs/images/stats.png)

</details>

## 2. 数据库与配置

默认参数位于 [appsettings.json](src/Selection.Web/appsettings.json)。应用只使用 SQL Server。换用已有的 SQL Server 2017 及以上实例时，推荐先在 SSMS 创建独立空数据库，选中该库，依次执行 [01-schema.sql](database/01-schema.sql) 和 [02-seed.sql](database/02-seed.sql)。脚本为 UTF-8，使用 `sqlcmd` 时可指定 `-f 65001 -b`。两份脚本只运行一次。

例如，以下命令连接本机默认 SQL Server 实例中已经执行过上述脚本的数据库。

```powershell
$env:ConnectionStrings__Selection='Server=localhost;Database=GraduationSelection;Integrated Security=true;Encrypt=true;TrustServerCertificate=true'
$env:Database__Initialize='false'
dotnet run --project src/Selection.Web --no-launch-profile --urls http://localhost:5288
```

- `Database__Initialize=true` 时，自动创建仅接受 `GraduationSelection` 前缀的库名。SQL 账号需有创建库的权限。使用已有库且无建库权限时请关闭自动初始化。
- `Database__SeedDemo=true` 控制首次插入演示数据和登录页的快捷填入入口。关闭此项不会删除既有演示账号。若以空库关闭种子，需要另行准备权限、角色及初始管理员数据。
- 演示配置仅适用于本地课程展示。不要在公网开放默认演示账号或输入真实个人资料。迁移至实际环境前需要重新初始化账号和授权、关闭快捷填入、配置 HTTPS 与可信数据库证书，使用受保护的配置保存凭据。
- 账号的“专业”用于展示和筛选。当前系统未对跨专业报名强制拦截。同一学生撤回后不可重报同一题，可在报名期内修改待审材料或换报其他题。详见[规则说明](docs/设计说明.md)。

## 3. 复现测试

[tests/acceptance.py](tests/acceptance.py) 只使用 Python 3.8+ 标准库。它会创建测试记录、调整账号和批次，请使用**新的独立演示库**。在 PowerShell 窗口 A 的仓库根目录启动测试服务。

```powershell
$testDb = 'GraduationSelectionTest_' + (Get-Date -Format 'yyyyMMddHHmmss')
$env:ConnectionStrings__Selection = "Server=(localdb)\MSSQLLocalDB;Database=$testDb;Integrated Security=true;Encrypt=true;TrustServerCertificate=true"
$env:Database__Initialize = 'true'
$env:Database__SeedDemo = 'true'
Write-Host $testDb
dotnet run --project src/Selection.Web --no-launch-profile --urls http://127.0.0.1:5297
```

窗口 B 同样进入仓库根目录，执行 `python tests/acceptance.py 5297 --fresh-demo`。通过时末行显示 `OK: 115 HTTP assertions + 2 races`。在 SSMS 选中窗口 A 打印的测试库，运行 [03-verify.sql](database/03-verify.sql) 核对业务不变量。脚本不会自动删除测试库。关闭窗口 A 后环境变量随该窗口释放。

## 4. 工程与功能

| 目录 | 内容 |
|---|---|
| `src/Selection.Web/Controllers` | 登录会话、权限维护、批次、课题、报名、报表 API |
| `src/Selection.Web/Services` | RBAC0、指导范围、报名审核、名额及联动逻辑 |
| `src/Selection.Web/Infrastructure` | SQL Server 连接、事务锁、Excel 格式封装 |
| `src/Selection.Web/wwwroot` | 原生 HTML、CSS、JavaScript 和本地 SVG 图形 |
| `database` | 建表、测试账号与业务种子、只读检查脚本 |
| `docs`、`tests` | 需求追踪、类图、状态机、矩阵、设计规范、演示和验收 |

覆盖正式题面的 A1–A7、B1–B6、C1–C4、D1–D4、E1–E2、F1–F5、G1–G4。额外包含课堂提及的报名材料修改和 PDF 附件。供课堂使用的实现采用单库事务级应用锁和客户端分页，适合单学院演示。大规模部署前要评估写入吞吐、服务器分页和附件存储方案。

## 5. AI 使用声明

本项目使用 OpenAI Codex 辅助解读题面和课堂转写、设计数据模型与页面、编写前后端代码及 SQL 脚本、生成虚构演示数据、实现并运行自动化测试、排查问题和撰写文档。AI 参与覆盖主要业务模块。未引入现成毕设管理系统。答辩时需由小组成员结合提交的代码和运行结果说明技术选择。

## 6. 外部代码和许可证

项目使用本机 .NET 与 ASP.NET Core 共享框架，SQL Server 为外部数据库运行环境。没有复制第三方业务系统、前端组件库、外部字体或图片。应用的前两项直接 NuGet 依赖及传递依赖均按 [packages.lock.json](src/Selection.Web/packages.lock.json) 列于下表。链接指向相应 NuGet 版本和随库保存的许可证原文。SNI 运行库保留 Microsoft 专用条款。

| 来源 | 版本 | 许可证原文 |
|---|---|---|
| [Microsoft.Data.SqlClient](https://www.nuget.org/packages/Microsoft.Data.SqlClient/6.1.4) | 6.1.4 | [MIT](licenses/Microsoft.Data.SqlClient-6.1.4.txt) |
| [System.Security.Cryptography.Pkcs](https://www.nuget.org/packages/System.Security.Cryptography.Pkcs/8.0.2) | 8.0.2 | [MIT](licenses/System.Security.Cryptography.Pkcs-8.0.2.txt) |
| [Azure.Core](https://www.nuget.org/packages/Azure.Core/1.50.0) | 1.50.0 | [MIT](licenses/Azure.Core-1.50.0.txt) |
| [Azure.Identity](https://www.nuget.org/packages/Azure.Identity/1.17.1) | 1.17.1 | [MIT](licenses/Azure.Identity-1.17.1.txt) |
| [Microsoft.Bcl.AsyncInterfaces](https://www.nuget.org/packages/Microsoft.Bcl.AsyncInterfaces/8.0.0) | 8.0.0 | [MIT](licenses/Microsoft.Bcl.AsyncInterfaces-8.0.0.txt) |
| [Microsoft.Data.SqlClient.SNI.runtime](https://www.nuget.org/packages/Microsoft.Data.SqlClient.SNI.runtime/6.0.2) | 6.0.2 | [Microsoft SNI Library 条款](licenses/Microsoft.Data.SqlClient.SNI.runtime-6.0.2.txt) |
| [Microsoft.Extensions.Caching.Abstractions](https://www.nuget.org/packages/Microsoft.Extensions.Caching.Abstractions/8.0.0) | 8.0.0 | [MIT](licenses/Microsoft.Extensions.Caching.Abstractions-8.0.0.txt) |
| [Microsoft.Extensions.Caching.Memory](https://www.nuget.org/packages/Microsoft.Extensions.Caching.Memory/8.0.1) | 8.0.1 | [MIT](licenses/Microsoft.Extensions.Caching.Memory-8.0.1.txt) |
| [Microsoft.Extensions.DependencyInjection.Abstractions](https://www.nuget.org/packages/Microsoft.Extensions.DependencyInjection.Abstractions/8.0.2) | 8.0.2 | [MIT](licenses/Microsoft.Extensions.DependencyInjection.Abstractions-8.0.2.txt) |
| [Microsoft.Extensions.Logging.Abstractions](https://www.nuget.org/packages/Microsoft.Extensions.Logging.Abstractions/8.0.3) | 8.0.3 | [MIT](licenses/Microsoft.Extensions.Logging.Abstractions-8.0.3.txt) |
| [Microsoft.Extensions.Options](https://www.nuget.org/packages/Microsoft.Extensions.Options/8.0.2) | 8.0.2 | [MIT](licenses/Microsoft.Extensions.Options-8.0.2.txt) |
| [Microsoft.Extensions.Primitives](https://www.nuget.org/packages/Microsoft.Extensions.Primitives/8.0.0) | 8.0.0 | [MIT](licenses/Microsoft.Extensions.Primitives-8.0.0.txt) |
| [Microsoft.Identity.Client](https://www.nuget.org/packages/Microsoft.Identity.Client/4.80.0) | 4.80.0 | [MIT](licenses/Microsoft.Identity.Client-4.80.0.txt) |
| [Microsoft.Identity.Client.Extensions.Msal](https://www.nuget.org/packages/Microsoft.Identity.Client.Extensions.Msal/4.78.0) | 4.78.0 | [MIT](licenses/Microsoft.Identity.Client.Extensions.Msal-4.78.0.txt) |
| [Microsoft.IdentityModel.Abstractions](https://www.nuget.org/packages/Microsoft.IdentityModel.Abstractions/8.14.0) | 8.14.0 | [MIT](licenses/Microsoft.IdentityModel.Abstractions-8.14.0.txt) |
| [Microsoft.IdentityModel.JsonWebTokens](https://www.nuget.org/packages/Microsoft.IdentityModel.JsonWebTokens/7.7.1) | 7.7.1 | [MIT](licenses/Microsoft.IdentityModel.JsonWebTokens-7.7.1.txt) |
| [Microsoft.IdentityModel.Logging](https://www.nuget.org/packages/Microsoft.IdentityModel.Logging/7.7.1) | 7.7.1 | [MIT](licenses/Microsoft.IdentityModel.Logging-7.7.1.txt) |
| [Microsoft.IdentityModel.Protocols](https://www.nuget.org/packages/Microsoft.IdentityModel.Protocols/7.7.1) | 7.7.1 | [MIT](licenses/Microsoft.IdentityModel.Protocols-7.7.1.txt) |
| [Microsoft.IdentityModel.Protocols.OpenIdConnect](https://www.nuget.org/packages/Microsoft.IdentityModel.Protocols.OpenIdConnect/7.7.1) | 7.7.1 | [MIT](licenses/Microsoft.IdentityModel.Protocols.OpenIdConnect-7.7.1.txt) |
| [Microsoft.IdentityModel.Tokens](https://www.nuget.org/packages/Microsoft.IdentityModel.Tokens/7.7.1) | 7.7.1 | [MIT](licenses/Microsoft.IdentityModel.Tokens-7.7.1.txt) |
| [Microsoft.SqlServer.Server](https://www.nuget.org/packages/Microsoft.SqlServer.Server/1.0.0) | 1.0.0 | [MIT](licenses/Microsoft.SqlServer.Server-1.0.0.txt) |
| [System.ClientModel](https://www.nuget.org/packages/System.ClientModel/1.8.0) | 1.8.0 | [MIT](licenses/System.ClientModel-1.8.0.txt) |
| [System.Configuration.ConfigurationManager](https://www.nuget.org/packages/System.Configuration.ConfigurationManager/8.0.1) | 8.0.1 | [MIT](licenses/System.Configuration.ConfigurationManager-8.0.1.txt) |
| [System.Diagnostics.DiagnosticSource](https://www.nuget.org/packages/System.Diagnostics.DiagnosticSource/8.0.1) | 8.0.1 | [MIT](licenses/System.Diagnostics.DiagnosticSource-8.0.1.txt) |
| [System.Diagnostics.EventLog](https://www.nuget.org/packages/System.Diagnostics.EventLog/8.0.1) | 8.0.1 | [MIT](licenses/System.Diagnostics.EventLog-8.0.1.txt) |
| [System.IdentityModel.Tokens.Jwt](https://www.nuget.org/packages/System.IdentityModel.Tokens.Jwt/7.7.1) | 7.7.1 | [MIT](licenses/System.IdentityModel.Tokens.Jwt-7.7.1.txt) |
| [System.Memory.Data](https://www.nuget.org/packages/System.Memory.Data/8.0.1) | 8.0.1 | [MIT](licenses/System.Memory.Data-8.0.1.txt) |
| [System.Security.Cryptography.ProtectedData](https://www.nuget.org/packages/System.Security.Cryptography.ProtectedData/8.0.0) | 8.0.0 | [MIT](licenses/System.Security.Cryptography.ProtectedData-8.0.0.txt) |
| [System.ValueTuple](https://www.nuget.org/packages/System.ValueTuple/4.5.0) | 4.5.0 | [MIT](licenses/System.ValueTuple-4.5.0.txt) |
