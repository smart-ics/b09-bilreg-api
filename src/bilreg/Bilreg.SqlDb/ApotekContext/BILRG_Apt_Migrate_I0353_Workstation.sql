-- Idempotent Migration Script: I0353-JD-APT-SIMPLIFIKASI-ANTRIAN
-- Consolidates Apotek Queue around Layanan, stage-aware ServicePoint, and typed Workstation.
-- Safe to re-run on partial or completed database states.
-- Preserves BILRG_AptQueueEntry, BILRG_AptQueueMapping, and BILRG_AptQueueClose untouched.

SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRANSACTION;

-- ============================================================================
-- STEP 1: Alter & Seed BILRG_AptServicePoint (ServiceStage, IntakeScope)
-- ============================================================================
IF COL_LENGTH('BILRG_AptServicePoint', 'ServiceStage') IS NULL
BEGIN
    ALTER TABLE BILRG_AptServicePoint
        ADD ServiceStage INT NOT NULL CONSTRAINT DF_BILRG_AptServicePoint_ServiceStage DEFAULT(1);
END;

IF COL_LENGTH('BILRG_AptServicePoint', 'IntakeScope') IS NULL
BEGIN
    ALTER TABLE BILRG_AptServicePoint
        ADD IntakeScope INT NOT NULL CONSTRAINT DF_BILRG_AptServicePoint_IntakeScope DEFAULT(0);
END;

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE object_id = OBJECT_ID('BILRG_AptServicePoint')
      AND name = 'IX_BILRG_AptServicePoint_LayananStage'
)
BEGIN
    CREATE INDEX IX_BILRG_AptServicePoint_LayananStage
        ON BILRG_AptServicePoint(LayananId, ServiceStage, Active);
END;

-- Update well-known Intake service points via dynamic SQL so columns exist at compile time
EXEC sp_executesql N'
    UPDATE BILRG_AptServicePoint
    SET ServiceStage = 1, IntakeScope = 1
    WHERE ServicePointId = ''SP-FAR-BPJS'';

    UPDATE BILRG_AptServicePoint
    SET ServiceStage = 1, IntakeScope = 2
    WHERE ServicePointId = ''SP-FAR-UMUM'';
';

-- Collect distinct configured Apotek LayananIds
CREATE TABLE #TargetLayanan (LayananId VARCHAR(5) NOT NULL PRIMARY KEY);

IF OBJECT_ID('BILRG_AptConfig', 'U') IS NOT NULL
BEGIN
    INSERT INTO #TargetLayanan (LayananId)
    SELECT DISTINCT LEFT(LTRIM(RTRIM(ConfigValue)), 5)
    FROM BILRG_AptConfig
    WHERE ConfigKey = 'LAYANAN_APOTEK'
      AND Active = 1
      AND LTRIM(RTRIM(ConfigValue)) <> '';
END;

IF OBJECT_ID('BILRG_AptLoketCurrentCall', 'U') IS NOT NULL
BEGIN
    EXEC sp_executesql N'
        INSERT INTO #TargetLayanan (LayananId)
        SELECT DISTINCT l.LayananId
        FROM BILRG_AptLoketCurrentCall l
        WHERE LTRIM(RTRIM(l.LayananId)) <> ''''
          AND NOT EXISTS (SELECT 1 FROM #TargetLayanan t WHERE t.LayananId = l.LayananId);
    ';
END;

-- Ensure a Handover ServicePoint (ServiceStage = 2, IntakeScope = 0, QueuePrefix = '') exists per LayananId
EXEC sp_executesql N'
    INSERT INTO BILRG_AptServicePoint (
        ServicePointId, LayananId, DisplayName, QueuePrefix, ServiceStage, IntakeScope, Active,
        CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate
    )
    SELECT
        CASE WHEN t.LayananId = ''LYAPT'' THEN ''SP-FAR-SERAH'' ELSE ''SP-SERAH-'' + t.LayananId END,
        t.LayananId,
        ''Penyerahan Obat'',
        '''',
        2,
        0,
        1,
        ''I0353-MIGRATE'',
        GETDATE(),
        '''',
        ''3000-01-01'',
        '''',
        ''3000-01-01''
    FROM #TargetLayanan t
    WHERE NOT EXISTS (
        SELECT 1
        FROM BILRG_AptServicePoint sp
        WHERE sp.LayananId = t.LayananId
          AND sp.ServiceStage = 2
    );
