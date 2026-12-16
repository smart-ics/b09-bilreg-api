-- Migration: Add EmrLabelId column to BILRG_Tindakan table
-- Slice: P1-S01 (Code: CHARGE-TINDAKAN-EMR-LABEL)

IF COL_LENGTH('BILRG_Tindakan', 'EmrLabelId') IS NULL
BEGIN
    ALTER TABLE BILRG_Tindakan
        ADD EmrLabelId VARCHAR(30) NOT NULL
            CONSTRAINT DF_BILRG_Tindakan_EmrLabelId DEFAULT('');
END
GO
