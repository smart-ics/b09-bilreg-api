IF COL_LENGTH('BILRG_LabResultItem', 'LoincCode') IS NULL
BEGIN
    ALTER TABLE BILRG_LabResultItem
        ADD LoincCode VARCHAR(20) NULL;
END
ELSE IF COLUMNPROPERTY(OBJECT_ID('BILRG_LabResultItem'), 'LoincCode', 'AllowsNull') = 0
BEGIN
    ALTER TABLE BILRG_LabResultItem
        ALTER COLUMN LoincCode VARCHAR(20) NULL;
END;
GO

IF COL_LENGTH('BILRG_LabResultItem', 'LoincScale') IS NULL
BEGIN
    ALTER TABLE BILRG_LabResultItem
        ADD LoincScale VARCHAR(20) NULL;
END
ELSE IF COLUMNPROPERTY(OBJECT_ID('BILRG_LabResultItem'), 'LoincScale', 'AllowsNull') = 0
BEGIN
    ALTER TABLE BILRG_LabResultItem
        ALTER COLUMN LoincScale VARCHAR(20) NULL;
END;
GO

IF COL_LENGTH('BILRG_LabResultItem', 'ResultTerminologyCode') IS NULL
BEGIN
    ALTER TABLE BILRG_LabResultItem
        ADD ResultTerminologyCode VARCHAR(50) NULL;
END
ELSE IF COLUMNPROPERTY(OBJECT_ID('BILRG_LabResultItem'), 'ResultTerminologyCode', 'AllowsNull') = 0
BEGIN
    ALTER TABLE BILRG_LabResultItem
        ALTER COLUMN ResultTerminologyCode VARCHAR(50) NULL;
END;
GO
