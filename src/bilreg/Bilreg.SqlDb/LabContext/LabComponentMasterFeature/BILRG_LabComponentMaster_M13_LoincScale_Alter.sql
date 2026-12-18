IF COL_LENGTH('BILRG_LabComponentMaster', 'LoincScale') IS NULL
BEGIN
    ALTER TABLE BILRG_LabComponentMaster
        ADD LoincScale VARCHAR(20) NULL;
END
ELSE IF COLUMNPROPERTY(OBJECT_ID('BILRG_LabComponentMaster'), 'LoincScale', 'AllowsNull') = 0
BEGIN
    ALTER TABLE BILRG_LabComponentMaster
        ALTER COLUMN LoincScale VARCHAR(20) NULL;
END;
GO
