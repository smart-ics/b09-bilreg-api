CREATE TABLE BILRG_LabSpecimenMaster (
    SpecimenId VARCHAR(10) NOT NULL CONSTRAINT DF_BILRG_LabSpecimenMaster_SpecimenId DEFAULT(''),
    SpecimenCode VARCHAR(30) NOT NULL CONSTRAINT DF_BILRG_LabSpecimenMaster_SpecimenCode DEFAULT(''),
    SpecimenName VARCHAR(100) NOT NULL CONSTRAINT DF_BILRG_LabSpecimenMaster_SpecimenName DEFAULT(''),
    SnomedCode VARCHAR(30) NOT NULL CONSTRAINT DF_BILRG_LabSpecimenMaster_SnomedCode DEFAULT(''),
    IsActive BIT NOT NULL CONSTRAINT DF_BILRG_LabSpecimenMaster_IsActive DEFAULT(1),
    CrtUser VARCHAR(50) NOT NULL CONSTRAINT DF_BILRG_LabSpecimenMaster_CrtUser DEFAULT(''),
    CrtDate DATETIME NOT NULL CONSTRAINT DF_BILRG_LabSpecimenMaster_CrtDate DEFAULT('3000-01-01'),
    UpdUser VARCHAR(50) NOT NULL CONSTRAINT DF_BILRG_LabSpecimenMaster_UpdUser DEFAULT(''),
    UpdDate DATETIME NOT NULL CONSTRAINT DF_BILRG_LabSpecimenMaster_UpdDate DEFAULT('3000-01-01'),
    VodUser VARCHAR(50) NOT NULL CONSTRAINT DF_BILRG_LabSpecimenMaster_VodUser DEFAULT(''),
    VodDate DATETIME NOT NULL CONSTRAINT DF_BILRG_LabSpecimenMaster_VodDate DEFAULT('3000-01-01'),

    CONSTRAINT PK_BILRG_LabSpecimenMaster PRIMARY KEY CLUSTERED (SpecimenId)
);
GO

CREATE NONCLUSTERED INDEX IX_BILRG_LabSpecimenMaster_Code
    ON BILRG_LabSpecimenMaster(SpecimenCode);
GO

CREATE NONCLUSTERED INDEX IX_BILRG_LabSpecimenMaster_Active
    ON BILRG_LabSpecimenMaster(IsActive, SpecimenName);
GO
