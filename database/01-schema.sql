-- 在新建的项目库执行。应用初始化器在单一事务中执行本文件及可选的种子脚本。
-- RBAC0 的三个主体是用户、角色和权限点。业务接口使用 Permissions.Code，不依赖角色名称。
CREATE TABLE dbo.Users (
    Id int IDENTITY PRIMARY KEY,
    Number nvarchar(32) NOT NULL UNIQUE,
    Name nvarchar(40) NOT NULL,
    Major nvarchar(80) NOT NULL DEFAULT N'',
    PasswordHash nvarchar(256) NOT NULL,
    Stamp uniqueidentifier NOT NULL DEFAULT NEWID(),
    Enabled bit NOT NULL DEFAULT 1
);
CREATE TABLE dbo.Roles (
    Id int IDENTITY PRIMARY KEY,
    Name nvarchar(40) NOT NULL UNIQUE,
    Note nvarchar(150) NOT NULL DEFAULT N''
);
CREATE TABLE dbo.Permissions (
    Id int IDENTITY PRIMARY KEY,
    Code varchar(64) NOT NULL UNIQUE,
    Name nvarchar(60) NOT NULL,
    BuiltIn bit NOT NULL DEFAULT 0
);
-- 用户与角色是多对多关系。复合主键防止给同一用户重复分配相同角色。
CREATE TABLE dbo.UserRoles (
    UserId int NOT NULL REFERENCES dbo.Users(Id),
    RoleId int NOT NULL REFERENCES dbo.Roles(Id),
    PRIMARY KEY(UserId, RoleId)
);
-- 角色与权限点也是多对多关系。多个角色可以复用同一权限点。
CREATE TABLE dbo.RolePermissions (
    RoleId int NOT NULL REFERENCES dbo.Roles(Id),
    PermissionId int NOT NULL REFERENCES dbo.Permissions(Id),
    PRIMARY KEY(RoleId, PermissionId)
);
CREATE TABLE dbo.Batches (
    Id int IDENTITY PRIMARY KEY,
    SchoolYear int NOT NULL UNIQUE CHECK (SchoolYear BETWEEN 2000 AND 2199),
    ApplyStart datetime2 NOT NULL, ApplyEnd datetime2 NOT NULL,
    ReviewStart datetime2 NOT NULL, ReviewEnd datetime2 NOT NULL,
    MaxChoices int NOT NULL CHECK (MaxChoices BETWEEN 1 AND 50),
    IsOpen bit NOT NULL DEFAULT 0,
    PublishedAt datetime2 NULL,
    CONSTRAINT CK_Window CHECK (ApplyStart < ApplyEnd AND ReviewStart < ReviewEnd
        AND ApplyStart <= ReviewStart AND ApplyEnd <= ReviewEnd),
    CHECK (PublishedAt IS NULL OR IsOpen=0)
);
CREATE TABLE dbo.Topics (
    Id int IDENTITY PRIMARY KEY,
    BatchId int NOT NULL REFERENCES dbo.Batches(Id),
    LeadId int NOT NULL REFERENCES dbo.Users(Id),
    Title nvarchar(100) NOT NULL,
    Intro nvarchar(2000) NOT NULL,
    Requirements nvarchar(1000) NOT NULL,
    Major nvarchar(80) NOT NULL,
    Capacity int NOT NULL CHECK (Capacity BETWEEN 1 AND 9999),
    State varchar(12) NOT NULL DEFAULT 'Open' CHECK (State IN ('Open','Closed','Withdrawn')),
    CreatedAt datetime2 NOT NULL DEFAULT DATEADD(hour,8,SYSUTCDATETIME())
);
CREATE INDEX IX_TopicBatch ON dbo.Topics(BatchId,LeadId);
CREATE TABLE dbo.Invitations (
    Id int IDENTITY PRIMARY KEY,
    TopicId int NOT NULL REFERENCES dbo.Topics(Id),
    SenderId int NOT NULL REFERENCES dbo.Users(Id),
    TeacherId int NOT NULL REFERENCES dbo.Users(Id),
    State varchar(12) NOT NULL DEFAULT 'Pending'
        CHECK (State IN ('Pending','Accepted','Declined','Removed','Left','Promoted','Cancelled')),
    SentAt datetime2 NOT NULL DEFAULT DATEADD(hour,8,SYSUTCDATETIME()),
    HandledAt datetime2 NULL
);
-- 已接受的邀请也是联合指导关系。历史记录不阻止重新邀请。
CREATE UNIQUE INDEX UX_LiveInvitation ON dbo.Invitations(TopicId,TeacherId) WHERE State IN ('Pending','Accepted');
CREATE INDEX IX_InvitationInbox ON dbo.Invitations(TeacherId,State);
CREATE TABLE dbo.Applications (
    Id int IDENTITY PRIMARY KEY,
    TopicId int NOT NULL REFERENCES dbo.Topics(Id),
    StudentId int NOT NULL REFERENCES dbo.Users(Id),
    Statement nvarchar(2000) NOT NULL,
    AppliedAt datetime2 NOT NULL DEFAULT DATEADD(hour,8,SYSUTCDATETIME()),
    State varchar(12) NOT NULL DEFAULT 'Pending'
        CHECK (State IN ('Pending','Accepted','Rejected','Withdrawn','Invalid','Exited','Revoked')),
    Reason nvarchar(500) NULL,
    ChangedAt datetime2 NOT NULL DEFAULT DATEADD(hour,8,SYSUTCDATETIME()),
    ChangedBy int NOT NULL REFERENCES dbo.Users(Id),
    InvalidatedBy int NULL REFERENCES dbo.Applications(Id),
    CONSTRAINT UQ_Application UNIQUE(TopicId,StudentId),
    CONSTRAINT CK_Invalidation CHECK ((State='Invalid' AND InvalidatedBy IS NOT NULL)
        OR (State<>'Invalid' AND InvalidatedBy IS NULL))
);
CREATE UNIQUE INDEX UX_OneAcceptance ON dbo.Applications(StudentId) WHERE State='Accepted';
CREATE INDEX IX_Capacity ON dbo.Applications(TopicId,State);
CREATE INDEX IX_Choices ON dbo.Applications(StudentId,State) INCLUDE(InvalidatedBy);
CREATE TABLE dbo.Attachments (
    ApplicationId int PRIMARY KEY REFERENCES dbo.Applications(Id),
    FileName nvarchar(120) NOT NULL,
    Content varbinary(max) NOT NULL CHECK (DATALENGTH(Content) BETWEEN 5 AND 5242880)
);
CREATE TABLE dbo.AuditLog (
    Id bigint IDENTITY PRIMARY KEY,
    ActorId int NOT NULL REFERENCES dbo.Users(Id),
    Action nvarchar(50) NOT NULL,
    Target nvarchar(80) NOT NULL,
    Detail nvarchar(1000) NOT NULL DEFAULT N'',
    CreatedAt datetime2 NOT NULL DEFAULT DATEADD(hour,8,SYSUTCDATETIME())
);
GO
-- Actor.Load 按用户 ID 查询此视图。连接两张关联表取得各角色的权限代码，DISTINCT 去重得到并集。
CREATE VIEW dbo.UserPermissions AS
    SELECT DISTINCT ur.UserId,p.Code FROM dbo.UserRoles ur
    JOIN dbo.RolePermissions rp ON rp.RoleId=ur.RoleId
    JOIN dbo.Permissions p ON p.Id=rp.PermissionId;
