IF COL_LENGTH('BILRG_LabResultDocument', 'SnomedSpecimenCode') IS NULL
BEGIN
    ALTER TABLE BILRG_LabResultDocument
        ADD SnomedSpecimenCode VARCHAR(30) NULL;
END
ELSE IF COLUMNPROPERTY(OBJECT_ID('BILRG_LabResultDocument'), 'SnomedSpecimenCode', 'AllowsNull') = 0
BEGIN
    ALTER TABLE BILRG_LabResultDocument
        ALTER COLUMN SnomedSpecimenCode VARCHAR(30) NULL;
END;
GO

IF COL_LENGTH('BILRG_LabResultDocument', 'SatuSehatStagingStatus') IS NULL
BEGIN
    ALTER TABLE BILRG_LabResultDocument
        ADD SatuSehatStagingStatus VARCHAR(20) NULL;
END
ELSE IF COLUMNPROPERTY(OBJECT_ID('BILRG_LabResultDocument'), 'SatuSehatStagingStatus', 'AllowsNull') = 0
BEGIN
    ALTER TABLE BILRG_LabResultDocument
        ALTER COLUMN SatuSehatStagingStatus VARCHAR(20) NULL;
END;
GO
