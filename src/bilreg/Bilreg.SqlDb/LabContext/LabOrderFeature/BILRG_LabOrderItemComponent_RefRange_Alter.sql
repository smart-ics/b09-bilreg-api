IF COL_LENGTH('BILRG_LabOrderItemComponent', 'RefRangeLow') IS NULL
BEGIN
    ALTER TABLE BILRG_LabOrderItemComponent
        ADD RefRangeLow DECIMAL(18, 6) NULL;
END
ELSE IF COLUMNPROPERTY(OBJECT_ID('BILRG_LabOrderItemComponent'), 'RefRangeLow', 'AllowsNull') = 0
BEGIN
    ALTER TABLE BILRG_LabOrderItemComponent
        ALTER COLUMN RefRangeLow DECIMAL(18, 6) NULL;
END;
GO

IF COL_LENGTH('BILRG_LabOrderItemComponent', 'RefRangeHigh') IS NULL
BEGIN
    ALTER TABLE BILRG_LabOrderItemComponent
        ADD RefRangeHigh DECIMAL(18, 6) NULL;
END
ELSE IF COLUMNPROPERTY(OBJECT_ID('BILRG_LabOrderItemComponent'), 'RefRangeHigh', 'AllowsNull') = 0
BEGIN
    ALTER TABLE BILRG_LabOrderItemComponent
        ALTER COLUMN RefRangeHigh DECIMAL(18, 6) NULL;
END;
GO

IF COL_LENGTH('BILRG_LabOrderItemComponent', 'CritLow') IS NULL
BEGIN
    ALTER TABLE BILRG_LabOrderItemComponent
        ADD CritLow DECIMAL(18, 6) NULL;
END
ELSE IF COLUMNPROPERTY(OBJECT_ID('BILRG_LabOrderItemComponent'), 'CritLow', 'AllowsNull') = 0
BEGIN
    ALTER TABLE BILRG_LabOrderItemComponent
        ALTER COLUMN CritLow DECIMAL(18, 6) NULL;
END;
GO

IF COL_LENGTH('BILRG_LabOrderItemComponent', 'CritHigh') IS NULL
BEGIN
    ALTER TABLE BILRG_LabOrderItemComponent
        ADD CritHigh DECIMAL(18, 6) NULL;
END
ELSE IF COLUMNPROPERTY(OBJECT_ID('BILRG_LabOrderItemComponent'), 'CritHigh', 'AllowsNull') = 0
BEGIN
    ALTER TABLE BILRG_LabOrderItemComponent
        ALTER COLUMN CritHigh DECIMAL(18, 6) NULL;
END;
GO
