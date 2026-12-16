CREATE TABLE BILRG_LabComponentOption (
    ComponentId VARCHAR(7) NOT NULL CONSTRAINT DF_BILRG_LabComponentOption_ComponentId DEFAULT(''),
    SequenceNo INT NOT NULL CONSTRAINT DF_BILRG_LabComponentOption_SequenceNo DEFAULT(0),
    OptionValue VARCHAR(100) NOT NULL CONSTRAINT DF_BILRG_LabComponentOption_OptionValue DEFAULT(''),
    OptionLabel VARCHAR(150) NOT NULL CONSTRAINT DF_BILRG_LabComponentOption_OptionLabel DEFAULT(''),
    TerminologyCode VARCHAR(30) NOT NULL CONSTRAINT DF_BILRG_LabComponentOption_TerminologyCode DEFAULT(''),
    TerminologySystem VARCHAR(60) NOT NULL CONSTRAINT DF_BILRG_LabComponentOption_TerminologySystem DEFAULT(''),
    IsActive BIT NOT NULL CONSTRAINT DF_BILRG_LabComponentOption_IsActive DEFAULT(1),

    CONSTRAINT PK_BILRG_LabComponentOption PRIMARY KEY CLUSTERED (ComponentId, SequenceNo)
);
GO

CREATE NONCLUSTERED INDEX IX_BILRG_LabComponentOption_Value
    ON BILRG_LabComponentOption(ComponentId, OptionValue);
GO
