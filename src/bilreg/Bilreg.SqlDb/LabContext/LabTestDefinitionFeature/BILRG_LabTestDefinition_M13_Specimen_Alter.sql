IF COL_LENGTH('BILRG_LabTestDefinition', 'SpecimenId') IS NULL
BEGIN
    ALTER TABLE BILRG_LabTestDefinition
        ADD SpecimenId VARCHAR(10) NULL;
END
ELSE IF COLUMNPROPERTY(OBJECT_ID('BILRG_LabTestDefinition'), 'SpecimenId', 'AllowsNull') = 0
BEGIN
    ALTER TABLE BILRG_LabTestDefinition
        ALTER COLUMN SpecimenId VARCHAR(10) NULL;
END;
GO

IF COL_LENGTH('BILRG_LabTestDefinition', 'SnomedSpecimenCode') IS NULL
BEGIN
    ALTER TABLE BILRG_LabTestDefinition
        ADD SnomedSpecimenCode VARCHAR(30) NULL;
END
ELSE IF COLUMNPROPERTY(OBJECT_ID('BILRG_LabTestDefinition'), 'SnomedSpecimenCode', 'AllowsNull') = 0
BEGIN
    ALTER TABLE BILRG_LabTestDefinition
        ALTER COLUMN SnomedSpecimenCode VARCHAR(30) NULL;
END;
GO