';

DROP TABLE #TargetLayanan;

-- ============================================================================
-- STEP 2: Create New Workstation Tables (if absent)
-- ============================================================================
IF OBJECT_ID('BILRG_AptWorkstation', 'U') IS NULL
BEGIN
    CREATE TABLE BILRG_AptWorkstation (
        WorkstationId VARCHAR(50) NOT NULL CONSTRAINT DF_BILRG_AptWorkstation_WorkstationId DEFAULT(''),
        LayananId VARCHAR(5) NOT NULL CONSTRAINT DF_BILRG_AptWorkstation_LayananId DEFAULT(''),
        WorkstationType INT NOT NULL CONSTRAINT DF_BILRG_AptWorkstation_WorkstationType DEFAULT(1),
        DisplayName VARCHAR(50) NOT NULL CONSTRAINT DF_BILRG_AptWorkstation_DisplayName DEFAULT(''),
        Active BIT NOT NULL CONSTRAINT DF_BILRG_AptWorkstation_Active DEFAULT(1),
        CrtUser VARCHAR(50) NOT NULL CONSTRAINT DF_BILRG_AptWorkstation_CrtUser DEFAULT(''),
        CrtDate DATETIME NOT NULL CONSTRAINT DF_BILRG_AptWorkstation_CrtDate DEFAULT('3000-01-01'),
        UpdUser VARCHAR(50) NOT NULL CONSTRAINT DF_BILRG_AptWorkstation_UpdUser DEFAULT(''),
        UpdDate DATETIME NOT NULL CONSTRAINT DF_BILRG_AptWorkstation_UpdDate DEFAULT('3000-01-01'),
        VodUser VARCHAR(50) NOT NULL CONSTRAINT DF_BILRG_AptWorkstation_VodUser DEFAULT(''),
        VodDate DATETIME NOT NULL CONSTRAINT DF_BILRG_AptWorkstation_VodDate DEFAULT('3000-01-01'),
        CONSTRAINT PK_BILRG_AptWorkstation PRIMARY KEY CLUSTERED (WorkstationId)
    );
    CREATE INDEX IX_BILRG_AptWorkstation_Layanan_Type
        ON BILRG_AptWorkstation(LayananId, WorkstationType, Active);
END;

IF OBJECT_ID('BILRG_AptWorkstationCall', 'U') IS NULL
BEGIN
    CREATE TABLE BILRG_AptWorkstationCall (
        WorkstationId VARCHAR(50) NOT NULL CONSTRAINT DF_BILRG_AptWorkstationCall_WorkstationId DEFAULT(''),
        AntrianId VARCHAR(26) NOT NULL CONSTRAINT DF_BILRG_AptWorkstationCall_AntrianId DEFAULT(''),
        NoUrut INT NOT NULL CONSTRAINT DF_BILRG_AptWorkstationCall_NoUrut DEFAULT(0),
        CalledServicePointId VARCHAR(26) NOT NULL CONSTRAINT DF_BILRG_AptWorkstationCall_CalledServicePointId DEFAULT(''),
        ClaimState INT NOT NULL CONSTRAINT DF_BILRG_AptWorkstationCall_ClaimState DEFAULT(0),
        IsActive BIT NOT NULL CONSTRAINT DF_BILRG_AptWorkstationCall_IsActive DEFAULT(0),
        AnnouncementVersion BIGINT NOT NULL CONSTRAINT DF_BILRG_AptWorkstationCall_AnnouncementVersion DEFAULT(0),
        CalledAt DATETIME NOT NULL CONSTRAINT DF_BILRG_AptWorkstationCall_CalledAt DEFAULT('3000-01-01'),
        ServiceStartedAt DATETIME NOT NULL CONSTRAINT DF_BILRG_AptWorkstationCall_ServiceStartedAt DEFAULT('3000-01-01'),
        ReleasedAt DATETIME NOT NULL CONSTRAINT DF_BILRG_AptWorkstationCall_ReleasedAt DEFAULT('3000-01-01'),
        RowVersion ROWVERSION NOT NULL,
        CrtUser VARCHAR(50) NOT NULL CONSTRAINT DF_BILRG_AptWorkstationCall_CrtUser DEFAULT(''),
        CrtDate DATETIME NOT NULL CONSTRAINT DF_BILRG_AptWorkstationCall_CrtDate DEFAULT('3000-01-01'),
        UpdUser VARCHAR(50) NOT NULL CONSTRAINT DF_BILRG_AptWorkstationCall_UpdUser DEFAULT(''),
        UpdDate DATETIME NOT NULL CONSTRAINT DF_BILRG_AptWorkstationCall_UpdDate DEFAULT('3000-01-01'),
        VodUser VARCHAR(50) NOT NULL CONSTRAINT DF_BILRG_AptWorkstationCall_VodUser DEFAULT(''),
        VodDate DATETIME NOT NULL CONSTRAINT DF_BILRG_AptWorkstationCall_VodDate DEFAULT('3000-01-01'),
        CONSTRAINT PK_BILRG_AptWorkstationCall PRIMARY KEY CLUSTERED (WorkstationId)
    );
    CREATE INDEX IX_BILRG_AptWorkstationCall_Queue
        ON BILRG_AptWorkstationCall(AntrianId, NoUrut);
    CREATE INDEX IX_BILRG_AptWorkstationCall_ServicePoint_Active
        ON BILRG_AptWorkstationCall(CalledServicePointId, IsActive);
