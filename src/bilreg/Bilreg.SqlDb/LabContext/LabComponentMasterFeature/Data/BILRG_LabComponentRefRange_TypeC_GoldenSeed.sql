/* ==============================================================================================
   SCRIPT: BILRG_LabComponentRefRange_TypeC_GoldenSeed.sql
   CONTEXT: LabContext / LabComponentMasterFeature
   TARGET TABLE: BILRG_LabComponentRefRange

   PURPOSE:
   Golden Master Seed standar Rumah Sakit Tipe C Indonesia untuk aturan nilai rujukan
   terstruktur berdasarkan Jenis Kelamin (Gender) dan Rentang Umur (AgeUnit: 1=Day, 2=Month,
   3=Year) beserta batas nilai kritis (CritLow / CritHigh).

   SCOPE (Standar RS Tipe C Indonesia):
   - Hematologi Rutin & Lengkap (HB, WBC, RBC, PLT, HCT, MCV, MCH, MCHC, RDW, Diff Count, ESR)
   - Kimia Klinik (Glukosa, HbA1c, Ureum, Kreatinin, Asam Urat, SGOT/AST, SGPT/ALT,
     Bilirubin Total/Direk, Albumin, Total Protein, Profil Lipid)
   - Elektrolit (Na, K, Cl, Ca)
   - Koagulasi (PT, INR, APTT)
   - Urinalisis & Imunologi/Serologi Kualitatif

   EXECUTION MODE:
   - Idempotent MERGE keyed by (ComponentId, RuleNo).
   - @OverwriteExisting = 0 (default): hanya menyisipkan aturan baru jika ComponentId belum
     memiliki aturan di BILRG_LabComponentRefRange (aman untuk RS yang sudah melakukan kustomisasi).
   - @OverwriteExisting = 1: mengganti seluruh aturan untuk komponen yang ada pada golden seed.
   - Hanya menyisipkan baris untuk ComponentId yang terdaftar di BILRG_LabComponentMaster.
============================================================================================== */

SET NOCOUNT ON;

DECLARE @OverwriteExisting BIT = 0; -- 0 = Insert only for unconfigured components, 1 = Upsert & sync

IF OBJECT_ID('tempdb..#GoldenRefRange') IS NOT NULL DROP TABLE #GoldenRefRange;
CREATE TABLE #GoldenRefRange (
    ComponentId        VARCHAR(7)     NOT NULL,
    RuleNo             INT            NOT NULL,
    Gender             VARCHAR(10)    NOT NULL,
    AgeUnit            INT            NOT NULL, -- 1 = Day, 2 = Month, 3 = Year
    MinAge             DECIMAL(18, 4) NOT NULL,
    MaxAge             DECIMAL(18, 4) NULL,
    NormalLow          DECIMAL(18, 6) NULL,
    NormalHigh         DECIMAL(18, 6) NULL,
    CritLow            DECIMAL(18, 6) NULL,
    CritHigh           DECIMAL(18, 6) NULL,
    ReferenceRangeText VARCHAR(200)   NOT NULL,
    PRIMARY KEY (ComponentId, RuleNo)
);

INSERT INTO #GoldenRefRange (
    ComponentId, RuleNo, Gender, AgeUnit, MinAge, MaxAge,
    NormalLow, NormalHigh, CritLow, CritHigh, ReferenceRangeText
) VALUES
-- =============================================================================================
-- 1. HEMATOLOGI RUTIN & LENGKAP
-- =============================================================================================
-- MLC0001: HB (g/dL)
('MLC0001', 1, 'Any',    1,  0,   28,   13.5, 19.5,  7.0, 22.0, '13.5 - 19.5'),
('MLC0001', 2, 'Any',    2,  1,   12,   10.5, 13.5,  7.0, 20.0, '10.5 - 13.5'),
('MLC0001', 3, 'Any',    3,  1,   12,   11.5, 15.5,  7.0, 20.0, '11.5 - 15.5'),
('MLC0001', 4, 'Male',   3, 12, NULL,   13.0, 17.0,  7.0, 20.0, '13.0 - 17.0'),
('MLC0001', 5, 'Female', 3, 12, NULL,   12.0, 15.0,  7.0, 20.0, '12.0 - 15.0'),

-- MLC0002: WBC (10^3/uL)
('MLC0002', 1, 'Any',    1,  0,   28,    9.0, 30.0,  2.0, 40.0, '9.0 - 30.0'),
('MLC0002', 2, 'Any',    2,  1,   12,    6.0, 17.5,  2.0, 30.0, '6.0 - 17.5'),
('MLC0002', 3, 'Any',    3,  1,   12,    5.0, 14.5,  2.0, 30.0, '5.0 - 14.5'),
('MLC0002', 4, 'Any',    3, 12, NULL,    4.0, 10.0,  2.0, 30.0, '4.0 - 10.0'),

