-- Tambahkan kolom baru pendukung Pertanggungjawaban Kas (LapKas), selisih/supervisor, dan audit void/reopen shift
IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('BILRG_KasirShift') AND name = 'NoLapKas')
BEGIN
    ALTER TABLE BILRG_KasirShift ADD NoLapKas VARCHAR(15) NOT NULL CONSTRAINT DF_BILRG_KasirShift_NoLapKas DEFAULT('');
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('BILRG_KasirShift') AND name = 'IsLapKasKosong')
BEGIN
    ALTER TABLE BILRG_KasirShift ADD IsLapKasKosong BIT NOT NULL CONSTRAINT DF_BILRG_KasirShift_IsLapKasKosong DEFAULT(0);
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('BILRG_KasirShift') AND name = 'KeteranganSelisih')
BEGIN
    ALTER TABLE BILRG_KasirShift ADD KeteranganSelisih VARCHAR(255) NOT NULL CONSTRAINT DF_BILRG_KasirShift_KeteranganSelisih DEFAULT('');
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('BILRG_KasirShift') AND name = 'SupervisorId')
BEGIN
    ALTER TABLE BILRG_KasirShift ADD SupervisorId VARCHAR(50) NOT NULL CONSTRAINT DF_BILRG_KasirShift_SupervisorId DEFAULT('');
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('BILRG_KasirShift') AND name = 'LastVoidedLapKas')
BEGIN
    ALTER TABLE BILRG_KasirShift ADD LastVoidedLapKas VARCHAR(15) NOT NULL CONSTRAINT DF_BILRG_KasirShift_LastVoidedLapKas DEFAULT('');
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('BILRG_KasirShift') AND name = 'TglVoid')
BEGIN
    ALTER TABLE BILRG_KasirShift ADD TglVoid VARCHAR(10) NOT NULL CONSTRAINT DF_BILRG_KasirShift_TglVoid DEFAULT('3000-01-01');
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('BILRG_KasirShift') AND name = 'JamVoid')
BEGIN
    ALTER TABLE BILRG_KasirShift ADD JamVoid VARCHAR(8) NOT NULL CONSTRAINT DF_BILRG_KasirShift_JamVoid DEFAULT('00:00:00');
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('BILRG_KasirShift') AND name = 'PetugasVoid')
BEGIN
    ALTER TABLE BILRG_KasirShift ADD PetugasVoid VARCHAR(50) NOT NULL CONSTRAINT DF_BILRG_KasirShift_PetugasVoid DEFAULT('');
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID('BILRG_KasirShift') AND name = 'AlasanVoid')
BEGIN
    ALTER TABLE BILRG_KasirShift ADD AlasanVoid VARCHAR(255) NOT NULL CONSTRAINT DF_BILRG_KasirShift_AlasanVoid DEFAULT('');
END
GO

IF COL_LENGTH('BILRG_KasirShift', 'KasirName') IS NULL
BEGIN
    ALTER TABLE BILRG_KasirShift
        ADD KasirName VARCHAR(64) NOT NULL CONSTRAINT DF_BILRG_KasirShift_KasirName DEFAULT('');
END
GO
