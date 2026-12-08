-- Migration: Tambah kolom Two-Step Hybrid Bypass CITO & indeks antrean EMR Sign-Off pada BILRG_PreOpClearance
-- Merealisasikan OC-KMO-PREOP-CLEARANCE-ARCHITECTURE.md §4.5.1, §4.5.3, TD-07, TD-11

IF COL_LENGTH('BILRG_PreOpClearance', 'OverrideRecordedByUserId') IS NULL
BEGIN
    ALTER TABLE BILRG_PreOpClearance
        ADD OverrideRecordedByUserId VARCHAR(50) NOT NULL
            CONSTRAINT DF_BILRG_PreOpClearance_OverrideRecordedByUserId DEFAULT('')
END

IF COL_LENGTH('BILRG_PreOpClearance', 'StatusSignOffOverrideEmr') IS NULL
BEGIN
    ALTER TABLE BILRG_PreOpClearance
        ADD StatusSignOffOverrideEmr INT NOT NULL
            CONSTRAINT DF_BILRG_PreOpClearance_StatusSignOffOverrideEmr DEFAULT(0)
END

IF COL_LENGTH('BILRG_PreOpClearance', 'EmrClinicalReason') IS NULL
BEGIN
    ALTER TABLE BILRG_PreOpClearance
        ADD EmrClinicalReason VARCHAR(500) NOT NULL
            CONSTRAINT DF_BILRG_PreOpClearance_EmrClinicalReason DEFAULT('')
END

IF COL_LENGTH('BILRG_PreOpClearance', 'EmrSignOffAt') IS NULL
BEGIN
    ALTER TABLE BILRG_PreOpClearance
        ADD EmrSignOffAt DATETIME NOT NULL
            CONSTRAINT DF_BILRG_PreOpClearance_EmrSignOffAt DEFAULT('3000-01-01')
END
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE name = 'IX_BILRG_PreOpClearance_PendingEmrSignOff'
      AND object_id = OBJECT_ID('BILRG_PreOpClearance')
)
BEGIN
    EXEC sp_executesql N'
        CREATE NONCLUSTERED INDEX IX_BILRG_PreOpClearance_PendingEmrSignOff
            ON BILRG_PreOpClearance (StatusSignOffOverrideEmr, DokterOverrideId, CompletedAt DESC)
            INCLUDE (ScheduleOpId, OrderOpId, RegId, AlasanOverride, OverrideRecordedByUserId)
            WHERE StatusSignOffOverrideEmr = 1 AND VodDate = ''3000-01-01'';
    '
END
GO
