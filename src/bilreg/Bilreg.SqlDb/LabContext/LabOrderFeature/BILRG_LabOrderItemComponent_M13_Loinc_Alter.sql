IF COL_LENGTH('BILRG_LabOrderItemComponent', 'LoincCode') IS NULL
BEGIN
    ALTER TABLE BILRG_LabOrderItemComponent
        ADD LoincCode VARCHAR(20) NULL;
END
ELSE IF COLUMNPROPERTY(OBJECT_ID('BILRG_LabOrderItemComponent'), 'LoincCode', 'AllowsNull') = 0
BEGIN
    ALTER TABLE BILRG_LabOrderItemComponent
        ALTER COLUMN LoincCode VARCHAR(20) NULL;
END;
GO

IF COL_LENGTH('BILRG_LabOrderItemComponent', 'LoincScale') IS NULL
BEGIN
    ALTER TABLE BILRG_LabOrderItemComponent
        ADD LoincScale VARCHAR(20) NULL;
END
ELSE IF COLUMNPROPERTY(OBJECT_ID('BILRG_LabOrderItemComponent'), 'LoincScale', 'AllowsNull') = 0
BEGIN
    ALTER TABLE BILRG_LabOrderItemComponent
        ALTER COLUMN LoincScale VARCHAR(20) NULL;
END;
GO
