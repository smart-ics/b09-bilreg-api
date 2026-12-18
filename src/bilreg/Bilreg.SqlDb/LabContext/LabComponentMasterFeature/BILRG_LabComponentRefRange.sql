CREATE TABLE BILRG_LabComponentRefRange (
    ComponentId VARCHAR(7) NOT NULL CONSTRAINT DF_BILRG_LabComponentRefRange_ComponentId DEFAULT(''),
    RuleNo INT NOT NULL CONSTRAINT DF_BILRG_LabComponentRefRange_RuleNo DEFAULT(0),
    Gender VARCHAR(10) NOT NULL CONSTRAINT DF_BILRG_LabComponentRefRange_Gender DEFAULT('Any'),
    AgeUnit INT NOT NULL CONSTRAINT DF_BILRG_LabComponentRefRange_AgeUnit DEFAULT(0),
    MinAge DECIMAL(18, 4) NOT NULL CONSTRAINT DF_BILRG_LabComponentRefRange_MinAge DEFAULT(0),
    MaxAge DECIMAL(18, 4) NULL,
    NormalLow DECIMAL(18, 6) NULL,
    NormalHigh DECIMAL(18, 6) NULL,
    CritLow DECIMAL(18, 6) NULL,
    CritHigh DECIMAL(18, 6) NULL,
    ReferenceRangeText VARCHAR(200) NOT NULL CONSTRAINT DF_BILRG_LabComponentRefRange_ReferenceRangeText DEFAULT(''),

    CONSTRAINT PK_BILRG_LabComponentRefRange PRIMARY KEY CLUSTERED (ComponentId, RuleNo)
);
GO

CREATE NONCLUSTERED INDEX IX_BILRG_LabComponentRefRange_Lookup
    ON BILRG_LabComponentRefRange(ComponentId, Gender, AgeUnit, MinAge);
GO
