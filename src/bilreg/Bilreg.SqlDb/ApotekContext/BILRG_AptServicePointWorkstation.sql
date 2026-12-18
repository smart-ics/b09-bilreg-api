CREATE TABLE BILRG_AptServicePointWorkstation (
    ServicePointId VARCHAR(26) NOT NULL CONSTRAINT DF_BILRG_AptServicePointWorkstation_ServicePointId DEFAULT(''),
    WorkstationId VARCHAR(50) NOT NULL CONSTRAINT DF_BILRG_AptServicePointWorkstation_WorkstationId DEFAULT(''),
    SortOrder INT NOT NULL CONSTRAINT DF_BILRG_AptServicePointWorkstation_SortOrder DEFAULT(0),
    CrtUser VARCHAR(50) NOT NULL CONSTRAINT DF_BILRG_AptServicePointWorkstation_CrtUser DEFAULT(''),
    CrtDate DATETIME NOT NULL CONSTRAINT DF_BILRG_AptServicePointWorkstation_CrtDate DEFAULT('3000-01-01'),
    CONSTRAINT PK_BILRG_AptServicePointWorkstation PRIMARY KEY CLUSTERED (ServicePointId, WorkstationId)
);
GO
CREATE INDEX IX_BILRG_AptServicePointWorkstation_Workstation ON BILRG_AptServicePointWorkstation(WorkstationId, SortOrder);
GO
