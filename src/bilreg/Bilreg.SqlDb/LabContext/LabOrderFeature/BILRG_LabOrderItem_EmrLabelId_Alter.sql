-- Migration: Add EmrLabelId column to BILRG_LabOrderItem table
-- Slice: P1-S01 (Code: LAB-ORDER-MEDICAL-PROCEDURE-EMR-LABEL)

IF COL_LENGTH('BILRG_LabOrderItem', 'EmrLabelId') IS NULL
BEGIN
    ALTER TABLE BILRG_LabOrderItem
        ADD EmrLabelId VARCHAR(30) NOT NULL
            CONSTRAINT DF_BILRG_LabOrderItem_EmrLabelId DEFAULT('');
END
GO
