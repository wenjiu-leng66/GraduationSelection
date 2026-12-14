-- 仅用于独立的课程演示库。每个账号使用独立随机盐的 Identity V3 密文。
INSERT dbo.Users(Number,Name,Major,PasswordHash) VALUES
(N'admin',N'唐老师',N'教学办公室',N'AQAAAAIAAdTAAAAAEOSYIiNUiI7B4VOJ0YRci+vwP48wwGqe+rNKEGVmM50akfwRW1uezoGKTAzehgJD3g=='),
(N'T001',N'陈明远',N'软件工程',N'AQAAAAIAAdTAAAAAEBdgqDqNBCuEhjyfZ4laVHFqd6u5HMOhQhUwhJ07HKuTQH/1gYPnIObbP7p7ryYDTw=='),
(N'T002',N'许知夏',N'计算机科学与技术',N'AQAAAAIAAdTAAAAAEJGJF82QDPct1CvoGJoZgL1/t5TYajI+GwUoEZbxesbbZAQ82m1AVkIdGctXGQHMKA=='),
(N'T003',N'周子墨',N'数据科学与大数据技术',N'AQAAAAIAAdTAAAAAEJFaI2YZ77qIJoTP7EC39JN97S8yZYJYzzAKqarJuVk14Ben+iIJZq8mdrIND8HVHg=='),
(N'S001',N'林晓禾',N'软件工程',N'AQAAAAIAAdTAAAAAEOlZYl4EZenRL06Qx101d9nc6QwCbZ3NOUiAYF6/fJqUCqD12hOtLA3kNy/9cKnn4w=='),
(N'S002',N'顾言',N'计算机科学与技术',N'AQAAAAIAAdTAAAAAEJfxbaVsOOOyIHHBHCZKe9LxRXfO8I9lH4FZ97il7VNCjVwEwD+4nSka0+iMdJWWhw=='),
(N'S003',N'李安宁',N'软件工程',N'AQAAAAIAAdTAAAAAEEZhxSuz0+NScF14iWya+iOro4p3oJ5N+6Aznh4n41te3iZDfau4sDTNzFAFpRXxNg=='),
(N'S004',N'宋予安',N'数据科学与大数据技术',N'AQAAAAIAAdTAAAAAENHj2+R3yFU17QFzt1OmjQ7/BTPbID/YAh72UJlFinhUfutIqVfb2NVNRYZ6KsfLnQ=='),
(N'S005',N'陆星河',N'软件工程',N'AQAAAAIAAdTAAAAAEBLOFlCkWDdeKePBQC/RAnfbs8rnJGdHWi95MiolKEN3/ukyrmb38ybm9m2UwOqJwA=='),
(N'S006',N'江南',N'软件工程',N'AQAAAAIAAdTAAAAAEM+xd6DASvsZ4OIJ+wCbsZbMkGvDXa3vbBeqSpxDF7WCWmbG4bK29czH0OQ0WVEAxQ=='),
(N'S007',N'赵妍',N'计算机科学与技术',N'AQAAAAIAAdTAAAAAEP0jhxlkE/2d3UYbjIlgoKlqnZuErZk5wickm4ysKEqIC/sGy8byVjRc2mzLzyF+YA=='),
(N'S008',N'方源',N'软件工程',N'AQAAAAIAAdTAAAAAEIRigi+gAG6ZT3QHPbTIdvXqrHbs6kyEN9SbHX9ApzgD3j8akPgHiU/dFZwcLM0xHw==');
INSERT dbo.Roles(Name,Note) VALUES
(N'学生',N'浏览课题、填报志愿、查看归属'),
(N'教师',N'发布课题、联合指导、审核与退出办理'),
(N'管理员',N'维护账号、配置批次、公布结果和查询记录');
INSERT dbo.Permissions(Code,Name,BuiltIn) VALUES
('catalog.read',N'浏览全院课题',1),('apply.own',N'管理本人报名与归属',1),
('topic.publish',N'发布课题',1),('topic.guide',N'查看指导课题和名单',1),
('topic.manage',N'维护主指导课题',1),('team.manage',N'管理指导团队',1),
('team.join',N'受邀参与联合指导',1),('review.decide',N'审核报名',1),
('review.exit',N'办理退出',1),('user.manage',N'维护账号与重置密码',1),
('user.assign',N'分配用户角色',1),('role.manage',N'维护角色',1),
('role.grant',N'配置角色权限',1),('permission.manage',N'维护权限点',1),
('batch.manage',N'配置批次与时间',1),('audit.read',N'查询操作日志',1),
('result.revoke',N'撤销异常录取',1),('result.publish',N'统一公布结果',1),
('exit.read',N'查询退出记录',1),('report.read',N'查看全局统计和名单',1),
('report.export',N'导出 Excel 名单',1);
-- 以下只配置演示账号的初始角色与权限。运行时依据关联表判断权限，管理员可通过授权接口修改。
INSERT dbo.UserRoles(UserId,RoleId)
SELECT Id, CASE WHEN Number=N'admin' THEN 3 WHEN Number LIKE N'T%' THEN 2 ELSE 1 END FROM dbo.Users;
INSERT dbo.RolePermissions(RoleId,PermissionId)
SELECT 1,Id FROM dbo.Permissions WHERE Code IN ('catalog.read','apply.own')
-- 演示教师角色分配了 review.* 中的审核、退出权限。实际判定时逐个精确匹配权限代码。
UNION ALL SELECT 2,Id FROM dbo.Permissions WHERE Code LIKE 'topic.%' OR Code LIKE 'team.%' OR Code LIKE 'review.%'
UNION ALL SELECT 3,Id FROM dbo.Permissions WHERE Code='catalog.read' OR Id>=10;

