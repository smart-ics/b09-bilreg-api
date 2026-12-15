/*
    Cut-off Sync Script: BILRG_JadwalPraktek_M2_Cutoff_Sync.sql
    Tujuan:
      Menyelaraskan data transaksi aktif (>= @CutOffDate) setelah eksekusi
      POST /api/JadwalPraktek/migrasi dari jam formal (ekstrak JadwalCode)
      ke jam real (BILRG_JadwalPraktek.JamMulai).

    Tabel yang diselaraskan:
      1. BILRG_JadwalPraktekHarian (JamMulai)
      2. BILRG_Booking (JamPraktek)
      3. BILRG_Antrian (StartTime, SequenceTag)

    Catatan Penting:
      - Script ini TIDAK menyentuh ta_no_antrian_map (fs_jam_jadwal) maupun
        ta_no_antrian_map_hdr.fs_jam_jadwal karena keduanya tetap menggunakan
        jam formal (JadwalCode).
      - Default @ApplyChanges = 0 (Dry-Run / Preview + ROLLBACK aman).
        Ubah menjadi @ApplyChanges = 1 setelah hasil preview diverifikasi.
*/

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @CutOffDate   DATE = CAST(GETDATE() AS DATE);
DECLARE @ApplyChanges BIT  = 0; -- 0 = Preview & Rollback (aman), 1 = Commit

IF OBJECT_ID('tempdb..#JadwalSyncMap') IS NOT NULL
    DROP TABLE #JadwalSyncMap;

SELECT
    jp.JadwalPraktekId,
    jp.DokterId,
    jp.LayananId,
    jp.Hari,
    jp.JadwalCode,
    SUBSTRING(jp.JadwalCode, CHARINDEX('_', jp.JadwalCode) + 1, 5) AS JamFormal,
    jp.JamMulai AS JamReal
INTO #JadwalSyncMap
FROM BILRG_JadwalPraktek jp
WHERE jp.JadwalCode <> ''
  AND CHARINDEX('_', jp.JadwalCode) > 0
  AND LEN(SUBSTRING(jp.JadwalCode, CHARINDEX('_', jp.JadwalCode) + 1, 5)) = 5
  AND jp.JamMulai <> SUBSTRING(jp.JadwalCode, CHARINDEX('_', jp.JadwalCode) + 1, 5);

-- ============================================================================
-- 1. PREVIEW DATA TERDAMPAK SEBELUM EKSEKUSI
-- ============================================================================
SELECT
    jph.JadwalPraktekHarianId,
    jph.JadwalPraktekId,
    jph.TglPraktek,
    jph.DokterId,
    jph.LayananId,
    jph.JamMulai AS OldJamMulai,
    m.JamReal    AS NewJamMulai,
    m.JadwalCode
FROM BILRG_JadwalPraktekHarian jph
INNER JOIN #JadwalSyncMap m
    ON (
        (NULLIF(LTRIM(RTRIM(jph.JadwalPraktekId)), '') IS NOT NULL AND jph.JadwalPraktekId = m.JadwalPraktekId)
        OR (
            NULLIF(LTRIM(RTRIM(jph.JadwalPraktekId)), '') IS NULL
            AND jph.DokterId = m.DokterId
            AND jph.LayananId = m.LayananId
            AND m.Hari = (DATEDIFF(DAY, '1900-01-07', jph.TglPraktek) % 7)
        )
    )
WHERE jph.TglPraktek >= @CutOffDate
  AND jph.JamMulai = m.JamFormal;

SELECT
    b.BookingId,
    b.JadwalPraktekId,
    CAST(b.TglBerobat AS DATE) AS TglBerobat,
    b.DokterId,
    b.LayananId,
    b.JamPraktek AS OldJamPraktek,
    m.JamReal    AS NewJamPraktek,
    m.JadwalCode
FROM BILRG_Booking b
INNER JOIN #JadwalSyncMap m
    ON (
        (NULLIF(LTRIM(RTRIM(b.JadwalPraktekId)), '') IS NOT NULL AND b.JadwalPraktekId <> '-' AND b.JadwalPraktekId = m.JadwalPraktekId)
        OR (
            (NULLIF(LTRIM(RTRIM(b.JadwalPraktekId)), '') IS NULL OR b.JadwalPraktekId = '-')
            AND b.DokterId = m.DokterId
            AND b.LayananId = m.LayananId
            AND m.Hari = (DATEDIFF(DAY, '1900-01-07', CAST(b.TglBerobat AS DATE)) % 7)
        )
    )
WHERE CAST(b.TglBerobat AS DATE) >= @CutOffDate
  AND b.JamPraktek = m.JamFormal;

;WITH AntrianCandidate AS (
    SELECT DISTINCT
        a.AntrianId,
        CAST(a.AntrianDate AS DATE) AS AntrianDate,
        a.StartTime AS OldStartTime,
        m.JamReal   AS NewStartTime,
        a.SequenceTag AS OldSequenceTag,
        'AN' + CONVERT(CHAR(6), a.AntrianDate, 12) + REPLACE(m.JamReal, ':', '') + '_' + REPLACE(m.DokterId, ' ', '$') AS NewSequenceTag
    FROM BILRG_Antrian a
    INNER JOIN #JadwalSyncMap m
        ON m.Hari = (DATEDIFF(DAY, '1900-01-07', CAST(a.AntrianDate AS DATE)) % 7)
       AND a.StartTime = m.JamFormal
       AND a.SequenceTag = 'AN' + CONVERT(CHAR(6), a.AntrianDate, 12) + REPLACE(m.JamFormal, ':', '') + '_' + REPLACE(m.DokterId, ' ', '$')
    WHERE CAST(a.AntrianDate AS DATE) >= @CutOffDate
)
SELECT
    c.AntrianId,
    c.AntrianDate,
    c.OldStartTime,
    c.NewStartTime,
    c.OldSequenceTag,
    c.NewSequenceTag,
    CASE
        WHEN EXISTS (
            SELECT 1
            FROM BILRG_Antrian x
            WHERE x.SequenceTag = c.NewSequenceTag
              AND x.AntrianId <> c.AntrianId
        ) THEN 1
        ELSE 0
    END AS HasSequenceTagCollision
