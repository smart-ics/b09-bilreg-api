IF COL_LENGTH('BILRG_LabOrderItem', 'SpecimenId') IS NULL
BEGIN
    ALTER TABLE BILRG_LabOrderItem
        ADD SpecimenId VARCHAR(10) NULL;
END;
GO

IF COL_LENGTH('BILRG_LabOrderItem', 'SnomedSpecimenCode') IS NULL
BEGIN
    ALTER TABLE BILRG_LabOrderItem
        ADD SnomedSpecimenCode VARCHAR(30) NULL;
END;
GO
