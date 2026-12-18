/* ==============================================================================================
   SCRIPT: BILRG_LabComponentRefRange_LegacySeed.sql
   CONTEXT: LabContext / LabComponentMasterFeature
   SOURCE LEGACY: TA_JENIS_PEMERIKSAAN, TA_JENIS_PEMERIKSAAN_DTL (hospital_hpl)
   TARGET TABLE: BILRG_LabComponentRefRange

   PURPOSE:
   Curated selective migration of structured gender/age reference range rules from legacy
   TA_JENIS_PEMERIKSAAN_DTL into BILRG_LabComponentRefRange:
     1. Resolves legacy fs_kd_jenis_pemeriksaan -> BILRG_LabComponentMaster.ComponentId.
     2. Maps Gender ('L' -> 'Male', 'P' -> 'Female', else 'Any') and AgeUnit ('Hari' -> 1,
        'Bulan' -> 2, 'Tahun' -> 3).
     3. Normalizes overlapping Day vs Year rules (e.g. 0-365 Hari + 0-150 Tahun -> Tahun
        MinAge adjusted to 1 so half-open intervals [MinAge, MaxAge) do not overlap).
     4. Excludes multi-interpretation tiered rows (e.g. '092' Anti HBs Titer with
        Negatif/Equivocal/Positif tiers) and unresolvable/overlapping anomalies, outputting
        them to the MANUAL_REVIEW_EXCLUDED result set for lab team review.
     5. Leaves CritLow and CritHigh as NULL (to be populated by lab staff).

   MANUAL REVIEW EXCLUSION NOTES:
     - Multi-tier interpretation components (e.g. fs_kd_jenis_pemeriksaan = '092' Anti HBs Titer):
       Multiple rows share the same gender/age range for tiered qualitative interpretations
       (Negatif < 10, Equivocal 10-100, Positif > 100) rather than a single normal range.
     - Rows where NormalLow > NormalHigh or MinAge >= MaxAge after normalization.
     - Rows that still overlap within the same (ComponentId, Gender) after Day/Year normalization.

   EXECUTION MODE:
     @DryRun = 1 (default): previews migrated rows & manual review list, then rolls back.
     @DryRun = 0: commits curated rules into BILRG_LabComponentRefRange.
============================================================================================== */

SET NOCOUNT ON;

DECLARE @DryRun BIT = 1; -- 1 = Dry Run (Rollback & Report), 0 = Commit Live Data

BEGIN TRANSACTION;