FROM AntrianCandidate c;

-- ============================================================================
-- 2. EKSEKUSI PENYELARASAN DALAM TRANSAKSI
-- ============================================================================
DECLARE @UpdatedHarian  INT = 0;
DECLARE @UpdatedBooking INT = 0;
DECLARE @UpdatedAntrian INT = 0;

BEGIN TRY
    BEGIN TRANSACTION;

    -- 2a. BILRG_JadwalPraktekHarian.JamMulai
    UPDATE jph
    SET jph.JamMulai = m.JamReal
    FROM BILRG_JadwalPraktekHarian jph
    INNER JOIN #JadwalSyncMap m
        ON (
            (NULLIF(LTRIM(RTRIM(jph.JadwalPraktekId)), '') IS NOT NULL AND jph.JadwalPraktekId = m.JadwalPraktekId)
            OR (
                NULLIF(LTRIM(RTRIM(jph.JadwalPraktekId)), '') IS NULL
                AND jph.DokterId = m.DokterId
                AND jph.LayananId = m.LayananId
                AND m.Hari = (DATEDIFF(DAY, '1900-01-07', jph.TglPraktek) % 7)
            )
        )
    WHERE jph.TglPraktek >= @CutOffDate
      AND jph.JamMulai = m.JamFormal;

    SET @UpdatedHarian = @@ROWCOUNT;

    -- 2b. BILRG_Booking.JamPraktek
    UPDATE b
    SET b.JamPraktek = m.JamReal
    FROM BILRG_Booking b
    INNER JOIN #JadwalSyncMap m
        ON (
            (NULLIF(LTRIM(RTRIM(b.JadwalPraktekId)), '') IS NOT NULL AND b.JadwalPraktekId <> '-' AND b.JadwalPraktekId = m.JadwalPraktekId)
            OR (
                (NULLIF(LTRIM(RTRIM(b.JadwalPraktekId)), '') IS NULL OR b.JadwalPraktekId = '-')
                AND b.DokterId = m.DokterId
                AND b.LayananId = m.LayananId
                AND m.Hari = (DATEDIFF(DAY, '1900-01-07', CAST(b.TglBerobat AS DATE)) % 7)
            )
        )
    WHERE CAST(b.TglBerobat AS DATE) >= @CutOffDate
      AND b.JamPraktek = m.JamFormal;

    SET @UpdatedBooking = @@ROWCOUNT;

    -- 2c. BILRG_Antrian.StartTime & BILRG_Antrian.SequenceTag
    ;WITH AntrianTarget AS (
        SELECT DISTINCT
            a.AntrianId,
            m.JamReal AS NewStartTime,
            'AN' + CONVERT(CHAR(6), a.AntrianDate, 12) + REPLACE(m.JamReal, ':', '') + '_' + REPLACE(m.DokterId, ' ', '$') AS NewSequenceTag
        FROM BILRG_Antrian a
        INNER JOIN #JadwalSyncMap m
            ON m.Hari = (DATEDIFF(DAY, '1900-01-07', CAST(a.AntrianDate AS DATE)) % 7)
           AND a.StartTime = m.JamFormal
           AND a.SequenceTag = 'AN' + CONVERT(CHAR(6), a.AntrianDate, 12) + REPLACE(m.JamFormal, ':', '') + '_' + REPLACE(m.DokterId, ' ', '$')
        WHERE CAST(a.AntrianDate AS DATE) >= @CutOffDate
    )
    UPDATE a
    SET
        a.StartTime   = t.NewStartTime,
        a.SequenceTag = t.NewSequenceTag
    FROM BILRG_Antrian a
    INNER JOIN AntrianTarget t
        ON a.AntrianId = t.AntrianId
    WHERE NOT EXISTS (
        SELECT 1
        FROM BILRG_Antrian x
        WHERE x.SequenceTag = t.NewSequenceTag
          AND x.AntrianId <> a.AntrianId
    );

    SET @UpdatedAntrian = @@ROWCOUNT;

    -- ========================================================================
    -- 3. RINGKASAN VERIFIKASI
    -- ========================================================================
    SELECT
        @CutOffDate     AS CutOffDate,
        @ApplyChanges   AS ApplyChanges,
        @UpdatedHarian  AS UpdatedJadwalPraktekHarian,
        @UpdatedBooking AS UpdatedBooking,
        @UpdatedAntrian AS UpdatedAntrian;

    IF @ApplyChanges = 1
    BEGIN
        COMMIT TRANSACTION;
        PRINT 'COMMIT: Penyelarasan data transaksi cut-off berhasil diterapkan.';
    END
    ELSE
    BEGIN
        ROLLBACK TRANSACTION;
        PRINT 'ROLLBACK (Dry-Run): Tidak ada data yang diubah. Set @ApplyChanges = 1 untuk commit.';
    END
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;

    THROW;
END CATCH;

DROP TABLE #JadwalSyncMap;
GO
