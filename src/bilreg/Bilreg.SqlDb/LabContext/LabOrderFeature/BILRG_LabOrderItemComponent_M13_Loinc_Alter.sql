IF COL_LENGTH('BILRG_LabOrderItemComponent', 'LoincCode') IS NULL
BEGIN
    ALTER TABLE BILRG_LabOrderItemComponent
        ADD LoincCode VARCHAR(20) NULL;
END;
GO

IF COL_LENGTH('BILRG_LabOrderItemComponent', 'LoincScale') IS NULL
BEGIN
    ALTER TABLE BILRG_LabOrderItemComponent
        ADD LoincScale VARCHAR(20) NULL;
END;
GO
