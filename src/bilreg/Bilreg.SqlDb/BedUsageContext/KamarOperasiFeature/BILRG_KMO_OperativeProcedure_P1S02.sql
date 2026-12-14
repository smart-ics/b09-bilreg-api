/* P1-S02 KMO persistence foundation. Idempotent SQL Server deployment. */
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;

IF COL_LENGTH('BILRG_OpCase', 'StatusMaterialUsage') IS NULL
    ALTER TABLE BILRG_OpCase ADD StatusMaterialUsage VARCHAR(32) NOT NULL CONSTRAINT DF_BILRG_OpCase_StatusMaterialUsage DEFAULT('NO_MATERIAL');
IF COL_LENGTH('BILRG_OpCase', 'StatusBilling') IS NULL
    ALTER TABLE BILRG_OpCase ADD StatusBilling VARCHAR(32) NOT NULL CONSTRAINT DF_BILRG_OpCase_StatusBilling DEFAULT('PENDING');
IF COL_LENGTH('BILRG_OpCase', 'StatusEmr') IS NULL
    ALTER TABLE BILRG_OpCase ADD StatusEmr VARCHAR(32) NOT NULL CONSTRAINT DF_BILRG_OpCase_StatusEmr DEFAULT('NOT_STARTED');
IF COL_LENGTH('BILRG_OpCase', 'WhoChecklistJson') IS NULL
    ALTER TABLE BILRG_OpCase ADD WhoChecklistJson VARCHAR(MAX) NOT NULL CONSTRAINT DF_BILRG_OpCase_WhoChecklistJson DEFAULT('');
IF COL_LENGTH('BILRG_OpCase', 'ActualTeamJson') IS NULL
    ALTER TABLE BILRG_OpCase ADD ActualTeamJson VARCHAR(MAX) NOT NULL CONSTRAINT DF_BILRG_OpCase_ActualTeamJson DEFAULT('');
IF COL_LENGTH('BILRG_OpCase', 'RoomInDate') IS NULL
    ALTER TABLE BILRG_OpCase ADD RoomInDate DATETIME NOT NULL CONSTRAINT DF_BILRG_OpCase_RoomInDate DEFAULT('3000-01-01');
IF COL_LENGTH('BILRG_OpCase', 'RoomOutDate') IS NULL
    ALTER TABLE BILRG_OpCase ADD RoomOutDate DATETIME NOT NULL CONSTRAINT DF_BILRG_OpCase_RoomOutDate DEFAULT('3000-01-01');
IF COL_LENGTH('BILRG_OpCase', 'EarlyExitReason') IS NULL
    ALTER TABLE BILRG_OpCase ADD EarlyExitReason VARCHAR(500) NOT NULL CONSTRAINT DF_BILRG_OpCase_EarlyExitReason DEFAULT('');
IF COL_LENGTH('BILRG_OpCase', 'EmrReferenceId') IS NULL
    ALTER TABLE BILRG_OpCase ADD EmrReferenceId VARCHAR(64) NOT NULL CONSTRAINT DF_BILRG_OpCase_EmrReferenceId DEFAULT('');

IF OBJECT_ID('BILRG_OperativeProcedureMaterial', 'U') IS NULL
BEGIN
    CREATE TABLE BILRG_OperativeProcedureMaterial
    (
        MaterialId VARCHAR(26) NOT NULL CONSTRAINT PK_BILRG_OperativeProcedureMaterial PRIMARY KEY,
        OrderOpId VARCHAR(26) NOT NULL,
        RegId VARCHAR(10) NOT NULL CONSTRAINT DF_BILRG_OperativeProcedureMaterial_RegId DEFAULT(''),
        ProsedurId VARCHAR(26) NOT NULL CONSTRAINT DF_BILRG_OperativeProcedureMaterial_ProsedurId DEFAULT(''),
        MaterialStatus VARCHAR(40) NOT NULL CONSTRAINT DF_BILRG_OperativeProcedureMaterial_Status DEFAULT('NO_MATERIAL'),
        MaterialVersion BIGINT NOT NULL CONSTRAINT DF_BILRG_OperativeProcedureMaterial_Version DEFAULT(0),
        FinalizedAt DATETIME NOT NULL CONSTRAINT DF_BILRG_OperativeProcedureMaterial_FinalizedAt DEFAULT('3000-01-01'),
        FinalizedBy VARCHAR(50) NOT NULL CONSTRAINT DF_BILRG_OperativeProcedureMaterial_FinalizedBy DEFAULT(''),
        PendingDueAt DATETIME NOT NULL CONSTRAINT DF_BILRG_OperativeProcedureMaterial_PendingDueAt DEFAULT('3000-01-01'),
        OverrideReason VARCHAR(500) NOT NULL CONSTRAINT DF_BILRG_OperativeProcedureMaterial_OverrideReason DEFAULT(''),
        CreatedAt DATETIME NOT NULL CONSTRAINT DF_BILRG_OperativeProcedureMaterial_CreatedAt DEFAULT(GETDATE()),
        UpdatedAt DATETIME NOT NULL CONSTRAINT DF_BILRG_OperativeProcedureMaterial_UpdatedAt DEFAULT(GETDATE()),
        CONSTRAINT UQ_BILRG_OperativeProcedureMaterial_OrderOp UNIQUE(OrderOpId)
    );
    CREATE INDEX IX_BILRG_OperativeProcedureMaterial_StatusDue ON BILRG_OperativeProcedureMaterial(MaterialStatus, PendingDueAt);
