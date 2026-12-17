IF COL_LENGTH('BILRG_LabOrderItem', 'SpecimenId') IS NULL
BEGIN
    ALTER TABLE BILRG_LabOrderItem
        ADD SpecimenId VARCHAR(10) NULL;
END
ELSE IF COLUMNPROPERTY(OBJECT_ID('BILRG_LabOrderItem'), 'SpecimenId', 'AllowsNull') = 0
BEGIN
    ALTER TABLE BILRG_LabOrderItem
        ALTER COLUMN SpecimenId VARCHAR(10) NULL;
END;
GO

IF COL_LENGTH('BILRG_LabOrderItem', 'SnomedSpecimenCode') IS NULL
BEGIN
    ALTER TABLE BILRG_LabOrderItem
        ADD SnomedSpecimenCode VARCHAR(30) NULL;
END
ELSE IF COLUMNPROPERTY(OBJECT_ID('BILRG_LabOrderItem'), 'SnomedSpecimenCode', 'AllowsNull') = 0
BEGIN
    ALTER TABLE BILRG_LabOrderItem
        ALTER COLUMN SnomedSpecimenCode VARCHAR(30) NULL;
END;
GO
