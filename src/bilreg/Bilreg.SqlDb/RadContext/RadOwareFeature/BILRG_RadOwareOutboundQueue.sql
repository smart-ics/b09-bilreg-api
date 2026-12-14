CREATE TABLE BILRG_RadOwareOutboundQueue (
    QueueId VARCHAR(12) NOT NULL CONSTRAINT DF_BILRG_RadOwareOutboundQueue_QueueId DEFAULT(''),
    OrderId VARCHAR(13) NOT NULL CONSTRAINT DF_BILRG_RadOwareOutboundQueue_OrderId DEFAULT(''),
    OrderNo VARCHAR(20) NOT NULL CONSTRAINT DF_BILRG_RadOwareOutboundQueue_OrderNo DEFAULT(''),
    AccessionNo VARCHAR(50) NOT NULL CONSTRAINT DF_BILRG_RadOwareOutboundQueue_AccessionNo DEFAULT(''),
    PatientName VARCHAR(60) NOT NULL CONSTRAINT DF_BILRG_RadOwareOutboundQueue_PatientName DEFAULT(''),
    Modality VARCHAR(10) NOT NULL CONSTRAINT DF_BILRG_RadOwareOutboundQueue_Modality DEFAULT(''),
    PayloadJson NVARCHAR(MAX) NOT NULL CONSTRAINT DF_BILRG_RadOwareOutboundQueue_PayloadJson DEFAULT(''),
    QueueStatus INT NOT NULL CONSTRAINT DF_BILRG_RadOwareOutboundQueue_QueueStatus DEFAULT(0),
    RetryCount INT NOT NULL CONSTRAINT DF_BILRG_RadOwareOutboundQueue_RetryCount DEFAULT(0),
    LastRetryDate DATETIME NOT NULL CONSTRAINT DF_BILRG_RadOwareOutboundQueue_LastRetryDate DEFAULT('3000-01-01'),
    ProcessedDate DATETIME NOT NULL CONSTRAINT DF_BILRG_RadOwareOutboundQueue_ProcessedDate DEFAULT('3000-01-01'),
    LastError VARCHAR(200) NOT NULL CONSTRAINT DF_BILRG_RadOwareOutboundQueue_LastError DEFAULT(''),
    CrtDate DATETIME NOT NULL CONSTRAINT DF_BILRG_RadOwareOutboundQueue_CrtDate DEFAULT('3000-01-01'),

    CONSTRAINT PK_BILRG_RadOwareOutboundQueue PRIMARY KEY CLUSTERED (QueueId)
);
GO

CREATE INDEX IX_BILRG_RadOwareOutboundQueue_Status ON BILRG_RadOwareOutboundQueue(QueueStatus, CrtDate);
GO