-- MLC0003: RBC (10^6/uL)
('MLC0003', 1, 'Any',    1,  0,   28,    4.0,  6.6,  2.0,  7.5, '4.0 - 6.6'),
('MLC0003', 2, 'Any',    3,  1,   12,    3.9,  5.3,  2.0,  7.0, '3.9 - 5.3'),
('MLC0003', 3, 'Male',   3, 12, NULL,    4.5,  5.9,  2.0,  7.0, '4.5 - 5.9'),
('MLC0003', 4, 'Female', 3, 12, NULL,    4.0,  5.2,  2.0,  7.0, '4.0 - 5.2'),

-- MLC0004: PLT (10^3/uL)
('MLC0004', 1, 'Any',    3,  0, NULL,  150.0, 450.0, 50.0, 1000.0, '150 - 450'),

-- MLC000D: HCT (%)
('MLC000D', 1, 'Any',    1,  0,   28,   42.0, 60.0, 20.0, 68.0, '42.0 - 60.0'),
('MLC000D', 2, 'Any',    3,  1,   12,   34.0, 44.0, 20.0, 60.0, '34.0 - 44.0'),
('MLC000D', 3, 'Male',   3, 12, NULL,   40.0, 52.0, 20.0, 60.0, '40.0 - 52.0'),
('MLC000D', 4, 'Female', 3, 12, NULL,   36.0, 46.0, 20.0, 60.0, '36.0 - 46.0'),

-- MLC000E..MLC0011: Indeks Eritrosit
('MLC000E', 1, 'Any',    3,  0, NULL,   80.0, 100.0, NULL, NULL, '80.0 - 100.0'), -- MCV (fL)
('MLC000F', 1, 'Any',    3,  0, NULL,   27.0,  34.0, NULL, NULL, '27.0 - 34.0'),  -- MCH (pg)
('MLC0010', 1, 'Any',    3,  0, NULL,   32.0,  36.0, NULL, NULL, '32.0 - 36.0'),  -- MCHC (g/dL)
('MLC0011', 1, 'Any',    3,  0, NULL,   11.5,  14.5, NULL, NULL, '11.5 - 14.5'),  -- RDW (%)

-- MLC0012..MLC0016: Hitung Jenis Leukosit (%)
('MLC0012', 1, 'Any',    3,  0, NULL,   50.0,  70.0, NULL, NULL, '50 - 70'),      -- Neutrofil %
('MLC0013', 1, 'Any',    3,  0, NULL,   20.0,  40.0, NULL, NULL, '20 - 40'),      -- Limfosit %
('MLC0014', 1, 'Any',    3,  0, NULL,    2.0,   8.0, NULL, NULL, '2 - 8'),        -- Monosit %
('MLC0015', 1, 'Any',    3,  0, NULL,    1.0,   4.0, NULL, NULL, '1 - 4'),        -- Eosinofil %
('MLC0016', 1, 'Any',    3,  0, NULL,    0.0,   1.0, NULL, NULL, '0 - 1'),        -- Basofil %

-- MLC001C: ESR / LED (mm/hr)
('MLC001C', 1, 'Male',   3,  0, NULL,    0.0,  15.0, NULL, NULL, '0 - 15'),
('MLC001C', 2, 'Female', 3,  0, NULL,    0.0,  20.0, NULL, NULL, '0 - 20'),

-- =============================================================================================
-- 2. KIMIA KLINIK
-- =============================================================================================
-- MLC0005: Glukosa Darah (mg/dL)
('MLC0005', 1, 'Any',    1,  0,   28,   45.0, 120.0, 30.0, 300.0, '45 - 120'),
('MLC0005', 2, 'Any',    2,  1,   12,   60.0, 140.0, 45.0, 450.0, '60 - 140'),
('MLC0005', 3, 'Any',    3,  1, NULL,   70.0, 140.0, 45.0, 450.0, '70 - 140'),

-- MLC0037: HbA1c (%)
('MLC0037', 1, 'Any',    3,  0, NULL,    4.0,   5.6, NULL, NULL, '4.0 - 5.6'),

-- MLC0006: Ureum (mg/dL)
('MLC0006', 1, 'Any',    3,  0,   12,   10.0,  40.0, NULL, NULL, '10 - 40'),
('MLC0006', 2, 'Any',    3, 12, NULL,   15.0,  45.0, NULL, NULL, '15 - 45'),