END;

IF OBJECT_ID('BILRG_AptServicePointWorkstation', 'U') IS NULL
BEGIN
    CREATE TABLE BILRG_AptServicePointWorkstation (
        ServicePointId VARCHAR(26) NOT NULL CONSTRAINT DF_BILRG_AptServicePointWorkstation_ServicePointId DEFAULT(''),
        WorkstationId VARCHAR(50) NOT NULL CONSTRAINT DF_BILRG_AptServicePointWorkstation_WorkstationId DEFAULT(''),
        SortOrder INT NOT NULL CONSTRAINT DF_BILRG_AptServicePointWorkstation_SortOrder DEFAULT(0),
        CrtUser VARCHAR(50) NOT NULL CONSTRAINT DF_BILRG_AptServicePointWorkstation_CrtUser DEFAULT(''),
        CrtDate DATETIME NOT NULL CONSTRAINT DF_BILRG_AptServicePointWorkstation_CrtDate DEFAULT('3000-01-01'),
        CONSTRAINT PK_BILRG_AptServicePointWorkstation PRIMARY KEY CLUSTERED (ServicePointId, WorkstationId)
    );
    CREATE INDEX IX_BILRG_AptServicePointWorkstation_Workstation
        ON BILRG_AptServicePointWorkstation(WorkstationId, SortOrder);
END;

