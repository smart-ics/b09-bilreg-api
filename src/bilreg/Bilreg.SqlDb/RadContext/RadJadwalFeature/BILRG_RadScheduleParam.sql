SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'BILRG_RadScheduleParam')
BEGIN
    CREATE TABLE BILRG_RadScheduleParam (
        ScheduleParamId VARCHAR(26) NOT NULL CONSTRAINT DF_BILRG_RadScheduleParam_ScheduleParamId DEFAULT(''),
        Modality VARCHAR(20) NOT NULL CONSTRAINT DF_BILRG_RadScheduleParam_Modality DEFAULT(''),
        TarifId VARCHAR(12) NOT NULL CONSTRAINT DF_BILRG_RadScheduleParam_TarifId DEFAULT(''),
        TarifName VARCHAR(100) NOT NULL CONSTRAINT DF_BILRG_RadScheduleParam_TarifName DEFAULT(''),
        DurationMinutes INT NOT NULL CONSTRAINT DF_BILRG_RadScheduleParam_DurationMinutes DEFAULT(0),
        TurnaroundBufferMinutes INT NOT NULL CONSTRAINT DF_BILRG_RadScheduleParam_TurnaroundBufferMinutes DEFAULT(0),
        PreparationNotes VARCHAR(1000) NOT NULL CONSTRAINT DF_BILRG_RadScheduleParam_PreparationNotes DEFAULT(''),
        LabRequirements VARCHAR(500) NOT NULL CONSTRAINT DF_BILRG_RadScheduleParam_LabRequirements DEFAULT(''),
        IsActive BIT NOT NULL CONSTRAINT DF_BILRG_RadScheduleParam_IsActive DEFAULT(1),

        CrtUser VARCHAR(50) NOT NULL CONSTRAINT DF_BILRG_RadScheduleParam_CrtUser DEFAULT(''),
        CrtDate DATETIME NOT NULL CONSTRAINT DF_BILRG_RadScheduleParam_CrtDate DEFAULT('3000-01-01'),
        UpdUser VARCHAR(50) NOT NULL CONSTRAINT DF_BILRG_RadScheduleParam_UpdUser DEFAULT(''),
        UpdDate DATETIME NOT NULL CONSTRAINT DF_BILRG_RadScheduleParam_UpdDate DEFAULT('3000-01-01'),

        CONSTRAINT PK_BILRG_RadScheduleParam PRIMARY KEY CLUSTERED (ScheduleParamId),
        CONSTRAINT UQ_BILRG_RadScheduleParam_Modality_TarifId UNIQUE NONCLUSTERED (Modality, TarifId)
    );
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = 'IX_BILRG_RadScheduleParam_Modality' AND object_id = OBJECT_ID('BILRG_RadScheduleParam')
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_BILRG_RadScheduleParam_Modality
        ON BILRG_RadScheduleParam(Modality, IsActive);
END
GO
