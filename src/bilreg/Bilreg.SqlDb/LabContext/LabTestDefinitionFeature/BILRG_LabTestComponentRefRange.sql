CREATE TABLE BILRG_LabTestComponentRefRange (
    TestDefinitionId VARCHAR(7) NOT NULL CONSTRAINT DF_BILRG_LabTestComponentRefRange_TestDefinitionId DEFAULT(''),
    SequenceNo INT NOT NULL CONSTRAINT DF_BILRG_LabTestComponentRefRange_SequenceNo DEFAULT(0),
    RuleNo INT NOT NULL CONSTRAINT DF_BILRG_LabTestComponentRefRange_RuleNo DEFAULT(0),
    Gender VARCHAR(10) NOT NULL CONSTRAINT DF_BILRG_LabTestComponentRefRange_Gender DEFAULT('Any'),
    AgeUnit INT NOT NULL CONSTRAINT DF_BILRG_LabTestComponentRefRange_AgeUnit DEFAULT(0),
    MinAge DECIMAL(18, 4) NOT NULL CONSTRAINT DF_BILRG_LabTestComponentRefRange_MinAge DEFAULT(0),
    MaxAge DECIMAL(18, 4) NULL,
    NormalLow DECIMAL(18, 6) NULL,
    NormalHigh DECIMAL(18, 6) NULL,
    CritLow DECIMAL(18, 6) NULL,
    CritHigh DECIMAL(18, 6) NULL,
    ReferenceRangeText VARCHAR(200) NOT NULL CONSTRAINT DF_BILRG_LabTestComponentRefRange_ReferenceRangeText DEFAULT(''),

    CONSTRAINT PK_BILRG_LabTestComponentRefRange PRIMARY KEY CLUSTERED (TestDefinitionId, SequenceNo, RuleNo)
);
GO

CREATE NONCLUSTERED INDEX IX_BILRG_LabTestComponentRefRange_Lookup
    ON BILRG_LabTestComponentRefRange(TestDefinitionId, SequenceNo, Gender, AgeUnit, MinAge);
GO