END;

IF COL_LENGTH('BILRG_OperativeProcedureMaterial', 'CreatedAt') IS NULL
    ALTER TABLE BILRG_OperativeProcedureMaterial ADD CreatedAt DATETIME NOT NULL CONSTRAINT DF_BILRG_OperativeProcedureMaterial_CreatedAt DEFAULT(GETDATE());
IF COL_LENGTH('BILRG_OperativeProcedureMaterial', 'UpdatedAt') IS NULL
    ALTER TABLE BILRG_OperativeProcedureMaterial ADD UpdatedAt DATETIME NOT NULL CONSTRAINT DF_BILRG_OperativeProcedureMaterial_UpdatedAt DEFAULT(GETDATE());

IF OBJECT_ID('BILRG_OperativeProcedureMaterialLine', 'U') IS NULL
BEGIN
    CREATE TABLE BILRG_OperativeProcedureMaterialLine
    (
        MaterialLineId VARCHAR(26) NOT NULL CONSTRAINT PK_BILRG_OperativeProcedureMaterialLine PRIMARY KEY,
        MaterialId VARCHAR(26) NOT NULL,
        LineType VARCHAR(20) NOT NULL CONSTRAINT DF_BILRG_OperativeProcedureMaterialLine_LineType DEFAULT('INVENTORY'),
        MaterialType VARCHAR(20) NOT NULL CONSTRAINT DF_BILRG_OperativeProcedureMaterialLine_MaterialType DEFAULT('BMHP'),
        BrgId VARCHAR(26) NOT NULL CONSTRAINT DF_BILRG_OperativeProcedureMaterialLine_BrgId DEFAULT(''),
        Quantity DECIMAL(18,4) NOT NULL CONSTRAINT DF_BILRG_OperativeProcedureMaterialLine_Quantity DEFAULT(0),
        CostClassification VARCHAR(20) NOT NULL CONSTRAINT DF_BILRG_OperativeProcedureMaterialLine_Classification DEFAULT('BIAYA_RS'),
        SourceServiceId VARCHAR(26) NOT NULL CONSTRAINT DF_BILRG_OperativeProcedureMaterialLine_SourceServiceId DEFAULT(''),
        PhysicalNoBatch VARCHAR(100) NOT NULL CONSTRAINT DF_BILRG_OperativeProcedureMaterialLine_PhysicalNoBatch DEFAULT(''),
        PhysicalTglEd DATETIME NOT NULL CONSTRAINT DF_BILRG_OperativeProcedureMaterialLine_PhysicalTglEd DEFAULT('3000-01-01'),
        StockBatchId VARCHAR(100) NOT NULL CONSTRAINT DF_BILRG_OperativeProcedureMaterialLine_StockBatchId DEFAULT(''),
        TargetStockLayer VARCHAR(30) NOT NULL CONSTRAINT DF_BILRG_OperativeProcedureMaterialLine_TargetLayer DEFAULT(''),
        PostingReference VARCHAR(100) NOT NULL CONSTRAINT DF_BILRG_OperativeProcedureMaterialLine_PostingReference DEFAULT(''),
        ReversalReference VARCHAR(100) NOT NULL CONSTRAINT DF_BILRG_OperativeProcedureMaterialLine_ReversalReference DEFAULT(''),
        LineVersion BIGINT NOT NULL CONSTRAINT DF_BILRG_OperativeProcedureMaterialLine_Version DEFAULT(0),
        IsPosted BIT NOT NULL CONSTRAINT DF_BILRG_OperativeProcedureMaterialLine_IsPosted DEFAULT(0),
        CONSTRAINT FK_BILRG_OperativeProcedureMaterialLine_Header FOREIGN KEY(MaterialId) REFERENCES BILRG_OperativeProcedureMaterial(MaterialId)
    );
    CREATE INDEX IX_BILRG_OperativeProcedureMaterialLine_Material ON BILRG_OperativeProcedureMaterialLine(MaterialId);
    CREATE INDEX IX_BILRG_OperativeProcedureMaterialLine_Posting ON BILRG_OperativeProcedureMaterialLine(PostingReference);
