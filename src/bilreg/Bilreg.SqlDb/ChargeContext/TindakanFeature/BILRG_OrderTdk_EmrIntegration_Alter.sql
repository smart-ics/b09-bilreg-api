----------------------------------------------------------------------------------------------------------------------------------
-- Migration Script: BILRG_OrderTdk_EmrIntegration_Alter.sql
-- Phase: P1-S04 - Perluasan Skema SQL BILRG_OrderTdk, Domain Model OrderTdkModel, dan Persistence Layer
-- Description: Menambahkan kolom Qty, ChartId, ChartOrderId, ReffId, NoUrut dan memperluas FreeTextOrder ke VARCHAR(255)
--              pada tabel BILRG_OrderTdk untuk integrasi Order Tindakan dari EMR SOAP.
-- Catatan: Script ini ADDITIF dan IDEMPOTEN.
----------------------------------------------------------------------------------------------------------------------------------

-- 1. Perluas kolom FreeTextOrder menjadi VARCHAR(255)
IF EXISTS (
    SELECT 1 
    FROM sys.columns c
    INNER JOIN sys.types t ON c.user_type_id = t.user_type_id
    WHERE c.object_id = OBJECT_ID(N'[dbo].[BILRG_OrderTdk]') 
      AND c.name = 'FreeTextOrder'
      AND c.max_length < 255
)
BEGIN
    ALTER TABLE dbo.BILRG_OrderTdk
    ALTER COLUMN FreeTextOrder VARCHAR(255) NOT NULL;
END
GO

-- 2. Tambah kolom Qty jika belum ada
IF COL_LENGTH('dbo.BILRG_OrderTdk', 'Qty') IS NULL
BEGIN
    ALTER TABLE dbo.BILRG_OrderTdk
    ADD Qty INT NOT NULL CONSTRAINT DF_BILRG_OrderTdk_Qty DEFAULT(1);
END
GO

-- 3. Tambah kolom ChartId jika belum ada
IF COL_LENGTH('dbo.BILRG_OrderTdk', 'ChartId') IS NULL
BEGIN
    ALTER TABLE dbo.BILRG_OrderTdk
    ADD ChartId VARCHAR(20) NOT NULL CONSTRAINT DF_BILRG_OrderTdk_ChartId DEFAULT('');
END
GO

-- 4. Tambah kolom ChartOrderId jika belum ada
IF COL_LENGTH('dbo.BILRG_OrderTdk', 'ChartOrderId') IS NULL
BEGIN
    ALTER TABLE dbo.BILRG_OrderTdk
    ADD ChartOrderId VARCHAR(20) NOT NULL CONSTRAINT DF_BILRG_OrderTdk_ChartOrderId DEFAULT('');
END
GO

-- 5. Tambah kolom ReffId jika belum ada
IF COL_LENGTH('dbo.BILRG_OrderTdk', 'ReffId') IS NULL
BEGIN
    ALTER TABLE dbo.BILRG_OrderTdk
    ADD ReffId VARCHAR(20) NOT NULL CONSTRAINT DF_BILRG_OrderTdk_ReffId DEFAULT('');
END
GO

-- 6. Tambah kolom NoUrut jika belum ada
IF COL_LENGTH('dbo.BILRG_OrderTdk', 'NoUrut') IS NULL
BEGIN
    ALTER TABLE dbo.BILRG_OrderTdk
    ADD NoUrut INT NOT NULL CONSTRAINT DF_BILRG_OrderTdk_NoUrut DEFAULT(0);
END
GO

-- 7. Tambahkan Index untuk performa query pencarian per RegId dan korelasi EMR (ChartOrderId, ReffId)
IF NOT EXISTS (SELECT * FROM sys.indexes WHERE object_id = OBJECT_ID(N'[dbo].[BILRG_OrderTdk]') AND name = N'IX_BILRG_OrderTdk_RegId')
BEGIN
    CREATE NONCLUSTERED INDEX IX_BILRG_OrderTdk_RegId
    ON dbo.BILRG_OrderTdk (RegId);
END
GO

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE object_id = OBJECT_ID(N'[dbo].[BILRG_OrderTdk]') AND name = N'IX_BILRG_OrderTdk_ChartOrderId_ReffId')
BEGIN
    CREATE NONCLUSTERED INDEX IX_BILRG_OrderTdk_ChartOrderId_ReffId
    ON dbo.BILRG_OrderTdk (ChartOrderId, ReffId);
END
GO
