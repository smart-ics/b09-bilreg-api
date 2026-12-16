-- BILRG_LabSpecimenMaster.dataseed.sql
-- Seed initial standard laboratory specimens with SNOMED-CT codes (http://snomed.info/sct)

IF NOT EXISTS (SELECT 1 FROM BILRG_LabSpecimenMaster WHERE SpecimenId = 'SPM-SERUM')
BEGIN
    INSERT INTO BILRG_LabSpecimenMaster (SpecimenId, SpecimenCode, SpecimenName, SnomedCode, IsActive, CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate)
    VALUES ('SPM-SERUM', 'SERUM', 'Serum', '119364003', 1, 'SEED', '3000-01-01', 'SEED', '3000-01-01', '', '3000-01-01');
END;

IF NOT EXISTS (SELECT 1 FROM BILRG_LabSpecimenMaster WHERE SpecimenId = 'SPM-PLASMA')
BEGIN
    INSERT INTO BILRG_LabSpecimenMaster (SpecimenId, SpecimenCode, SpecimenName, SnomedCode, IsActive, CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate)
    VALUES ('SPM-PLASMA', 'PLASMA', 'Plasma', '119361006', 1, 'SEED', '3000-01-01', 'SEED', '3000-01-01', '', '3000-01-01');
END;

IF NOT EXISTS (SELECT 1 FROM BILRG_LabSpecimenMaster WHERE SpecimenId = 'SPM-WB')
BEGIN
    INSERT INTO BILRG_LabSpecimenMaster (SpecimenId, SpecimenCode, SpecimenName, SnomedCode, IsActive, CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate)
    VALUES ('SPM-WB', 'WHOLE_BLOOD', 'Whole Blood / EDTA', '119297000', 1, 'SEED', '3000-01-01', 'SEED', '3000-01-01', '', '3000-01-01');
END;

IF NOT EXISTS (SELECT 1 FROM BILRG_LabSpecimenMaster WHERE SpecimenId = 'SPM-VENOUS')
BEGIN
    INSERT INTO BILRG_LabSpecimenMaster (SpecimenId, SpecimenCode, SpecimenName, SnomedCode, IsActive, CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate)
    VALUES ('SPM-VENOUS', 'VENOUS_BLOOD', 'Venous Blood', '122555007', 1, 'SEED', '3000-01-01', 'SEED', '3000-01-01', '', '3000-01-01');
END;

IF NOT EXISTS (SELECT 1 FROM BILRG_LabSpecimenMaster WHERE SpecimenId = 'SPM-URINE')
BEGIN
    INSERT INTO BILRG_LabSpecimenMaster (SpecimenId, SpecimenCode, SpecimenName, SnomedCode, IsActive, CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate)
    VALUES ('SPM-URINE', 'URINE', 'Urine', '122575003', 1, 'SEED', '3000-01-01', 'SEED', '3000-01-01', '', '3000-01-01');
END;

IF NOT EXISTS (SELECT 1 FROM BILRG_LabSpecimenMaster WHERE SpecimenId = 'SPM-SPUTUM')
BEGIN
    INSERT INTO BILRG_LabSpecimenMaster (SpecimenId, SpecimenCode, SpecimenName, SnomedCode, IsActive, CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate)
    VALUES ('SPM-SPUTUM', 'SPUTUM', 'Sputum', '119334006', 1, 'SEED', '3000-01-01', 'SEED', '3000-01-01', '', '3000-01-01');
END;

IF NOT EXISTS (SELECT 1 FROM BILRG_LabSpecimenMaster WHERE SpecimenId = 'SPM-FECES')
BEGIN
    INSERT INTO BILRG_LabSpecimenMaster (SpecimenId, SpecimenCode, SpecimenName, SnomedCode, IsActive, CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate)
    VALUES ('SPM-FECES', 'FECES', 'Feces / Stool', '119339001', 1, 'SEED', '3000-01-01', 'SEED', '3000-01-01', '', '3000-01-01');
END;

IF NOT EXISTS (SELECT 1 FROM BILRG_LabSpecimenMaster WHERE SpecimenId = 'SPM-SWAB')
BEGIN
    INSERT INTO BILRG_LabSpecimenMaster (SpecimenId, SpecimenCode, SpecimenName, SnomedCode, IsActive, CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate)
    VALUES ('SPM-SWAB', 'SWAB', 'Swab', '257261003', 1, 'SEED', '3000-01-01', 'SEED', '3000-01-01', '', '3000-01-01');
END;

IF NOT EXISTS (SELECT 1 FROM BILRG_LabSpecimenMaster WHERE SpecimenId = 'SPM-SWABNP')
BEGIN
    INSERT INTO BILRG_LabSpecimenMaster (SpecimenId, SpecimenCode, SpecimenName, SnomedCode, IsActive, CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate)
    VALUES ('SPM-SWABNP', 'SWAB_NP', 'Nasopharyngeal Swab', '258500001', 1, 'SEED', '3000-01-01', 'SEED', '3000-01-01', '', '3000-01-01');
END;

IF NOT EXISTS (SELECT 1 FROM BILRG_LabSpecimenMaster WHERE SpecimenId = 'SPM-CSF')
BEGIN
    INSERT INTO BILRG_LabSpecimenMaster (SpecimenId, SpecimenCode, SpecimenName, SnomedCode, IsActive, CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate)
    VALUES ('SPM-CSF', 'CSF', 'Cerebrospinal Fluid (CSF)', '258450006', 1, 'SEED', '3000-01-01', 'SEED', '3000-01-01', '', '3000-01-01');
END;

IF NOT EXISTS (SELECT 1 FROM BILRG_LabSpecimenMaster WHERE SpecimenId = 'SPM-TISSUE')
BEGIN
    INSERT INTO BILRG_LabSpecimenMaster (SpecimenId, SpecimenCode, SpecimenName, SnomedCode, IsActive, CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate)
    VALUES ('SPM-TISSUE', 'TISSUE', 'Tissue', '119376003', 1, 'SEED', '3000-01-01', 'SEED', '3000-01-01', '', '3000-01-01');
END;

IF NOT EXISTS (SELECT 1 FROM BILRG_LabSpecimenMaster WHERE SpecimenId = 'SPM-PUS')
BEGIN
    INSERT INTO BILRG_LabSpecimenMaster (SpecimenId, SpecimenCode, SpecimenName, SnomedCode, IsActive, CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate)
    VALUES ('SPM-PUS', 'PUS', 'Pus / Abscess', '119323008', 1, 'SEED', '3000-01-01', 'SEED', '3000-01-01', '', '3000-01-01');
END;

IF NOT EXISTS (SELECT 1 FROM BILRG_LabSpecimenMaster WHERE SpecimenId = 'SPM-PLEURA')
BEGIN
    INSERT INTO BILRG_LabSpecimenMaster (SpecimenId, SpecimenCode, SpecimenName, SnomedCode, IsActive, CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate)
    VALUES ('SPM-PLEURA', 'PLEURA', 'Pleural Fluid', '418564007', 1, 'SEED', '3000-01-01', 'SEED', '3000-01-01', '', '3000-01-01');
END;
GO