BEGIN TRY
    -- -----------------------------------------------------------------------------------------
    -- STEP 1: LEGACY COMPONENT ALIAS DICTIONARY (aligned with ImportLegacyLabTestDefinition.sql)
    -- -----------------------------------------------------------------------------------------
    IF OBJECT_ID('tempdb..#ComponentAlias') IS NOT NULL DROP TABLE #ComponentAlias;
    CREATE TABLE #ComponentAlias (
        LegacyCode        VARCHAR(20) NOT NULL PRIMARY KEY,
        TargetComponentId VARCHAR(7)  NOT NULL
    );

    INSERT INTO #ComponentAlias (LegacyCode, TargetComponentId) VALUES
    ('LG001', 'MLC0001'), ('LG002', 'MLC0002'), ('LG006', 'MLC0003'), ('LG008', 'MLC0004'),
    ('171',   'MLC0004'), ('LG007', 'MLC000D'), ('LG017', 'MLC000E'), ('LG018', 'MLC000F'),
    ('LG019', 'MLC0010'), ('LG009', 'MLC001D'), ('LG003', 'MLC001C'), ('LG004', 'MLC001C'),
    ('1013',  'MLC001C'), ('1014',  'MLC001C'), ('601',   'MLC001C'), ('LG010', 'MLC0016'),
    ('LG011', 'MLC0015'), ('LG012', 'MLC0025'), ('LG013', 'MLC0012'), ('LG014', 'MLC0013'),
    ('LG015', 'MLC0014'), ('LA006', 'MLC0009'), ('LA007', 'MLC0008'), ('LA011', 'MLC0006'),
    ('LA012', 'MLC0006'), ('LA010', 'MLC0007'), ('LA001', 'MLC002E'), ('LA002', 'MLC002D'),
    ('LA003', 'MLC002F'), ('LA004', 'MLC0027'), ('LA005', 'MLC0028'), ('LA008', 'MLC002A'),
    ('LA009', 'MLC0033'), ('LB001', 'MLC000A'), ('LB002', 'MLC004F'), ('LDL2',  'MLC004F'),
    ('LB003', 'MLC004E'), ('LDL',   'MLC004E'), ('LB004', 'MLC004D'), ('LD001', 'MLC0005'),
    ('LD002', 'MLC0005'), ('LD003', 'MLC0005'), ('505',   'MLC0005'), ('LZ010', 'MLC0037'),
    ('LC001', 'MLC0034'), ('LC002', 'MLC0056'), ('LZ007', 'MLC0036'), ('392',   'MLC0054'),
    ('393',   'MLC0055'), ('LO001', 'MLC009D'), ('LO004', 'MLC0094'), ('LO007', 'MLC000B'),
    ('LO008', 'MLC008E'), ('LO009', 'MLC008F'), ('LO010', 'MLC0090'), ('LO012', 'MLC0096'),
    ('LO011', 'MLC0095'), ('LO006', 'MLC0092'), ('LO005', 'MLC0093'), ('LO013', 'MLC0091'),
    ('LO014', 'MLC0099'), ('LO015', 'MLC009A'), ('LO016', 'MLC009B'), ('LO017', 'MLC0097'),
    ('LO018', 'MLC0098'), ('LM002', 'MLC0069'), ('LM003', 'MLC006A'), ('HIV',   'MLC0070'),
    ('LM001', 'MLC0073'), ('LZ011', 'MLC0088'), ('LZ012', 'MLC007C'), ('LZ013', 'MLC007D'),
    ('LZ014', 'MLC007D'), ('LP001', 'MLC004A'), ('LK001', 'MLC007A'), ('LK002', 'MLC007B'),
    ('LL001', 'MLC0078'), ('LZ004', 'MLC00A3'), ('LZ008', 'MLC0043'), ('LZ009', 'MLC0044'),
    ('LE001', 'MLC003B'), ('LE002', 'MLC003C'), ('535',   'MLC0022'), ('LG020', 'MLC0042'),
    ('LG021', 'MLC0043'), ('537',   'MLC0042'), ('LG023', 'MLC0087');

    -- -----------------------------------------------------------------------------------------
    -- STEP 2: STAGE LEGACY ROWS FROM TA_JENIS_PEMERIKSAAN_DTL
    -- -----------------------------------------------------------------------------------------
    IF OBJECT_ID('tempdb..#StagedLegacy') IS NOT NULL DROP TABLE #StagedLegacy;
    CREATE TABLE #StagedLegacy (
        StageId              INT IDENTITY(1,1) PRIMARY KEY,
        LegacyCode           VARCHAR(20)    NOT NULL,
        LegacyName           VARCHAR(120)   NOT NULL,
        LegacySeqNo          INT            NOT NULL,
        ComponentId          VARCHAR(7)     NULL,
        Gender               VARCHAR(10)    NOT NULL,
        AgeUnit              INT            NOT NULL, -- 1 = Day, 2 = Month, 3 = Year
        MinAge               DECIMAL(18, 4) NOT NULL,
        MaxAge               DECIMAL(18, 4) NULL,
        NormalLow            DECIMAL(18, 6) NULL,
        NormalHigh           DECIMAL(18, 6) NULL,
        ReferenceRangeText   VARCHAR(200)   NOT NULL,
        LegacyResultNote     VARCHAR(256)   NOT NULL,
        MinDaysApprox        DECIMAL(18, 4) NOT NULL,
        MaxDaysApprox        DECIMAL(18, 4) NULL,
        ExclusionReason      VARCHAR(200)   NULL
    );

    INSERT INTO #StagedLegacy (
        LegacyCode, LegacyName, LegacySeqNo, ComponentId,
        Gender, AgeUnit, MinAge, MaxAge,
        NormalLow, NormalHigh, ReferenceRangeText, LegacyResultNote,
        MinDaysApprox, MaxDaysApprox, ExclusionReason
    )
    SELECT
        RTRIM(LTRIM(dtl.fs_kd_jenis_pemeriksaan)) AS LegacyCode,
        ISNULL(RTRIM(LTRIM(jp.fs_nm_jenis_pemeriksaan)), '') AS LegacyName,
        ISNULL(dtl.fn_no_urut, 0) AS LegacySeqNo,
        COALESCE(ca.TargetComponentId, cm_en.ComponentId, cm_id.ComponentId, cm_loinc.ComponentId) AS ComponentId,
        CASE UPPER(RTRIM(LTRIM(ISNULL(dtl.fs_sex, ''))))
            WHEN 'L' THEN 'Male'
            WHEN 'P' THEN 'Female'
            ELSE 'Any'
        END AS Gender,
        CASE UPPER(RTRIM(LTRIM(ISNULL(dtl.fs_ket_umur, ''))))
            WHEN 'HARI' THEN 1
            WHEN 'BULAN' THEN 2
            ELSE 3 -- 'TAHUN' or unspecified defaults to Year
        END AS AgeUnit,
        ISNULL(dtl.fn_umur_bawah, 0) AS MinAge,
        CASE
            WHEN dtl.fn_umur_atas IS NULL OR dtl.fn_umur_atas <= 0 THEN NULL
            ELSE dtl.fn_umur_atas
        END AS MaxAge,
        CASE
            WHEN ISNULL(dtl.fn_batas_bawah, 0) = 0 AND ISNULL(dtl.fn_batas_atas, 0) = 0 THEN NULL
            ELSE dtl.fn_batas_bawah
        END AS NormalLow,
        CASE
            WHEN ISNULL(dtl.fn_batas_bawah, 0) = 0 AND ISNULL(dtl.fn_batas_atas, 0) = 0 THEN NULL
            WHEN dtl.fn_batas_atas = 0 AND dtl.fn_batas_bawah > 0 THEN NULL
            ELSE dtl.fn_batas_atas
        END AS NormalHigh,
        COALESCE(
            NULLIF(RTRIM(LTRIM(ISNULL(dtl.fs_ket_normal, ''))), ''),
            CASE
                WHEN ISNULL(dtl.fn_batas_bawah, 0) = 0 AND ISNULL(dtl.fn_batas_atas, 0) = 0 THEN ''
                WHEN dtl.fn_batas_atas IS NOT NULL AND dtl.fn_batas_atas > 0
                    THEN CAST(CAST(dtl.fn_batas_bawah AS FLOAT) AS VARCHAR(30)) + ' - ' + CAST(CAST(dtl.fn_batas_atas AS FLOAT) AS VARCHAR(30))
                ELSE '> ' + CAST(CAST(dtl.fn_batas_bawah AS FLOAT) AS VARCHAR(30))
            END
        ) AS ReferenceRangeText,
        RTRIM(LTRIM(ISNULL(dtl.fs_ket_hasil, ''))) AS LegacyResultNote,
        CAST(0 AS DECIMAL(18, 4)) AS MinDaysApprox,
        NULL AS MaxDaysApprox,
        NULL AS ExclusionReason
    FROM TA_JENIS_PEMERIKSAAN_DTL dtl
    LEFT JOIN TA_JENIS_PEMERIKSAAN jp
        ON dtl.fs_kd_jenis_pemeriksaan = jp.fs_kd_jenis_pemeriksaan
    LEFT JOIN #ComponentAlias ca
        ON RTRIM(LTRIM(dtl.fs_kd_jenis_pemeriksaan)) = ca.LegacyCode
    LEFT JOIN BILRG_LabComponentMaster cm_en
        ON UPPER(RTRIM(LTRIM(ISNULL(jp.fs_nm_jenis_pemeriksaan, '')))) = UPPER(RTRIM(LTRIM(cm_en.ComponentName)))
    LEFT JOIN BILRG_LabComponentMaster cm_id
        ON UPPER(RTRIM(LTRIM(ISNULL(jp.fs_nm_jenis_pemeriksaan, '')))) = UPPER(RTRIM(LTRIM(cm_id.ComponentNameIndonesia)))
    LEFT JOIN BIPUB_MapLabLoinc ml
        ON RTRIM(LTRIM(dtl.fs_kd_jenis_pemeriksaan)) = ml.PemeriksaanId
    LEFT JOIN BILRG_LabComponentMaster cm_loinc
        ON ml.LoincId = cm_loinc.LoincCode;

    -- -----------------------------------------------------------------------------------------
    -- STEP 3: EXCLUDE UNMAPPED & MULTI-TIER INTERPRETATION ROWS (e.g. Anti HBs Titer)
    -- -----------------------------------------------------------------------------------------
    UPDATE #StagedLegacy
    SET ExclusionReason = 'UNMAPPED_COMPONENT: No matching ComponentId in BILRG_LabComponentMaster'
    WHERE ComponentId IS NULL;

    -- Exclude explicit multi-interpretation components (e.g., 092 Anti HBs Titer) and
    -- any component+gender+age group that has multiple rows with identical age bounds
    -- representing tiered interpretation labels (Negatif / Equivocal / Positif / Reaktif).
    ;WITH DuplicateAgeTier AS (
        SELECT
            ComponentId,
            Gender,
            AgeUnit,
            MinAge,
            MaxAge
        FROM #StagedLegacy
        WHERE ExclusionReason IS NULL
        GROUP BY ComponentId, Gender, AgeUnit, MinAge, MaxAge
        HAVING COUNT(*) > 1
    )
    UPDATE s
    SET s.ExclusionReason = 'MULTI_TIER_INTERPRETATION: Multiple tiered interpretation rows for same age/gender (requires manual review)'
    FROM #StagedLegacy s
    LEFT JOIN DuplicateAgeTier d
        ON s.ComponentId = d.ComponentId
       AND s.Gender = d.Gender
       AND s.AgeUnit = d.AgeUnit
       AND s.MinAge = d.MinAge
       AND ISNULL(s.MaxAge, -1) = ISNULL(d.MaxAge, -1)
    WHERE s.ExclusionReason IS NULL
      AND (
          s.LegacyCode = '092'
          OR UPPER(s.LegacyName) LIKE '%ANTI HBS%TITER%'
          OR UPPER(s.LegacyName) LIKE '%ANTI-HBS%TITER%'
          OR d.ComponentId IS NOT NULL
      );

    -- -----------------------------------------------------------------------------------------
    -- STEP 4: NORMALIZE OVERLAPPING HARI vs TAHUN RULES
    -- Example: Hemoglobin ('003') has 0-365 Hari AND 0-150 Tahun for the same gender.
    -- Adjust Year rule MinAge from 0 -> 1 (or CEILING(MaxDay/365)) so [0, 365) Days and
    -- [1, 150) Years do not overlap.
    -- -----------------------------------------------------------------------------------------
    ;WITH MaxSubYearDays AS (
        SELECT
            ComponentId,
            Gender,
            MAX(CASE
                WHEN AgeUnit = 1 THEN ISNULL(MaxAge, 0)
                WHEN AgeUnit = 2 THEN ISNULL(MaxAge, 0) * 30.0
                ELSE 0
            END) AS MaxSubDays
        FROM #StagedLegacy
        WHERE ExclusionReason IS NULL
          AND AgeUnit IN (1, 2)
        GROUP BY ComponentId, Gender
    )
    UPDATE s
    SET s.MinAge = CASE
            WHEN m.MaxSubDays > 0 AND m.MaxSubDays <= 365 THEN 1
            WHEN m.MaxSubDays > 365 THEN CEILING(m.MaxSubDays / 365.0)
            ELSE s.MinAge
        END
    FROM #StagedLegacy s
    JOIN MaxSubYearDays m
        ON s.ComponentId = m.ComponentId
       AND s.Gender = m.Gender
    WHERE s.ExclusionReason IS NULL
      AND s.AgeUnit = 3
      AND s.MinAge = 0;

    -- Compute approximate day bounds for overlap & sanity checks
    UPDATE #StagedLegacy
    SET
        MinDaysApprox = CASE AgeUnit
            WHEN 1 THEN MinAge
            WHEN 2 THEN MinAge * 30.0
            ELSE MinAge * 365.0
        END,
        MaxDaysApprox = CASE
            WHEN MaxAge IS NULL THEN NULL
            WHEN AgeUnit = 1 THEN MaxAge
            WHEN AgeUnit = 2 THEN MaxAge * 30.0
            ELSE MaxAge * 365.0
        END;

    -- Exclude invalid bounds (MinAge >= MaxAge or NormalLow > NormalHigh)
    UPDATE #StagedLegacy
    SET ExclusionReason = 'INVALID_BOUNDS: MinAge >= MaxAge or NormalLow > NormalHigh'
    WHERE ExclusionReason IS NULL
      AND (
          (MaxAge IS NOT NULL AND MinAge >= MaxAge)
          OR (NormalLow IS NOT NULL AND NormalHigh IS NOT NULL AND NormalLow > NormalHigh)
      );

    -- Exclude any remaining overlapping rules within the same (ComponentId, Gender)
    ;WITH OverlappingRules AS (
        SELECT DISTINCT a.StageId
        FROM #StagedLegacy a
        JOIN #StagedLegacy b
            ON a.ComponentId = b.ComponentId
           AND a.Gender = b.Gender
           AND a.StageId <> b.StageId
        WHERE a.ExclusionReason IS NULL
          AND b.ExclusionReason IS NULL
          AND a.MinDaysApprox < ISNULL(b.MaxDaysApprox, 9999999)
          AND b.MinDaysApprox < ISNULL(a.MaxDaysApprox, 9999999)
    )
    UPDATE s
    SET s.ExclusionReason = 'AGE_OVERLAP_REMAINING: Age interval still overlaps another rule for same ComponentId & Gender'
    FROM #StagedLegacy s
    JOIN OverlappingRules o ON s.StageId = o.StageId;

    -- -----------------------------------------------------------------------------------------
    -- STEP 5: INSERT CURATED RULES INTO BILRG_LabComponentRefRange
    -- -----------------------------------------------------------------------------------------
    IF @DryRun = 0
    BEGIN
        DELETE rr
        FROM BILRG_LabComponentRefRange rr
        WHERE EXISTS (
            SELECT 1
            FROM #StagedLegacy s
            WHERE s.ExclusionReason IS NULL
              AND s.ComponentId = rr.ComponentId
        );

        INSERT INTO BILRG_LabComponentRefRange (
            ComponentId,
            RuleNo,
            Gender,
            AgeUnit,
            MinAge,
            MaxAge,
            NormalLow,
            NormalHigh,
            CritLow,
            CritHigh,
            ReferenceRangeText
        )
        SELECT
            s.ComponentId,
            ROW_NUMBER() OVER (
                PARTITION BY s.ComponentId
                ORDER BY s.Gender, s.MinDaysApprox, s.LegacySeqNo, s.StageId
            ) AS RuleNo,
            s.Gender,
            s.AgeUnit,
            s.MinAge,
            s.MaxAge,
            s.NormalLow,
            s.NormalHigh,
            NULL AS CritLow,   -- Left NULL per OQ-006; to be configured by lab staff
            NULL AS CritHigh,  -- Left NULL per OQ-006; to be configured by lab staff
            s.ReferenceRangeText
        FROM #StagedLegacy s
        WHERE s.ExclusionReason IS NULL;
    END;

    -- -----------------------------------------------------------------------------------------
    -- STEP 6: REPORTS (MIGRATION PREVIEW & MANUAL REVIEW EXCLUSION LIST)
    -- -----------------------------------------------------------------------------------------
    SELECT
        'MIGRATION_SUMMARY' AS ReportType,
        (SELECT COUNT(*) FROM #StagedLegacy) AS TotalLegacyRowsEvaluated,
        (SELECT COUNT(*) FROM #StagedLegacy WHERE ExclusionReason IS NULL) AS CuratedRowsReady,
        (SELECT COUNT(*) FROM #StagedLegacy WHERE ExclusionReason IS NOT NULL) AS ExcludedForManualReview,
        CASE WHEN @DryRun = 1 THEN 'DRY_RUN (ROLLED_BACK)' ELSE 'LIVE (COMMITTED)' END AS ExecutionStatus;

    SELECT
        'MANUAL_REVIEW_EXCLUDED' AS ReportType,
        LegacyCode,
        LegacyName,
        LegacySeqNo,
        ComponentId,
        Gender,
        AgeUnit,
        MinAge,
        MaxAge,
        NormalLow,
        NormalHigh,
        ReferenceRangeText,
        LegacyResultNote,
        ExclusionReason
    FROM #StagedLegacy
    WHERE ExclusionReason IS NOT NULL
    ORDER BY ExclusionReason, LegacyCode, LegacySeqNo;

    IF @DryRun = 1
    BEGIN
        ROLLBACK TRANSACTION;
        PRINT 'SUCCESS: Dry-run completed. No rows committed to BILRG_LabComponentRefRange.';
    END
    ELSE
    BEGIN
        COMMIT TRANSACTION;
        PRINT 'SUCCESS: Curated legacy reference range rules committed to BILRG_LabComponentRefRange.';
    END
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;

    DECLARE @ErrMsg NVARCHAR(4000) = ERROR_MESSAGE();
    DECLARE @ErrSeverity INT = ERROR_SEVERITY();
    DECLARE @ErrState INT = ERROR_STATE();

    RAISERROR(@ErrMsg, @ErrSeverity, @ErrState);
END CATCH;
GO
