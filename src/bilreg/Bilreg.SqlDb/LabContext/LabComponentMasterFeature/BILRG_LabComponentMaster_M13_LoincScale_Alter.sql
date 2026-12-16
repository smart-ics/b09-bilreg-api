IF COL_LENGTH('BILRG_LabComponentMaster', 'LoincScale') IS NULL
BEGIN
    ALTER TABLE BILRG_LabComponentMaster
        ADD LoincScale VARCHAR(20) NULL;
END;
GO