GO
-- 接口权限之外还需验证数据范围。此视图把主指导和已接受的联指汇总为课题与教师的对应关系。
CREATE VIEW dbo.Guides AS
    SELECT Id AS TopicId, LeadId AS UserId, CAST(1 AS bit) AS IsLead FROM dbo.Topics
    UNION ALL
    SELECT TopicId, TeacherId, CAST(0 AS bit) FROM dbo.Invitations WHERE State='Accepted';
GO
CREATE VIEW dbo.TopicInfo AS
    SELECT t.*,b.SchoolYear,b.ApplyStart,b.ApplyEnd,b.ReviewStart,b.ReviewEnd,b.MaxChoices,b.IsOpen,b.PublishedAt,
           u.Name AS LeadName, u.Number AS LeadNumber,
           (SELECT STRING_AGG(CAST(g.Name AS nvarchar(max)), N'、') WITHIN GROUP (ORDER BY m.IsLead DESC,g.Id)
             FROM dbo.Guides m JOIN dbo.Users g ON g.Id=m.UserId WHERE m.TopicId=t.Id) AS Teachers,
           (SELECT COUNT(*) FROM dbo.Applications a WHERE a.TopicId=t.Id AND a.State='Accepted') AS Accepted,
           (SELECT COUNT(*) FROM dbo.Applications a WHERE a.TopicId=t.Id AND a.State='Pending') AS Pending,
           (SELECT COUNT(*) FROM dbo.Applications a WHERE a.TopicId=t.Id) AS Applied
    FROM dbo.Topics t JOIN dbo.Batches b ON b.Id=t.BatchId JOIN dbo.Users u ON u.Id=t.LeadId;
GO
CREATE VIEW dbo.ApplicationInfo AS
    SELECT a.*, t.Title,t.LeadId,t.BatchId,t.SchoolYear,t.Teachers,t.PublishedAt,t.Capacity,t.Accepted,
           s.Number AS StudentNumber,s.Name AS StudentName,s.Major AS StudentMajor,
           x.Name AS OperatorName,x.Number AS OperatorNumber,f.FileName
    FROM dbo.Applications a JOIN dbo.TopicInfo t ON t.Id=a.TopicId
    JOIN dbo.Users s ON s.Id=a.StudentId JOIN dbo.Users x ON x.Id=a.ChangedBy
    LEFT JOIN dbo.Attachments f ON f.ApplicationId=a.Id;
GO
