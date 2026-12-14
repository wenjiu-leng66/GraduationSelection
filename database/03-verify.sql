-- 在演示库中运行，所有查询只读。前四个结果集正常时均为空。
SET NOCOUNT ON;
-- R5 同一个学生被多次录取
SELECT StudentId, COUNT(*) AS AcceptedCount
FROM dbo.Applications WHERE State='Accepted'
GROUP BY StudentId HAVING COUNT(*)>1;

-- R7 已录取人数超过名额
SELECT Id,Title,Accepted,Capacity FROM dbo.TopicInfo WHERE Accepted>Capacity;

-- R8 没有主指导、存在多个主指导或同一教师同时担任两种身份
SELECT t.Id,COUNT(DISTINCT g.UserId) AS Teachers
FROM dbo.Topics t LEFT JOIN dbo.Guides g ON g.TopicId=t.Id
GROUP BY t.Id HAVING SUM(CAST(g.IsLead AS int))<>1 OR COUNT(*)<>COUNT(DISTINCT g.UserId);

-- 待审核志愿超限
SELECT a.StudentId,b.SchoolYear,COUNT(*) AS Pending,b.MaxChoices
FROM dbo.Applications a JOIN dbo.Topics t ON t.Id=a.TopicId JOIN dbo.Batches b ON b.Id=t.BatchId
WHERE a.State='Pending'
GROUP BY a.StudentId,b.SchoolYear,b.MaxChoices HAVING COUNT(*)>b.MaxChoices;

-- 现场追踪演示学生，可改为其他学号
SELECT StudentNumber,Title,State,Reason,InvalidatedBy,OperatorName,ChangedAt
FROM dbo.ApplicationInfo WHERE StudentNumber='S001' ORDER BY Id DESC;
SELECT TOP (12) l.CreatedAt,u.Number,u.Name,l.Action,l.Target,l.Detail
FROM dbo.AuditLog l JOIN dbo.Users u ON u.Id=l.ActorId ORDER BY l.Id DESC;
