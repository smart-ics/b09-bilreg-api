CREATE TABLE BILRG_AptWorkstationCall (
    WorkstationId VARCHAR(50) NOT NULL CONSTRAINT DF_BILRG_AptWorkstationCall_WorkstationId DEFAULT(''),
    AntrianId VARCHAR(26) NOT NULL CONSTRAINT DF_BILRG_AptWorkstationCall_AntrianId DEFAULT(''),
    NoUrut INT NOT NULL CONSTRAINT DF_BILRG_AptWorkstationCall_NoUrut DEFAULT(0),
    CalledServicePointId VARCHAR(26) NOT NULL CONSTRAINT DF_BILRG_AptWorkstationCall_CalledServicePointId DEFAULT(''),
    ClaimState INT NOT NULL CONSTRAINT DF_BILRG_AptWorkstationCall_ClaimState DEFAULT(0),
    IsActive BIT NOT NULL CONSTRAINT DF_BILRG_AptWorkstationCall_IsActive DEFAULT(0),
    AnnouncementVersion BIGINT NOT NULL CONSTRAINT DF_BILRG_AptWorkstationCall_AnnouncementVersion DEFAULT(0),
    CalledAt DATETIME NOT NULL CONSTRAINT DF_BILRG_AptWorkstationCall_CalledAt DEFAULT('3000-01-01'),
    ServiceStartedAt DATETIME NOT NULL CONSTRAINT DF_BILRG_AptWorkstationCall_ServiceStartedAt DEFAULT('3000-01-01'),
    ReleasedAt DATETIME NOT NULL CONSTRAINT DF_BILRG_AptWorkstationCall_ReleasedAt DEFAULT('3000-01-01'),
    RowVersion ROWVERSION NOT NULL,
    CrtUser VARCHAR(50) NOT NULL CONSTRAINT DF_BILRG_AptWorkstationCall_CrtUser DEFAULT(''),
    CrtDate DATETIME NOT NULL CONSTRAINT DF_BILRG_AptWorkstationCall_CrtDate DEFAULT('3000-01-01'),
    UpdUser VARCHAR(50) NOT NULL CONSTRAINT DF_BILRG_AptWorkstationCall_UpdUser DEFAULT(''),
    UpdDate DATETIME NOT NULL CONSTRAINT DF_BILRG_AptWorkstationCall_UpdDate DEFAULT('3000-01-01'),
    VodUser VARCHAR(50) NOT NULL CONSTRAINT DF_BILRG_AptWorkstationCall_VodUser DEFAULT(''),
    VodDate DATETIME NOT NULL CONSTRAINT DF_BILRG_AptWorkstationCall_VodDate DEFAULT('3000-01-01'),
    CONSTRAINT PK_BILRG_AptWorkstationCall PRIMARY KEY CLUSTERED (WorkstationId)
);
GO
CREATE INDEX IX_BILRG_AptWorkstationCall_Queue ON BILRG_AptWorkstationCall(AntrianId, NoUrut);
GO
CREATE INDEX IX_BILRG_AptWorkstationCall_ServicePoint_Active ON BILRG_AptWorkstationCall(CalledServicePointId, IsActive);
GO
