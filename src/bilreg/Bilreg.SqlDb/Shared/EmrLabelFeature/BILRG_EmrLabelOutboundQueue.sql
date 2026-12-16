CREATE TABLE BILRG_EmrLabelOutboundQueue (
    QueueId        VARCHAR(12)   NOT NULL CONSTRAINT DF_BILRG_EmrLabelOutboundQueue_QueueId DEFAULT(''),
    RegId          VARCHAR(10)   NOT NULL CONSTRAINT DF_BILRG_EmrLabelOutboundQueue_RegId DEFAULT(''),
    ReffId         VARCHAR(30)   NOT NULL CONSTRAINT DF_BILRG_EmrLabelOutboundQueue_ReffId DEFAULT(''),
    LabelTypeId    VARCHAR(2)    NOT NULL CONSTRAINT DF_BILRG_EmrLabelOutboundQueue_LabelTypeId DEFAULT(''),
    SourceContext  VARCHAR(30)   NOT NULL CONSTRAINT DF_BILRG_EmrLabelOutboundQueue_SourceContext DEFAULT(''),
    TargetEndpoint VARCHAR(100)  NOT NULL CONSTRAINT DF_BILRG_EmrLabelOutboundQueue_TargetEndpoint DEFAULT(''),
    PayloadJson    NVARCHAR(MAX) NOT NULL CONSTRAINT DF_BILRG_EmrLabelOutboundQueue_PayloadJson DEFAULT(''),
    Status         INT           NOT NULL CONSTRAINT DF_BILRG_EmrLabelOutboundQueue_Status DEFAULT(0),
    RetryCount     INT           NOT NULL CONSTRAINT DF_BILRG_EmrLabelOutboundQueue_RetryCount DEFAULT(0),
    LastError      VARCHAR(500)  NOT NULL CONSTRAINT DF_BILRG_EmrLabelOutboundQueue_LastError DEFAULT(''),
    CreatedAt      DATETIME      NOT NULL CONSTRAINT DF_BILRG_EmrLabelOutboundQueue_CreatedAt DEFAULT('3000-01-01'),
    LastRetryAt    DATETIME      NOT NULL CONSTRAINT DF_BILRG_EmrLabelOutboundQueue_LastRetryAt DEFAULT('3000-01-01'),
    ProcessedAt    DATETIME      NOT NULL CONSTRAINT DF_BILRG_EmrLabelOutboundQueue_ProcessedAt DEFAULT('3000-01-01'),

    CONSTRAINT PK_BILRG_EmrLabelOutboundQueue PRIMARY KEY CLUSTERED (QueueId)
);
GO

CREATE NONCLUSTERED INDEX IX_BILRG_EmrLabelOutboundQueue_Processable
    ON BILRG_EmrLabelOutboundQueue (Status, RetryCount, CreatedAt, QueueId);
GO

CREATE NONCLUSTERED INDEX IX_BILRG_EmrLabelOutboundQueue_Reff
    ON BILRG_EmrLabelOutboundQueue (ReffId, LabelTypeId, Status);
GO
