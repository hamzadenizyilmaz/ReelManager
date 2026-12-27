-- A broadcast has a read receipt for each recipient. Legacy global flags cannot identify readers.
IF OBJECT_ID(N'dbo.NotificationReads', N'U') IS NULL
CREATE TABLE dbo.NotificationReads (
    NotificationId BIGINT NOT NULL REFERENCES dbo.Notifications(Id) ON DELETE CASCADE,
    UserId BIGINT NOT NULL REFERENCES dbo.Users(Id) ON DELETE CASCADE,
    ReadAt DATETIME2 NOT NULL,
    PRIMARY KEY (NotificationId, UserId)
);
GO
IF COL_LENGTH('dbo.Users', 'LastTotpStep') IS NULL
    ALTER TABLE dbo.Users ADD LastTotpStep BIGINT NULL;
GO
