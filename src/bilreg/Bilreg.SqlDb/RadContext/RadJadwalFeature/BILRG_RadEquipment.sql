SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'BILRG_RadEquipment')
BEGIN
    CREATE TABLE BILRG_RadEquipment (
        EquipmentId VARCHAR(10) NOT NULL CONSTRAINT DF_BILRG_RadEquipment_EquipmentId DEFAULT(''),
        EquipmentName VARCHAR(100) NOT NULL CONSTRAINT DF_BILRG_RadEquipment_EquipmentName DEFAULT(''),
        Modality VARCHAR(20) NOT NULL CONSTRAINT DF_BILRG_RadEquipment_Modality DEFAULT(''),
        RoomId VARCHAR(10) NOT NULL CONSTRAINT DF_BILRG_RadEquipment_RoomId DEFAULT(''),
        RoomName VARCHAR(100) NOT NULL CONSTRAINT DF_BILRG_RadEquipment_RoomName DEFAULT(''),
        IsActive BIT NOT NULL CONSTRAINT DF_BILRG_RadEquipment_IsActive DEFAULT(1),
        OperationalStatus VARCHAR(20) NOT NULL CONSTRAINT DF_BILRG_RadEquipment_OperationalStatus DEFAULT('Active'),
        SupportsContrast BIT NOT NULL CONSTRAINT DF_BILRG_RadEquipment_SupportsContrast DEFAULT(0),
        CrtUser VARCHAR(50) NOT NULL CONSTRAINT DF_BILRG_RadEquipment_CrtUser DEFAULT(''),
        CrtDate DATETIME NOT NULL CONSTRAINT DF_BILRG_RadEquipment_CrtDate DEFAULT('3000-01-01'),
        UpdUser VARCHAR(50) NOT NULL CONSTRAINT DF_BILRG_RadEquipment_UpdUser DEFAULT(''),
        UpdDate DATETIME NOT NULL CONSTRAINT DF_BILRG_RadEquipment_UpdDate DEFAULT('3000-01-01'),

        CONSTRAINT PK_BILRG_RadEquipment PRIMARY KEY CLUSTERED (EquipmentId)
    );
END
GO

IF COL_LENGTH('BILRG_RadEquipment', 'OperationalStatus') IS NULL
BEGIN
    ALTER TABLE BILRG_RadEquipment
        ADD OperationalStatus VARCHAR(20) NOT NULL
            CONSTRAINT DF_BILRG_RadEquipment_OperationalStatus DEFAULT('Active');
END
GO

IF COL_LENGTH('BILRG_RadEquipment', 'SupportsContrast') IS NULL
BEGIN
    ALTER TABLE BILRG_RadEquipment
        ADD SupportsContrast BIT NOT NULL
            CONSTRAINT DF_BILRG_RadEquipment_SupportsContrast DEFAULT(0);
END
GO

IF COL_LENGTH('BILRG_RadEquipment', 'CrtUser') IS NULL
BEGIN
    ALTER TABLE BILRG_RadEquipment
        ADD CrtUser VARCHAR(50) NOT NULL
            CONSTRAINT DF_BILRG_RadEquipment_CrtUser DEFAULT('');
END
GO

IF COL_LENGTH('BILRG_RadEquipment', 'CrtDate') IS NULL
BEGIN
    ALTER TABLE BILRG_RadEquipment
        ADD CrtDate DATETIME NOT NULL
            CONSTRAINT DF_BILRG_RadEquipment_CrtDate DEFAULT('3000-01-01');
END
GO

IF COL_LENGTH('BILRG_RadEquipment', 'UpdUser') IS NULL
BEGIN
    ALTER TABLE BILRG_RadEquipment
        ADD UpdUser VARCHAR(50) NOT NULL
            CONSTRAINT DF_BILRG_RadEquipment_UpdUser DEFAULT('');
END
GO

IF COL_LENGTH('BILRG_RadEquipment', 'UpdDate') IS NULL
BEGIN
    ALTER TABLE BILRG_RadEquipment
        ADD UpdDate DATETIME NOT NULL
            CONSTRAINT DF_BILRG_RadEquipment_UpdDate DEFAULT('3000-01-01');
END
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = 'IX_BILRG_RadEquipment_Modality' AND object_id = OBJECT_ID('BILRG_RadEquipment')
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_BILRG_RadEquipment_Modality
        ON BILRG_RadEquipment(Modality, IsActive);
END
GO
