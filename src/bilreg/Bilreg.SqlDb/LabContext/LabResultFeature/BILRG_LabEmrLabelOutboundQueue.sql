CREATE TABLE BILRG_LabEmrLabelOutboundQueue (
    QueueId VARCHAR(12) NOT NULL CONSTRAINT DF_BILRG_LabEmrLabelOutboundQueue_QueueId DEFAULT(''),
    OrderId VARCHAR(12) NOT NULL CONSTRAINT DF_BILRG_LabEmrLabelOutboundQueue_OrderId DEFAULT(''),
    ResultDocumentId VARCHAR(12) NOT NULL CONSTRAINT DF_BILRG_LabEmrLabelOutboundQueue_ResultDocumentId DEFAULT(''),
    VersionNo INT NOT NULL CONSTRAINT DF_BILRG_LabEmrLabelOutboundQueue_VersionNo DEFAULT(1),
    BillingTindakanId VARCHAR(20) NOT NULL CONSTRAINT DF_BILRG_LabEmrLabelOutboundQueue_BillingTindakanId DEFAULT(''),
    Discipline VARCHAR(10) NOT NULL CONSTRAINT DF_BILRG_LabEmrLabelOutboundQueue_Discipline DEFAULT(''),
    PayloadJson NVARCHAR(MAX) NOT NULL CONSTRAINT DF_BILRG_LabEmrLabelOutboundQueue_PayloadJson DEFAULT(''),
    Status INT NOT NULL CONSTRAINT DF_BILRG_LabEmrLabelOutboundQueue_Status DEFAULT(0),
    RetryCount INT NOT NULL CONSTRAINT DF_BILRG_LabEmrLabelOutboundQueue_RetryCount DEFAULT(0),
    LastError VARCHAR(500) NOT NULL CONSTRAINT DF_BILRG_LabEmrLabelOutboundQueue_LastError DEFAULT(''),
    CreatedAt DATETIME NOT NULL CONSTRAINT DF_BILRG_LabEmrLabelOutboundQueue_CreatedAt DEFAULT('3000-01-01'),
    LastRetryAt DATETIME NOT NULL CONSTRAINT DF_BILRG_LabEmrLabelOutboundQueue_LastRetryAt DEFAULT('3000-01-01'),
    ProcessedAt DATETIME NOT NULL CONSTRAINT DF_BILRG_LabEmrLabelOutboundQueue_ProcessedAt DEFAULT('3000-01-01'),

    CONSTRAINT PK_BILRG_LabEmrLabelOutboundQueue PRIMARY KEY CLUSTERED (QueueId)
);
GO

CREATE INDEX IX_BILRG_LabEmrLabelOutboundQueue_Processable
    ON BILRG_LabEmrLabelOutboundQueue (Status, RetryCount, CreatedAt);
GO
