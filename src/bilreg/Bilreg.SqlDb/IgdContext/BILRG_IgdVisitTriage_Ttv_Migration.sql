-- Migration: IGD-TRIAGE-TTV
-- Adds 6 nullable Vital Sign (TTV) columns to BILRG_IgdVisitTriage

IF COL_LENGTH('BILRG_IgdVisitTriage', 'Sistole') IS NULL
BEGIN
    ALTER TABLE BILRG_IgdVisitTriage ADD Sistole INT NULL;
END
GO

IF COL_LENGTH('BILRG_IgdVisitTriage', 'Diastole') IS NULL
BEGIN
    ALTER TABLE BILRG_IgdVisitTriage ADD Diastole INT NULL;
END
GO

IF COL_LENGTH('BILRG_IgdVisitTriage', 'HeartRate') IS NULL
BEGIN
    ALTER TABLE BILRG_IgdVisitTriage ADD HeartRate INT NULL;
END
GO

IF COL_LENGTH('BILRG_IgdVisitTriage', 'RespiratoryRate') IS NULL
BEGIN
    ALTER TABLE BILRG_IgdVisitTriage ADD RespiratoryRate INT NULL;
END
GO

IF COL_LENGTH('BILRG_IgdVisitTriage', 'Spo2') IS NULL
BEGIN
    ALTER TABLE BILRG_IgdVisitTriage ADD Spo2 INT NULL;
END
GO

IF COL_LENGTH('BILRG_IgdVisitTriage', 'BodyTemp') IS NULL
BEGIN
    ALTER TABLE BILRG_IgdVisitTriage ADD BodyTemp DECIMAL(4,1) NULL;
END
GO
