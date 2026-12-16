IF OBJECT_ID(N'dbo.BILRG_EmrOrderImpleOutboundQueue', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.BILRG_EmrOrderImpleOutboundQueue (
        QueueId          VARCHAR(26)  NOT NULL CONSTRAINT DF_BILRG_EmrOrderImpleOutboundQueue_QueueId DEFAULT(''),
        RegId            VARCHAR(10)  NOT NULL CONSTRAINT DF_BILRG_EmrOrderImpleOutboundQueue_RegId DEFAULT(''),
        ChartOrderItemId VARCHAR(20)  NOT NULL CONSTRAINT DF_BILRG_EmrOrderImpleOutboundQueue_ChartOrderItemId DEFAULT(''),
        ImpleId          VARCHAR(10)  NOT NULL CONSTRAINT DF_BILRG_EmrOrderImpleOutboundQueue_ImpleId DEFAULT(''),
        Status           INT          NOT NULL CONSTRAINT DF_BILRG_EmrOrderImpleOutboundQueue_Status DEFAULT(0),
        RetryCount       INT          NOT NULL CONSTRAINT DF_BILRG_EmrOrderImpleOutboundQueue_RetryCount DEFAULT(0),
        MaxRetryCount    INT          NOT NULL CONSTRAINT DF_BILRG_EmrOrderImpleOutboundQueue_MaxRetryCount DEFAULT(10),
        LastError        VARCHAR(500) NOT NULL CONSTRAINT DF_BILRG_EmrOrderImpleOutboundQueue_LastError DEFAULT(''),
        CreatedAt        DATETIME     NOT NULL CONSTRAINT DF_BILRG_EmrOrderImpleOutboundQueue_CreatedAt DEFAULT('3000-01-01'),
        ProcessedAt      DATETIME     NOT NULL CONSTRAINT DF_BILRG_EmrOrderImpleOutboundQueue_ProcessedAt DEFAULT('3000-01-01'),

        CONSTRAINT PK_BILRG_EmrOrderImpleOutboundQueue PRIMARY KEY CLUSTERED (QueueId)
    );
END
GO

IF OBJECT_ID(N'dbo.BILRG_EmrOrderImpleOutboundQueue', N'U') IS NOT NULL
   AND NOT EXISTS (
       SELECT 1
       FROM sys.indexes
       WHERE name = N'IX_BILRG_EmrOrderImpleOutboundQueue_Processable'
         AND object_id = OBJECT_ID(N'dbo.BILRG_EmrOrderImpleOutboundQueue')
   )
BEGIN
    CREATE NONCLUSTERED INDEX IX_BILRG_EmrOrderImpleOutboundQueue_Processable
        ON dbo.BILRG_EmrOrderImpleOutboundQueue (Status, RetryCount, CreatedAt, QueueId);
END
GO

IF OBJECT_ID(N'dbo.BILRG_EmrOrderImpleOutboundQueue', N'U') IS NOT NULL
   AND NOT EXISTS (
       SELECT 1
       FROM sys.indexes
       WHERE name = N'IX_BILRG_EmrOrderImpleOutboundQueue_Imple'
         AND object_id = OBJECT_ID(N'dbo.BILRG_EmrOrderImpleOutboundQueue')
   )
BEGIN
    CREATE NONCLUSTERED INDEX IX_BILRG_EmrOrderImpleOutboundQueue_Imple
        ON dbo.BILRG_EmrOrderImpleOutboundQueue (ImpleId, ChartOrderItemId, Status);
END
GO