-- MLC0007: Kreatinin (mg/dL)
('MLC0007', 1, 'Any',    3,  0,   12,    0.3,   0.8, NULL,  3.5, '0.3 - 0.8'),
('MLC0007', 2, 'Male',   3, 12, NULL,    0.7,   1.3, NULL,  5.0, '0.7 - 1.3'),
('MLC0007', 3, 'Female', 3, 12, NULL,    0.6,   1.1, NULL,  5.0, '0.6 - 1.1'),

-- MLC0033: Asam Urat (mg/dL)
('MLC0033', 1, 'Any',    3,  0,   12,    2.0,   5.5, NULL, NULL, '2.0 - 5.5'),
('MLC0033', 2, 'Male',   3, 12, NULL,    3.5,   7.2, NULL, NULL, '3.5 - 7.2'),
('MLC0033', 3, 'Female', 3, 12, NULL,    2.6,   6.0, NULL, NULL, '2.6 - 6.0'),

-- MLC0008: ALT / SGPT (U/L)
('MLC0008', 1, 'Male',   3,  0, NULL,    0.0,  41.0, NULL, NULL, '0 - 41'),
('MLC0008', 2, 'Female', 3,  0, NULL,    0.0,  33.0, NULL, NULL, '0 - 33'),

-- MLC0009: AST / SGOT (U/L)
('MLC0009', 1, 'Male',   3,  0, NULL,    0.0,  40.0, NULL, NULL, '0 - 40'),
('MLC0009', 2, 'Female', 3,  0, NULL,    0.0,  32.0, NULL, NULL, '0 - 32'),

-- MLC0027: Bilirubin Total (mg/dL)
('MLC0027', 1, 'Any',    1,  0,    7,    0.0,  12.0, NULL, 15.0, '0.0 - 12.0'),
('MLC0027', 2, 'Any',    1,  7,   28,    0.0,   5.0, NULL, 15.0, '0.0 - 5.0'),
('MLC0027', 3, 'Any',    2,  1,   12,    0.2,   1.2, NULL, 10.0, '0.2 - 1.2'),
('MLC0027', 4, 'Any',    3,  1, NULL,    0.2,   1.2, NULL, 10.0, '0.2 - 1.2'),

-- MLC0028: Bilirubin Direk (mg/dL)
('MLC0028', 1, 'Any',    3,  0, NULL,    0.0,   0.3, NULL, NULL, '0.0 - 0.3'),

-- MLC002D: Albumin (g/dL)
('MLC002D', 1, 'Any',    3,  0, NULL,    3.5,   5.2,  2.0, NULL, '3.5 - 5.2'),

-- MLC002E: Total Protein (g/dL)
('MLC002E', 1, 'Any',    3,  0, NULL,    6.4,   8.3, NULL, NULL, '6.4 - 8.3'),

-- MLC000A, MLC004D, MLC004E, MLC004F: Profil Lipid (mg/dL)
('MLC000A', 1, 'Any',    3,  0, NULL,   NULL, 200.0, NULL, NULL, '< 200'),
('MLC004D', 1, 'Male',   3,  0, NULL,   40.0,  NULL, NULL, NULL, '> 40'),
('MLC004D', 2, 'Female', 3,  0, NULL,   50.0,  NULL, NULL, NULL, '> 50'),
('MLC004E', 1, 'Any',    3,  0, NULL,   NULL, 100.0, NULL, NULL, '< 100'),
('MLC004F', 1, 'Any',    3,  0, NULL,   NULL, 150.0, NULL, NULL, '< 150'),

-- =============================================================================================
-- 3. ELEKTROLIT
-- =============================================================================================
('MLC0054', 1, 'Any',    3,  0, NULL,  135.0, 145.0, 120.0, 160.0, '135 - 145'), -- Na (mmol/L)
('MLC0055', 1, 'Any',    3,  0, NULL,    3.5,   5.1,   2.8,   6.2, '3.5 - 5.1'), -- K (mmol/L)
('MLC0056', 1, 'Any',    3,  0, NULL,   98.0, 107.0,  80.0, 115.0, '98 - 107'),  -- Cl (mmol/L)
('MLC0034', 1, 'Any',    3,  0, NULL,    8.6,  10.2,   6.5,  13.0, '8.6 - 10.2'),-- Ca (mg/dL)

-- =============================================================================================
-- 4. KOAGULASI
-- =============================================================================================
('MLC005F', 1, 'Any',    3,  0, NULL,   11.0,  14.5, NULL,  30.0, '11.0 - 14.5'), -- PT (sec)
('MLC0060', 1, 'Any',    3,  0, NULL,    0.8,   1.2, NULL,   5.0, '0.8 - 1.2'),   -- INR
('MLC0061', 1, 'Any',    3,  0, NULL,   25.0,  38.0, NULL,  70.0, '25.0 - 38.0'), -- APTT (sec)