-- ============================================================================
-- STEP 3: Migrate BILRG_AptLoketCurrentCall -> BILRG_AptWorkstation & Call
-- ============================================================================
IF OBJECT_ID('BILRG_AptLoketCurrentCall', 'U') IS NOT NULL
BEGIN
    EXEC sp_executesql N'
        INSERT INTO BILRG_AptWorkstation (
            WorkstationId, LayananId, WorkstationType, DisplayName, Active,
            CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate
        )
        SELECT
            l.LoketKey,
            l.LayananId,
            1, -- Operator
            l.DisplayName,
            1,
            l.CrtUser,
            l.CrtDate,
            l.UpdUser,
            l.UpdDate,
            l.VodUser,
            l.VodDate
        FROM BILRG_AptLoketCurrentCall l
        WHERE NOT EXISTS (
            SELECT 1 FROM BILRG_AptWorkstation w WHERE w.WorkstationId = l.LoketKey
        );

        INSERT INTO BILRG_AptWorkstationCall (
            WorkstationId, AntrianId, NoUrut, CalledServicePointId,
            ClaimState, IsActive, AnnouncementVersion,
            CalledAt, ServiceStartedAt, ReleasedAt,
            CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate
        )
        SELECT
            l.LoketKey,
            l.AntrianId,
            l.NoUrut,
            CASE
                WHEN l.IsActive = 0 THEN ''''
                WHEN l.LoketType = 1 THEN COALESCE((
                    SELECT TOP 1 q.ServicePointId
                    FROM BILRG_AptQueueEntry q
                    WHERE q.AntrianId = l.AntrianId AND q.NoUrut = l.NoUrut
                ), '''')
                WHEN l.LoketType = 2 THEN COALESCE((
                    SELECT TOP 1 sp.ServicePointId
                    FROM BILRG_AptServicePoint sp
                    WHERE sp.LayananId = l.LayananId AND sp.ServiceStage = 2 AND sp.Active = 1
                    ORDER BY sp.ServicePointId
                ), '''')
                ELSE ''''
            END,
            l.ClaimState,
            l.IsActive,
            l.AnnouncementVersion,
            l.CalledAt,
            l.ServiceStartedAt,
            l.ReleasedAt,
            l.CrtUser,
            l.CrtDate,
            l.UpdUser,
            l.UpdDate,
            l.VodUser,
            l.VodDate
        FROM BILRG_AptLoketCurrentCall l
        WHERE NOT EXISTS (
            SELECT 1 FROM BILRG_AptWorkstationCall c WHERE c.WorkstationId = l.LoketKey
        );
    ';
END;

-- ============================================================================
-- STEP 4: Migrate Assignments & Clean BILRG_AptConfigLocal (LOKET_LOCATION)
-- ============================================================================
IF OBJECT_ID('BILRG_AptLoketServicePoint', 'U') IS NOT NULL
BEGIN
    EXEC sp_executesql N'
        INSERT INTO BILRG_AptServicePointWorkstation (
            ServicePointId, WorkstationId, SortOrder, CrtUser, CrtDate
        )
        SELECT
            lsp.ServicePointId,
            lsp.LoketKey,
            0,
            lsp.CrtUser,
            lsp.CrtDate
        FROM BILRG_AptLoketServicePoint lsp
        WHERE NOT EXISTS (
            SELECT 1
            FROM BILRG_AptServicePointWorkstation spw
            WHERE spw.ServicePointId = lsp.ServicePointId
              AND spw.WorkstationId = lsp.LoketKey
        );
    ';
END;

IF OBJECT_ID('BILRG_AptLoketCurrentCall', 'U') IS NOT NULL
BEGIN
    EXEC sp_executesql N'
        INSERT INTO BILRG_AptServicePointWorkstation (
            ServicePointId, WorkstationId, SortOrder, CrtUser, CrtDate
        )
        SELECT
            handover.ServicePointId,
            l.LoketKey,
            0,
            ''I0353-MIGRATE'',
            GETDATE()
        FROM BILRG_AptLoketCurrentCall l
        CROSS APPLY (
            SELECT TOP 1 sp.ServicePointId
            FROM BILRG_AptServicePoint sp
            WHERE sp.LayananId = l.LayananId
              AND sp.ServiceStage = 2
              AND sp.Active = 1
            ORDER BY sp.ServicePointId
        ) handover
        WHERE l.LoketType = 2
          AND NOT EXISTS (
              SELECT 1
              FROM BILRG_AptServicePointWorkstation spw
              WHERE spw.ServicePointId = handover.ServicePointId
                AND spw.WorkstationId = l.LoketKey
          );
    ';
END;

IF OBJECT_ID('BILRG_AptConfigLocal', 'U') IS NOT NULL
BEGIN
    DELETE FROM BILRG_AptConfigLocal
    WHERE ConfigKey = 'LOKET_LOCATION';
END;

-- ============================================================================
-- STEP 5: Preserve Historical Queue Entries (No-Op: BILRG_AptQueueEntry,
--         BILRG_AptQueueMapping, BILRG_AptQueueClose remain untouched)
-- ============================================================================

-- ============================================================================
-- STEP 6: Drop Obsolete Loket Tables
-- ============================================================================
IF OBJECT_ID('BILRG_AptLoketServicePoint', 'U') IS NOT NULL
    DROP TABLE BILRG_AptLoketServicePoint;

IF OBJECT_ID('BILRG_AptDisplayLoket', 'U') IS NOT NULL
    DROP TABLE BILRG_AptDisplayLoket;

IF OBJECT_ID('BILRG_AptLoketCurrentCall', 'U') IS NOT NULL
    DROP TABLE BILRG_AptLoketCurrentCall;

COMMIT TRANSACTION;
GO
