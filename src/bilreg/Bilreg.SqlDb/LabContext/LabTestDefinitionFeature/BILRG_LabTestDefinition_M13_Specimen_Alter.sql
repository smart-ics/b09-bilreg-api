IF COL_LENGTH('BILRG_LabTestDefinition', 'SpecimenId') IS NULL
BEGIN
    ALTER TABLE BILRG_LabTestDefinition
        ADD SpecimenId VARCHAR(10) NULL;
END;
GO

IF COL_LENGTH('BILRG_LabTestDefinition', 'SnomedSpecimenCode') IS NULL
BEGIN
    ALTER TABLE BILRG_LabTestDefinition
        ADD SnomedSpecimenCode VARCHAR(30) NULL;
END;
GO
