IF COL_LENGTH('BILRG_LabResultDocument', 'SnomedSpecimenCode') IS NULL
BEGIN
    ALTER TABLE BILRG_LabResultDocument
        ADD SnomedSpecimenCode VARCHAR(30) NULL;
END;
GO

IF COL_LENGTH('BILRG_LabResultDocument', 'SatuSehatStagingStatus') IS NULL
BEGIN
    ALTER TABLE BILRG_LabResultDocument
        ADD SatuSehatStagingStatus VARCHAR(20) NULL;
END;
GO
