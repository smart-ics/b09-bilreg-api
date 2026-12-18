CREATE TABLE BILRG_AptWorkstation (
    WorkstationId VARCHAR(50) NOT NULL CONSTRAINT DF_BILRG_AptWorkstation_WorkstationId DEFAULT(''),
    LayananId VARCHAR(5) NOT NULL CONSTRAINT DF_BILRG_AptWorkstation_LayananId DEFAULT(''),
    WorkstationType INT NOT NULL CONSTRAINT DF_BILRG_AptWorkstation_WorkstationType DEFAULT(1),
    DisplayName VARCHAR(50) NOT NULL CONSTRAINT DF_BILRG_AptWorkstation_DisplayName DEFAULT(''),
    Active BIT NOT NULL CONSTRAINT DF_BILRG_AptWorkstation_Active DEFAULT(1),
    CrtUser VARCHAR(50) NOT NULL CONSTRAINT DF_BILRG_AptWorkstation_CrtUser DEFAULT(''),
    CrtDate DATETIME NOT NULL CONSTRAINT DF_BILRG_AptWorkstation_CrtDate DEFAULT('3000-01-01'),
    UpdUser VARCHAR(50) NOT NULL CONSTRAINT DF_BILRG_AptWorkstation_UpdUser DEFAULT(''),
    UpdDate DATETIME NOT NULL CONSTRAINT DF_BILRG_AptWorkstation_UpdDate DEFAULT('3000-01-01'),
    VodUser VARCHAR(50) NOT NULL CONSTRAINT DF_BILRG_AptWorkstation_VodUser DEFAULT(''),
    VodDate DATETIME NOT NULL CONSTRAINT DF_BILRG_AptWorkstation_VodDate DEFAULT('3000-01-01'),
    CONSTRAINT PK_BILRG_AptWorkstation PRIMARY KEY CLUSTERED (WorkstationId)
);
GO
CREATE INDEX IX_BILRG_AptWorkstation_Layanan_Type ON BILRG_AptWorkstation(LayananId, WorkstationType, Active);
GO
