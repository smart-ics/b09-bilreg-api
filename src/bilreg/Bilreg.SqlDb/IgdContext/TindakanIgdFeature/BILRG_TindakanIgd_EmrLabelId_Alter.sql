-- Migration: Add EmrLabelId column to BILRG_TindakanIgd table
-- Slice: P1-S01 (Code: CHARGE-TINDAKAN-EMR-LABEL-VOID)

IF COL_LENGTH('BILRG_TindakanIgd', 'EmrLabelId') IS NULL
BEGIN
    ALTER TABLE BILRG_TindakanIgd
        ADD EmrLabelId VARCHAR(30) NOT NULL
            CONSTRAINT DF_BILRG_TindakanIgd_EmrLabelId DEFAULT('');
END
GO
