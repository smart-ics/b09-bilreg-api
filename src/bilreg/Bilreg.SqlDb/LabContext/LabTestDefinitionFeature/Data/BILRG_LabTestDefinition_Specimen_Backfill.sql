-- BILRG_LabTestDefinition_Specimen_Backfill.sql
-- Idempotent backfill mapping existing BILRG_LabTestDefinition.SpecimenType values
-- to SpecimenId and SnomedSpecimenCode from BILRG_LabSpecimenMaster.

UPDATE d
SET d.SpecimenId = s.SpecimenId,
    d.SnomedSpecimenCode = s.SnomedCode
FROM BILRG_LabTestDefinition d
INNER JOIN BILRG_LabSpecimenMaster s
    ON s.VodUser = ''
    AND s.IsActive = 1
    AND (
        UPPER(LTRIM(RTRIM(d.SpecimenType))) = UPPER(s.SpecimenCode)
        OR UPPER(LTRIM(RTRIM(d.SpecimenType))) = UPPER(s.SpecimenName)
        OR (UPPER(LTRIM(RTRIM(d.SpecimenType))) IN ('DARAH', 'BLOOD', 'EDTA', 'DARAH EDTA', 'WHOLE BLOOD', 'WHOLE_BLOOD') AND s.SpecimenId = 'SPM-WB')
        OR (UPPER(LTRIM(RTRIM(d.SpecimenType))) IN ('DARAH VENA', 'VENOUS BLOOD', 'VENOUS_BLOOD') AND s.SpecimenId = 'SPM-VENOUS')
        OR (UPPER(LTRIM(RTRIM(d.SpecimenType))) IN ('SERUM', 'DARAH BEKU') AND s.SpecimenId = 'SPM-SERUM')
        OR (UPPER(LTRIM(RTRIM(d.SpecimenType))) IN ('PLASMA', 'CITRATE', 'DARAH SITRAT') AND s.SpecimenId = 'SPM-PLASMA')
        OR (UPPER(LTRIM(RTRIM(d.SpecimenType))) IN ('URIN', 'URINE', 'AIR KENCING') AND s.SpecimenId = 'SPM-URINE')
        OR (UPPER(LTRIM(RTRIM(d.SpecimenType))) IN ('SPUTUM', 'DAHAK') AND s.SpecimenId = 'SPM-SPUTUM')
        OR (UPPER(LTRIM(RTRIM(d.SpecimenType))) IN ('FESES', 'FECES', 'STOOL', 'TINJA') AND s.SpecimenId = 'SPM-FECES')
        OR (UPPER(LTRIM(RTRIM(d.SpecimenType))) IN ('SWAB', 'APUSAN') AND s.SpecimenId = 'SPM-SWAB')
        OR (UPPER(LTRIM(RTRIM(d.SpecimenType))) IN ('SWAB NASOFARING', 'NASOPHARYNGEAL SWAB', 'SWAB_NP') AND s.SpecimenId = 'SPM-SWABNP')
        OR (UPPER(LTRIM(RTRIM(d.SpecimenType))) IN ('CSF', 'LCS', 'CAIRAN OTAK') AND s.SpecimenId = 'SPM-CSF')
        OR (UPPER(LTRIM(RTRIM(d.SpecimenType))) IN ('JARINGAN', 'TISSUE', 'BIOPSI') AND s.SpecimenId = 'SPM-TISSUE')
        OR (UPPER(LTRIM(RTRIM(d.SpecimenType))) IN ('PUS', 'NANAH', 'ABSES') AND s.SpecimenId = 'SPM-PUS')
        OR (UPPER(LTRIM(RTRIM(d.SpecimenType))) IN ('PLEURA', 'CAIRAN PLEURA', 'PLEURAL FLUID') AND s.SpecimenId = 'SPM-PLEURA')
    )
WHERE (d.SpecimenId IS NULL OR d.SpecimenId = '')
  AND d.SpecimenType IS NOT NULL
  AND LTRIM(RTRIM(d.SpecimenType)) <> '';
GO