DECLARE @today datetime2=CAST(DATEADD(hour,8,SYSUTCDATETIME()) AS date);
-- 默认批次同时开放报名和审核，便于演示。管理端可改为前后两个独立时段。
INSERT dbo.Batches(SchoolYear,ApplyStart,ApplyEnd,ReviewStart,ReviewEnd,MaxChoices,IsOpen)
VALUES (YEAR(@today),DATEADD(day,-7,@today),DATEADD(day,30,@today),DATEADD(day,-1,@today),DATEADD(day,45,@today),3,1);
INSERT dbo.Topics(BatchId,LeadId,Title,Intro,Requirements,Major,Capacity) VALUES
(1,2,N'面向校园的失物招领匹配平台',N'结合物品描述和地点信息，设计失物线索的检索、匹配与认领流程。通过真实场景的脱敏样例评价匹配效果。',N'掌握 C# 和关系数据库，能够独立完成接口测试。',N'软件工程',2),
(1,3,N'基于视觉识别的图书盘点助手',N'识别书架图像中的书脊与索书号，生成可供馆员核对的馆藏清单。',N'熟悉 Python，了解图像处理和模型评估。',N'计算机科学与技术',1),
(1,4,N'城市骑行轨迹的时空可视化',N'用开放交通数据展示通勤路线和潮汐分布，支持按日期与街区对比。',N'熟悉数据清洗，能够用 JavaScript 制作交互式图表。',N'数据科学与大数据技术',3),
(1,2,N'软件测试用例的协作与追踪系统',N'从需求变更出发关联测试用例、执行记录与缺陷，建立版本对比视图。',N'理解软件测试基本方法，具备 Web 开发基础。',N'软件工程',2),
(1,3,N'弱网环境下的离线阅读与同步',N'构建支持离线批注、断点同步和冲突处理的阅读应用，复现实验网络条件。',N'掌握浏览器存储和 HTTP，熟悉至少一种后端语言。',N'软件工程',1),
(1,4,N'校园能耗预测与异常检测',N'分析教学楼分时用电记录，比较节假日与工作日的预测误差，解释异常峰值。',N'了解时间序列分析和 SQL。',N'数据科学与大数据技术',2),
(1,2,N'面向听障学习者的课堂笔记工具',N'研究课堂文字记录的标注与回顾方式，设计可键盘操作的原型。',N'熟悉前端开发，愿意开展可用性测试。',N'软件工程',1),
(1,3,N'容器集群的任务调度仿真',N'对重复的任务负载进行离散事件仿真，对比不同调度策略下的平均等待时间。',N'具备操作系统、算法与数据结构基础。',N'计算机科学与技术',2),
(1,4,N'地方志文本的实体索引与检索',N'从公开地方志抽取地名和人物，探索实体消歧与语义检索。',N'熟悉文本处理和检索评价。',N'计算机科学与技术',2);
INSERT dbo.Invitations(TopicId,SenderId,TeacherId,State,HandledAt)
VALUES (3,4,3,'Accepted',@today),(4,2,4,'Pending',NULL);
INSERT dbo.Applications(TopicId,StudentId,Statement,State,ChangedBy) VALUES
(1,7,N'做过校内信息发布工具，希望尝试基于地点的匹配。','Pending',7),
(2,6,N'熟悉 Python 和 OpenCV，曾参与图书馆志愿活动。','Accepted',3),
(3,8,N'有共享单车数据清洗经验，计划比较不同街区的潮汐特征。','Pending',8),
(3,9,N'有前端可视化经验，想尝试路线聚合。','Pending',9),
(4,7,N'希望研究自动化测试与持续集成。','Pending',7),
(4,10,N'上学期完成了一个协同看板项目。','Accepted',2),
(5,11,N'熟悉浏览器缓存和移动端开发。','Pending',11);
UPDATE dbo.Topics SET State='Closed' WHERE Id=8;
INSERT dbo.AuditLog(ActorId,Action,Target,Detail) VALUES (1,N'初始化演示数据',N'系统',N'创建示例批次、账号、课题与报名记录');
