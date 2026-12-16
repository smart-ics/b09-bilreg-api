IF COL_LENGTH('BILRG_LabResultItem', 'LoincCode') IS NULL
BEGIN
    ALTER TABLE BILRG_LabResultItem
        ADD LoincCode VARCHAR(20) NULL;
END;
GO

IF COL_LENGTH('BILRG_LabResultItem', 'LoincScale') IS NULL
BEGIN
    ALTER TABLE BILRG_LabResultItem
        ADD LoincScale VARCHAR(20) NULL;
END;
GO

IF COL_LENGTH('BILRG_LabResultItem', 'ResultTerminologyCode') IS NULL
BEGIN
    ALTER TABLE BILRG_LabResultItem
        ADD ResultTerminologyCode VARCHAR(50) NULL;
END;
GO