END;

IF COL_LENGTH('BILRG_OperativeProcedureMaterialLine', 'MaterialType') IS NULL
    ALTER TABLE BILRG_OperativeProcedureMaterialLine ADD MaterialType VARCHAR(20) NOT NULL CONSTRAINT DF_BILRG_OperativeProcedureMaterialLine_MaterialType DEFAULT('BMHP');

IF OBJECT_ID('BILRG_OperativeProcedureAudit', 'U') IS NULL
BEGIN
    CREATE TABLE BILRG_OperativeProcedureAudit
    (
        AuditId VARCHAR(26) NOT NULL CONSTRAINT PK_BILRG_OperativeProcedureAudit PRIMARY KEY,
        OrderOpId VARCHAR(26) NOT NULL,
        MaterialId VARCHAR(26) NOT NULL CONSTRAINT DF_BILRG_OperativeProcedureAudit_MaterialId DEFAULT(''),
        Action VARCHAR(40) NOT NULL,
        ActorId VARCHAR(50) NOT NULL,
        OccurredAt DATETIME NOT NULL,
        Reason VARCHAR(500) NOT NULL CONSTRAINT DF_BILRG_OperativeProcedureAudit_Reason DEFAULT(''),
        IdempotencyKey VARCHAR(100) NOT NULL CONSTRAINT DF_BILRG_OperativeProcedureAudit_IdempotencyKey DEFAULT(''),
        AggregateVersion BIGINT NOT NULL CONSTRAINT DF_BILRG_OperativeProcedureAudit_Version DEFAULT(0),
        PostingReference VARCHAR(100) NOT NULL CONSTRAINT DF_BILRG_OperativeProcedureAudit_PostingReference DEFAULT(''),
        Payload VARCHAR(MAX) NOT NULL CONSTRAINT DF_BILRG_OperativeProcedureAudit_Payload DEFAULT('')
    );
    CREATE INDEX IX_BILRG_OperativeProcedureAudit_OrderOp ON BILRG_OperativeProcedureAudit(OrderOpId, OccurredAt);
    CREATE UNIQUE INDEX UX_BILRG_OperativeProcedureAudit_Idempotency ON BILRG_OperativeProcedureAudit(IdempotencyKey) WHERE IdempotencyKey <> '';
END;

IF OBJECT_ID('BILRG_KMO_Config', 'U') IS NULL
BEGIN
    CREATE TABLE BILRG_KMO_Config
    (
        ConfigKey VARCHAR(64) NOT NULL,
        ConfigValue VARCHAR(255) NOT NULL,
        CrtUser VARCHAR(50) NOT NULL CONSTRAINT DF_BILRG_KMO_Config_CrtUser DEFAULT(''),
        CrtDate DATETIME NOT NULL CONSTRAINT DF_BILRG_KMO_Config_CrtDate DEFAULT(GETDATE()),
        UpdUser VARCHAR(50) NOT NULL CONSTRAINT DF_BILRG_KMO_Config_UpdUser DEFAULT(''),
        UpdDate DATETIME NOT NULL CONSTRAINT DF_BILRG_KMO_Config_UpdDate DEFAULT(GETDATE()),
        CONSTRAINT PK_BILRG_KMO_Config PRIMARY KEY(ConfigKey)
    );
END;

IF NOT EXISTS (SELECT 1 FROM BILRG_KMO_Config WHERE ConfigKey = 'KMO_FLOOR_STOCK_LAYANAN_ID')
    INSERT INTO BILRG_KMO_Config(ConfigKey, ConfigValue) VALUES ('KMO_FLOOR_STOCK_LAYANAN_ID', '');
IF NOT EXISTS (SELECT 1 FROM BILRG_KMO_Config WHERE ConfigKey = 'KMO_DEPO_FARMASI_LAYANAN_ID')
    INSERT INTO BILRG_KMO_Config(ConfigKey, ConfigValue) VALUES ('KMO_DEPO_FARMASI_LAYANAN_ID', '');
IF NOT EXISTS (SELECT 1 FROM BILRG_KMO_Config WHERE ConfigKey = 'KMO_PENDING_MATERIAL_SLA_HOURS')
    INSERT INTO BILRG_KMO_Config(ConfigKey, ConfigValue) VALUES ('KMO_PENDING_MATERIAL_SLA_HOURS', '24');
