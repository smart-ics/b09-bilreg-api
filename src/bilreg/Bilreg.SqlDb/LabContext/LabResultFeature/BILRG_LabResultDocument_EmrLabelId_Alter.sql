-- Migration: Add EmrLabelId column to BILRG_LabResultDocument table
-- Slice: P2-S03 (Code: LAB-EMR-HASIL-LAB-LABEL-SHARED-QUEUE)

IF COL_LENGTH('BILRG_LabResultDocument', 'EmrLabelId') IS NULL
BEGIN
    ALTER TABLE BILRG_LabResultDocument
        ADD EmrLabelId VARCHAR(30) NOT NULL
            CONSTRAINT DF_BILRG_LabResultDocument_EmrLabelId DEFAULT('');
END
GO