-- =============================================================================================
-- 5. URINALISIS & SEROLOGI KUALITATIF
-- =============================================================================================
('MLC000B', 1, 'Any',    3,  0, NULL,    4.5,   8.0, NULL, NULL, '4.5 - 8.0'),     -- Urine pH
('MLC0094', 1, 'Any',    3,  0, NULL,  1.005, 1.030, NULL, NULL, '1.005 - 1.030'), -- Urine SG
('MLC008E', 1, 'Any',    3,  0, NULL,   NULL,  NULL, NULL, NULL, 'Negatif'),       -- Urine Protein
('MLC008F', 1, 'Any',    3,  0, NULL,   NULL,  NULL, NULL, NULL, 'Negatif'),       -- Urine Glucose
('MLC0090', 1, 'Any',    3,  0, NULL,   NULL,  NULL, NULL, NULL, 'Negatif'),       -- Urine Ketone
('MLC0091', 1, 'Any',    3,  0, NULL,   NULL,  NULL, NULL, NULL, 'Negatif'),       -- Urine Blood
('MLC0092', 1, 'Any',    3,  0, NULL,   NULL,  NULL, NULL, NULL, 'Negatif'),       -- Urine Nitrite
('MLC0093', 1, 'Any',    3,  0, NULL,   NULL,  NULL, NULL, NULL, 'Negatif'),       -- Urine Leukocyte
('MLC0095', 1, 'Any',    3,  0, NULL,   NULL,  NULL, NULL, NULL, 'Normal'),        -- Urine Urobilinogen
('MLC0096', 1, 'Any',    3,  0, NULL,   NULL,  NULL, NULL, NULL, 'Negatif'),       -- Urine Bilirubin

('MLC0069', 1, 'Any',    3,  0, NULL,   NULL,  NULL, NULL, NULL, 'Non-Reaktif'),   -- HBsAg
('MLC006F', 1, 'Any',    3,  0, NULL,   NULL,  NULL, NULL, NULL, 'Non-Reaktif'),   -- Anti-HCV
('MLC0070', 1, 'Any',    3,  0, NULL,   NULL,  NULL, NULL, NULL, 'Non-Reaktif'),   -- Anti-HIV
('MLC0073', 1, 'Any',    3,  0, NULL,   NULL,  NULL, NULL, NULL, 'Non-Reaktif'),   -- VDRL
('MLC0075', 1, 'Any',    3,  0, NULL,   NULL,  NULL, NULL, NULL, 'Negatif'),       -- Dengue NS1
('MLC0076', 1, 'Any',    3,  0, NULL,   NULL,  NULL, NULL, NULL, 'Negatif'),       -- Dengue IgM
('MLC0077', 1, 'Any',    3,  0, NULL,   NULL,  NULL, NULL, NULL, 'Negatif'),       -- Dengue IgG
('MLC0087', 1, 'Any',    3,  0, NULL,   NULL,  NULL, NULL, NULL, 'Negatif'),       -- Malaria RDT
('MLC0089', 1, 'Any',    3,  0, NULL,   NULL,  NULL, NULL, NULL, 'Negatif');       -- COVID Antigen

-- =============================================================================================
-- APPLY TO BILRG_LabComponentRefRange (Only for existing ComponentIds in BILRG_LabComponentMaster)
-- =============================================================================================
BEGIN TRANSACTION;

IF @OverwriteExisting = 1
BEGIN
    DELETE tgt
    FROM BILRG_LabComponentRefRange tgt
    WHERE EXISTS (SELECT 1 FROM #GoldenRefRange g WHERE g.ComponentId = tgt.ComponentId);
END

INSERT INTO BILRG_LabComponentRefRange (
    ComponentId, RuleNo, Gender, AgeUnit, MinAge, MaxAge,
    NormalLow, NormalHigh, CritLow, CritHigh, ReferenceRangeText
)
SELECT
    g.ComponentId, g.RuleNo, g.Gender, g.AgeUnit, g.MinAge, g.MaxAge,
    g.NormalLow, g.NormalHigh, g.CritLow, g.CritHigh, g.ReferenceRangeText
FROM #GoldenRefRange g
JOIN BILRG_LabComponentMaster cm ON cm.ComponentId = g.ComponentId
WHERE NOT EXISTS (
    SELECT 1
    FROM BILRG_LabComponentRefRange existing
    WHERE existing.ComponentId = g.ComponentId
);

SELECT
    COUNT(DISTINCT ComponentId) AS SeededComponents,
    COUNT(*) AS TotalRulesInTable
FROM BILRG_LabComponentRefRange;

COMMIT TRANSACTION;
DROP TABLE #GoldenRefRange;
GO
