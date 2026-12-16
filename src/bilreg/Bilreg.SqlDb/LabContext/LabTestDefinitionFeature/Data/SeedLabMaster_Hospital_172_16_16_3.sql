/* ==============================================================================================
   SCRIPT: SeedLabMaster_Hospital_172_16_16_3.sql
   CONTEXT: LabContext (Master & Test Definition Seeding)
   TARGET DATABASE: HOSPITAL (server: 172.16.16.3)

   PURPOSE:
   1. Seed canonical BILRG_LabDiscipline (7 rows) & BILRG_LabTestGroup (11 rows)
   2. Seed BILRG_LabComponentMaster (169 base + MLC00AA..MLC00D2 + MLC00D3..MLC0113 client analytes)
   3. Map legacy TA_TARIF (LAB%) & TA_TARIF6 / TA_JENIS_PEMERIKSAAN -> BILRG_LabTestDefinition
      & BILRG_LabTestComponent (excluding section header rows, enforcing unique ComponentId per LTD)
   4. Sync standard ReferenceRangeOverride on BILRG_LabTestComponent & backfill BILRG_LabOrderItemComponent
   5. Validate zero duplicates & report summary
   ============================================================================================== */

SET NOCOUNT ON;

DECLARE @DryRun  BIT         = 1;           -- 1 = Dry-Run (Rollback), 0 = Commit Live
DECLARE @CrtUser VARCHAR(50) = 'SEED';
DECLARE @Now     DATETIME    = GETDATE();

BEGIN TRANSACTION;

BEGIN TRY
    -- -----------------------------------------------------------------------------------------
    -- STEP 1: SEED CANONICAL DISCIPLINES (BILRG_LabDiscipline)
    -- -----------------------------------------------------------------------------------------
    INSERT INTO BILRG_LabDiscipline (DisciplineId, DisciplineName, CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate)
    SELECT d.DisciplineId, d.DisciplineName, @CrtUser, @Now, @CrtUser, @Now, '', '3000-01-01'
    FROM (VALUES
        ('DISC-HEM', 'Hematologi'),
        ('DISC-KIM', 'Kimia Klinik'),
        ('DISC-IMM', 'Imunologi & Serologi'),
        ('DISC-URI', 'Urinalisis & Feses'),
        ('DISC-MIK', 'Mikrobiologi Klinik'),
        ('DISC-PAH', 'Patologi Anatomi - Histopatologi'),
        ('DISC-PAS', 'Patologi Anatomi - Sitologi')
    ) AS d(DisciplineId, DisciplineName)
    WHERE NOT EXISTS (SELECT 1 FROM BILRG_LabDiscipline WHERE DisciplineId = d.DisciplineId);

    -- -----------------------------------------------------------------------------------------
    -- STEP 2: SEED CANONICAL TEST GROUPS (BILRG_LabTestGroup)
    -- -----------------------------------------------------------------------------------------
    INSERT INTO BILRG_LabTestGroup (TestGroupId, TestGroupName, CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate)
    SELECT g.TestGroupId, g.TestGroupName, @CrtUser, @Now, '', '3000-01-01', '', '3000-01-01'
    FROM (VALUES
        ('GRP-HEM', 'Hematologi'),
        ('GRP-KIM', 'Kimia Klinik'),
        ('GRP-LIP', 'Profil Lipid & Kolesterol'),
        ('GRP-URI', 'Urinalisis'),
        ('GRP-FCS', 'Feses & Parasitologi'),
        ('GRP-IMM', 'Imunologi & Serologi'),
        ('GRP-KOA', 'Koagulasi & Hemostasis'),
        ('GRP-MIK', 'Mikrobiologi Klinik'),
        ('GRP-PAH', 'Patologi Anatomi - Histopatologi'),
        ('GRP-PAS', 'Patologi Anatomi - Sitologi'),
        ('GRP-LL',  'Pemeriksaan Khusus / Lainnya')
    ) AS g(TestGroupId, TestGroupName)
    WHERE NOT EXISTS (SELECT 1 FROM BILRG_LabTestGroup WHERE TestGroupId = g.TestGroupId);

    -- -----------------------------------------------------------------------------------------
    -- STEP 3: SEED & ENRICH BILRG_LabComponentMaster
    -- -----------------------------------------------------------------------------------------
    IF OBJECT_ID('tempdb..#MasterAnalytes') IS NOT NULL DROP TABLE #MasterAnalytes;
    CREATE TABLE #MasterAnalytes (
        ComponentId            VARCHAR(7)   NOT NULL PRIMARY KEY,
        LoincCode              VARCHAR(20)  NULL,
        ComponentCode          VARCHAR(30)  NOT NULL,
        ComponentName          VARCHAR(120) NOT NULL,
        ComponentNameIndonesia VARCHAR(120) NULL,
        ResultType             INT          NOT NULL,
        DefaultUnit            VARCHAR(30)  NOT NULL,
        IsSystem               BIT          NOT NULL,
        IsActive               BIT          NOT NULL
    );

    INSERT INTO #MasterAnalytes (ComponentId, LoincCode, ComponentCode, ComponentName, ComponentNameIndonesia, ResultType, DefaultUnit, IsSystem, IsActive)
    VALUES
    -- 169 Standard Kemenkes/LOINC Analytes
    ('MLC0001', '718-7', 'HB', 'Hemoglobin', 'Hemoglobin', 1, 'g/dL', 1, 1),
    ('MLC0002', '6690-2', 'WBC', 'Leukocyte', 'Leukosit', 1, '10^3/uL', 1, 1),
    ('MLC0003', '789-8', 'RBC', 'Erythrocyte', 'Eritrosit', 1, '10^6/uL', 1, 1),
    ('MLC0004', '777-3', 'PLT', 'Platelet', 'Trombosit', 1, '10^3/uL', 1, 1),
    ('MLC0005', '2345-7', 'GLU', 'Glucose', 'Glukosa Darah', 1, 'mg/dL', 1, 1),
    ('MLC0006', '3094-0', 'UREA', 'Urea', 'Urea', 1, 'mg/dL', 1, 1),
    ('MLC0007', '2160-0', 'CREA', 'Creatinine', 'Kreatinin', 1, 'mg/dL', 1, 1),
    ('MLC0008', '1742-6', 'ALT', 'Alanine Aminotransferase', 'Alanin Aminotransferase', 1, 'U/L', 1, 1),
    ('MLC0009', '1920-8', 'AST', 'Aspartate Aminotransferase', 'Aspartat Aminotransferase', 1, 'U/L', 1, 1),
    ('MLC000A', '2093-3', 'CHOL', 'Total Cholesterol', 'Kolesterol Total', 1, 'mg/dL', 1, 1),
    ('MLC000B', NULL, 'URINE_PH', 'Urine pH', 'pH Urin', 1, '', 1, 1),
    ('MLC000C', NULL, 'REMARK', 'Remark', 'Catatan', 4, '', 1, 0),
    ('MLC000D', '4544-3', 'HCT', 'Hematocrit', 'Hematokrit', 1, '%', 1, 1),
    ('MLC000E', '787-2', 'MCV', 'Mean Corpuscular Volume', 'Volume Eritrosit Tengah', 1, 'fL', 1, 1),
    ('MLC000F', '785-6', 'MCH', 'Mean Corpuscular Hemoglobin', 'Hemoglobin Eritrosit Tengah', 1, 'pg', 1, 1),
    ('MLC0010', '786-4', 'MCHC', 'Mean Corpuscular Hemoglobin Concentration', 'Konsentrasi Hemoglobin Eritrosit Tengah', 1, 'g/dL', 1, 1),
    ('MLC0011', '788-0', 'RDW', 'Red Cell Distribution Width', 'Lebar Distribusi Eritrosit', 1, '%', 1, 1),
    ('MLC0012', '770-8', 'NEUT_PCT', 'Neutrophil Percent', 'Neutrofil %', 1, '%', 1, 1),
    ('MLC0013', '736-9', 'LYMPH_PCT', 'Lymphocyte Percent', 'Limfosit %', 1, '%', 1, 1),
    ('MLC0014', '5905-5', 'MONO_PCT', 'Monocyte Percent', 'Monosit %', 1, '%', 1, 1),
    ('MLC0015', '713-8', 'EO_PCT', 'Eosinophil Percent', 'Eosinofil %', 1, '%', 1, 1),
    ('MLC0016', '706-2', 'BASO_PCT', 'Basophil Percent', 'Basofil %', 1, '%', 1, 1),
    ('MLC0017', '751-8', 'NEUT_ABS', 'Neutrophil Absolute', 'Neutrofil Absolut', 1, '10^3/uL', 1, 1),
    ('MLC0018', '731-0', 'LYMPH_ABS', 'Lymphocyte Absolute', 'Limfosit Absolut', 1, '10^3/uL', 1, 1),
    ('MLC0019', '742-7', 'MONO_ABS', 'Monocyte Absolute', 'Monosit Absolut', 1, '10^3/uL', 1, 1),
    ('MLC001A', '711-2', 'EO_ABS', 'Eosinophil Absolute', 'Eosinofil Absolut', 1, '10^3/uL', 1, 1),
    ('MLC001B', '704-7', 'BASO_ABS', 'Basophil Absolute', 'Basofil Absolut', 1, '10^3/uL', 1, 1),
    ('MLC001C', '4537-7', 'ESR', 'Erythrocyte Sedimentation Rate', 'Laju Endap Darah', 1, 'mm/hr', 1, 1),
    ('MLC001D', '4679-7', 'RETIC', 'Reticulocyte Count', 'Retikulosit', 1, '%', 1, 1),
    ('MLC001E', '32623-1', 'MPV', 'Mean Platelet Volume', 'Volume Trombosit Tengah', 1, 'fL', 1, 1),
    ('MLC001F', '32207-3', 'PDW', 'Platelet Distribution Width', 'Lebar Distribusi Trombosit', 1, 'fL', 1, 1),
    ('MLC0020', '51637-7', 'PCT', 'Plateletcrit', 'Plateletcrit', 1, '%', 1, 1),
    ('MLC0021', '773-2', 'NRBC', 'Nucleated Red Blood Cell', 'Eritrosit Bermi Inti', 1, '/100 WBC', 1, 1),
    ('MLC0022', '882-1', 'ABO', 'ABO Blood Group', 'Golongan Darah ABO', 3, '', 1, 1),
    ('MLC0023', '10331-7', 'RH', 'Rh Blood Group', 'Rh', 3, '', 1, 1),
    ('MLC0024', '38518-7', 'IG_PCT', 'Immature Granulocyte Percent', 'Granulosit Immatur %', 1, '%', 1, 1),
    ('MLC0025', NULL, 'BAND_PCT', 'Band Neutrophil Percent', 'Stab %', 1, '%', 1, 1),
    ('MLC0026', NULL, 'HCT_CORR', 'Corrected Hematocrit', 'Hematokrit Terkoreksi', 1, '%', 1, 1),
    ('MLC0027', '1975-2', 'BILI_T', 'Bilirubin Total', 'Bilirubin Total', 1, 'mg/dL', 1, 1),
    ('MLC0028', '1968-7', 'BILI_D', 'Bilirubin Direct', 'Bilirubin Direk', 1, 'mg/dL', 1, 1),
    ('MLC0029', NULL, 'BILI_I', 'Bilirubin Indirect', 'Bilirubin Indirek', 1, 'mg/dL', 1, 1),
    ('MLC002A', '6768-6', 'ALP', 'Alkaline Phosphatase', 'Alkaline Fosfatase', 1, 'U/L', 1, 1),
    ('MLC002B', '2324-2', 'GGT', 'Gamma Glutamyl Transferase', 'Gamma GT', 1, 'U/L', 1, 1),
    ('MLC002C', '2532-7', 'LDH', 'Lactate Dehydrogenase', 'Laktat Dehidrogenase', 1, 'U/L', 1, 1),
    ('MLC002D', '1751-7', 'ALB', 'Albumin', 'Albumin', 1, 'g/dL', 1, 1),
    ('MLC002E', '2885-2', 'TP', 'Total Protein', 'Protein Total', 1, 'g/dL', 1, 1),
    ('MLC002F', NULL, 'GLOB', 'Globulin', 'Globulin', 1, 'g/dL', 1, 1),
    ('MLC0030', NULL, 'AG_RATIO', 'Albumin Globulin Ratio', 'Rasio Albumin Globulin', 1, 'ratio', 1, 1),
    ('MLC0031', '1798-8', 'AMYL', 'Amylase', 'Amilase', 1, 'U/L', 1, 1),
    ('MLC0032', '3040-7', 'LIPASE', 'Lipase', 'Lipase', 1, 'U/L', 1, 1),
    ('MLC0033', '3084-1', 'UA', 'Uric Acid', 'Asam Urat', 1, 'mg/dL', 1, 1),
    ('MLC0034', '17861-6', 'CA', 'Calcium', 'Kalsium', 1, 'mg/dL', 1, 1),
    ('MLC0035', '2777-1', 'PHOS', 'Phosphorus', 'Fosfor Anorganik', 1, 'mg/dL', 1, 1),
    ('MLC0036', '19123-9', 'MG', 'Magnesium', 'Magnesium', 1, 'mg/dL', 1, 1),
    ('MLC0037', '4548-4', 'HBA1C', 'Hemoglobin A1c', 'HbA1c', 1, '%', 1, 1),
    ('MLC0038', '1988-5', 'CRP', 'C-Reactive Protein', 'Protein C Reaktif', 1, 'mg/L', 1, 1),
    ('MLC0039', '30522-7', 'HSCRP', 'High Sensitivity CRP', 'hs-CRP', 1, 'mg/L', 1, 1),
    ('MLC003A', '2276-4', 'FERR', 'Ferritin', 'Ferritin', 1, 'ng/mL', 1, 1),
    ('MLC003B', '2498-4', 'IRON', 'Iron', 'Besi Serum', 1, 'ug/dL', 1, 1),
    ('MLC003C', '2500-7', 'TIBC', 'Total Iron Binding Capacity', 'TIBC', 1, 'ug/dL', 1, 1),
    ('MLC003D', '3034-0', 'TRANSFERRIN', 'Transferrin', 'Transferin', 1, 'mg/dL', 1, 1),
    ('MLC003E', '3016-3', 'TSH', 'Thyroid Stimulating Hormone', 'TSH', 1, 'mIU/L', 1, 1),
    ('MLC003F', '3024-7', 'FT4', 'Free Thyroxine', 'FT4', 1, 'ng/dL', 1, 1),
    ('MLC0040', '3051-0', 'FT3', 'Free Triiodothyronine', 'FT3', 1, 'pg/mL', 1, 1),
    ('MLC0041', '30934-4', 'BNP', 'B-Type Natriuretic Peptide', 'BNP', 1, 'pg/mL', 1, 1),
    ('MLC0042', '33762-6', 'NT_PROBNP', 'NT-proBNP', 'NT-proBNP', 1, 'pg/mL', 1, 1),
    ('MLC0043', '2157-6', 'CK', 'Creatine Kinase', 'Kreatin Kinase', 1, 'U/L', 1, 1),
    ('MLC0044', '13969-1', 'CKMB', 'Creatine Kinase MB', 'CK-MB', 1, 'ng/mL', 1, 1),
    ('MLC0045', '10839-9', 'TROP_I', 'Troponin I', 'Troponin I', 1, 'ng/mL', 1, 1),
    ('MLC0046', '6598-7', 'TROP_T', 'Troponin T', 'Troponin T', 1, 'ng/mL', 1, 1),
    ('MLC0047', '62238-1', 'EGFR', 'Estimated Glomerular Filtration Rate', 'eGFR', 1, 'mL/min/1.73m2', 1, 1),
    ('MLC0048', NULL, 'CREAT_CLR', 'Creatinine Clearance', 'Klearance Kreatinin', 1, 'mL/min', 1, 1),
    ('MLC0049', '33959-8', 'PROCALC', 'Procalcitonin', 'Prokalsitonin', 1, 'ng/mL', 1, 1),
    ('MLC004A', '21198-7', 'BHCG', 'Beta Human Chorionic Gonadotropin', 'Beta HCG', 1, 'mIU/mL', 1, 1),
    ('MLC004B', '22767-0', 'NH3', 'Ammonia', 'Amonia', 1, 'umol/L', 1, 1),
    ('MLC004C', '20448-7', 'INSULIN', 'Insulin', 'Insulin', 1, 'uU/mL', 1, 1),
    ('MLC004D', '2085-9', 'HDL', 'HDL Cholesterol', 'Kolesterol HDL', 1, 'mg/dL', 1, 1),
    ('MLC004E', '13457-7', 'LDL', 'LDL Cholesterol', 'Kolesterol LDL', 1, 'mg/dL', 1, 1),
    ('MLC004F', '2571-8', 'TRIG', 'Triglyceride', 'Trigliserida', 1, 'mg/dL', 1, 1),
    ('MLC0050', '43396-1', 'NHDL', 'Non-HDL Cholesterol', 'Kolesterol Non-HDL', 1, 'mg/dL', 1, 1),
    ('MLC0051', '1869-7', 'APO_A1', 'Apolipoprotein A1', 'Apolipoprotein A1', 1, 'mg/dL', 1, 1),
    ('MLC0052', '1884-6', 'APO_B', 'Apolipoprotein B', 'Apolipoprotein B', 1, 'mg/dL', 1, 1),
    ('MLC0053', NULL, 'LDL_HDL_R', 'LDL HDL Ratio', 'Rasio LDL/HDL', 1, 'ratio', 1, 1),
    ('MLC0054', '2951-2', 'NA', 'Sodium', 'Natrium', 1, 'mmol/L', 1, 1),
    ('MLC0055', '2823-3', 'K', 'Potassium', 'Kalium', 1, 'mmol/L', 1, 1),
    ('MLC0056', '2075-0', 'CL', 'Chloride', 'Klorida', 1, 'mmol/L', 1, 1),
    ('MLC0057', '1963-8', 'HCO3', 'Bicarbonate', 'Bikarbonat', 1, 'mmol/L', 1, 1),
    ('MLC0058', '33037-3', 'ANGAP', 'Anion Gap', 'Anion Gap', 1, 'mmol/L', 1, 1),
    ('MLC0059', '2692-2', 'OSM', 'Osmolality Serum', 'Osmolalitas Serum', 1, 'mOsm/kg', 1, 1),
    ('MLC005A', '2524-4', 'LAC', 'Lactate', 'Laktat', 1, 'mmol/L', 1, 1),
    ('MLC005B', '1994-3', 'CA_ION', 'Ionized Calcium', 'Kalsium Terionisasi', 1, 'mmol/L', 1, 1),
    ('MLC005C', NULL, 'ANION_GAP_K', 'Anion Gap with Potassium', 'Anion Gap K', 1, 'mmol/L', 1, 1),
    ('MLC005D', '2744-1', 'PH_BLD', 'Blood pH', 'pH Darah', 1, '', 1, 1),
    ('MLC005E', '2028-9', 'CO2', 'Carbon Dioxide Total', 'CO2 Total', 1, 'mmol/L', 1, 1),
    ('MLC005F', '5902-2', 'PT', 'Prothrombin Time', 'Waktu Protrombin', 1, 'sec', 1, 1),
    ('MLC0060', '6301-6', 'INR', 'International Normalized Ratio', 'INR', 1, 'ratio', 1, 1),
    ('MLC0061', '14979-9', 'APTT', 'Activated Partial Thromboplastin Time', 'APTT', 1, 'sec', 1, 1),
    ('MLC0062', '3255-7', 'FIB', 'Fibrinogen', 'Fibrinogen', 1, 'mg/dL', 1, 1),
    ('MLC0063', '48065-7', 'DDIMER', 'D-Dimer', 'D-Dimer', 1, 'ng/mL', 1, 1),
    ('MLC0064', '3243-3', 'TT', 'Thrombin Time', 'Waktu Trombin', 1, 'sec', 1, 1),
    ('MLC0065', NULL, 'FDP', 'Fibrin Degradation Products', 'FDP', 1, 'ug/mL', 1, 1),
    ('MLC0066', NULL, 'PT_PC', 'Prothrombin Activity Percent', 'Aktivitas Protrombin %', 1, '%', 1, 1),
    ('MLC0067', NULL, 'APCR', 'Activated Protein C Resistance', 'Resistensi Protein C Aktif', 3, '', 1, 1),
    ('MLC0068', NULL, 'FIB_CLAU', 'Fibrinogen Clauss', 'Fibrinogen Clauss', 1, 'mg/dL', 1, 1),
    ('MLC0069', '5196-1', 'HBSAG', 'Hepatitis B Surface Antigen', 'HBsAg', 3, '', 1, 1),
    ('MLC006A', '16935-9', 'ANTI_HBS', 'Hepatitis B Surface Antibody', 'Anti HBs', 3, '', 1, 1),
    ('MLC006B', '16933-4', 'ANTI_HBC', 'Hepatitis B Core Antibody', 'Anti HBc', 3, '', 1, 1),
    ('MLC006C', '24113-3', 'ANTI_HBC_IGM', 'Hepatitis B Core Antibody IgM', 'Anti HBc IgM', 3, '', 1, 1),
    ('MLC006D', '5195-3', 'HBEAG', 'Hepatitis B e Antigen', 'HBeAg', 3, '', 1, 1),
    ('MLC006E', '16934-2', 'ANTI_HBE', 'Hepatitis B e Antibody', 'Anti HBe', 3, '', 1, 1),
    ('MLC006F', '16128-1', 'ANTI_HCV', 'Hepatitis C Antibody', 'Anti HCV', 3, '', 1, 1),
    ('MLC0070', '68961-2', 'ANTI_HIV', 'HIV Antibody', 'Anti HIV', 3, '', 1, 1),
    ('MLC0071', '56888-1', 'HIV_COMBO', 'HIV Antigen Antibody', 'HIV Ag/Ab', 3, '', 1, 1),
    ('MLC0072', '5292-8', 'RPR', 'Rapid Plasma Reagin', 'RPR Sifilis', 3, '', 1, 1),
    ('MLC0073', '5291-0', 'VDRL', 'VDRL', 'VDRL', 3, '', 1, 1),
    ('MLC0074', '5393-4', 'TPHA', 'Treponema Pallidum Hemagglutination', 'TPHA', 3, '', 1, 1),
    ('MLC0075', '91064-6', 'DENGUE_NS1', 'Dengue NS1 Antigen', 'Dengue NS1', 3, '', 1, 1),
    ('MLC0076', '23958-2', 'DENGUE_IGM', 'Dengue IgM', 'Dengue IgM', 3, '', 1, 1),
    ('MLC0077', '23958-2', 'DENGUE_IGG', 'Dengue IgG', 'Dengue IgG', 3, '', 1, 1),
    ('MLC0078', NULL, 'TYPHIDOT_IGM', 'Typhoid IgM Rapid', 'Typhidot IgM', 3, '', 1, 1),
    ('MLC0079', NULL, 'TYPHIDOT_IGG', 'Typhoid IgG Rapid', 'Typhidot IgG', 3, '', 1, 1),
    ('MLC007A', NULL, 'WIDAL_O', 'Widal O Agglutinin', 'Widal O', 3, '', 1, 1),
    ('MLC007B', NULL, 'WIDAL_H', 'Widal H Agglutinin', 'Widal H', 3, '', 1, 1),
    ('MLC007C', '11572-5', 'RF', 'Rheumatoid Factor', 'Faktor Rheumatoid', 3, '', 1, 1),
    ('MLC007D', '5370-2', 'ASO', 'Antistreptolysin O', 'ASO', 3, '', 1, 1),
    ('MLC007E', '19113-0', 'IGE_TOTAL', 'Total IgE', 'IgE Total', 1, 'IU/mL', 1, 1),
    ('MLC007F', '2465-3', 'IGG', 'Immunoglobulin G', 'IgG', 1, 'mg/dL', 1, 1),
    ('MLC0080', '2472-9', 'IGM', 'Immunoglobulin M', 'IgM', 1, 'mg/dL', 1, 1),
    ('MLC0081', '2458-8', 'IGA', 'Immunoglobulin A', 'IgA', 1, 'mg/dL', 1, 1),
    ('MLC0082', '5047-6', 'ANA_SCR', 'Antinuclear Antibody Screen', 'ANA Skrining', 3, '', 1, 1),
    ('MLC0083', '5176-3', 'HPYLORI_IGG', 'Helicobacter pylori IgG', 'Anti H. pylori IgG', 3, '', 1, 1),
    ('MLC0084', '22496-4', 'TOXO_IGM', 'Toxoplasma IgM', 'Toxoplasma IgM', 3, '', 1, 1),
    ('MLC0085', '5334-8', 'RUBELLA_IGG', 'Rubella IgG', 'Rubella IgG', 3, '', 1, 1),
    ('MLC0086', '22244-8', 'CMV_IGM', 'Cytomegalovirus IgM', 'CMV IgM', 3, '', 1, 1),
    ('MLC0087', NULL, 'MALARIA_RDT', 'Malaria Rapid Test', 'Malaria RDT', 3, '', 1, 1),
    ('MLC0088', NULL, 'CRP_QUAL', 'C-Reactive Protein Qualitative', 'CRP Kualitatif', 3, '', 1, 1),
    ('MLC0089', '94500-6', 'COVID_AG', 'SARS-CoV-2 Antigen Rapid', 'Antigen COVID-19', 3, '', 1, 1),
    ('MLC008A', NULL, 'COVID_IGG', 'SARS-CoV-2 IgG Antibody', 'IgG COVID-19', 3, '', 1, 1),
    ('MLC008B', NULL, 'COVID_IGM', 'SARS-CoV-2 IgM Antibody', 'IgM COVID-19', 3, '', 1, 1),
    ('MLC008C', '32018-4', 'HAV_IGM', 'Hepatitis A IgM', 'Anti HAV IgM', 3, '', 1, 1),
    ('MLC008D', NULL, 'HAV_TOTAL', 'Hepatitis A Antibody Total', 'Anti HAV Total', 3, '', 1, 1),
    ('MLC008E', '2888-6', 'URINE_PROT', 'Urine Protein', 'Protein Urin', 3, '', 1, 1),
    ('MLC008F', '25428-4', 'URINE_GLU', 'Urine Glucose', 'Glukosa Urin', 3, '', 1, 1),
    ('MLC0090', '2514-3', 'URINE_KET', 'Urine Ketone', 'Keton Urin', 3, '', 1, 1),
    ('MLC0091', '5794-3', 'URINE_BLD', 'Urine Blood', 'Darah Urin', 3, '', 1, 1),
    ('MLC0092', '5802-4', 'URINE_NIT', 'Urine Nitrite', 'Nitrit Urin', 3, '', 1, 1),
    ('MLC0093', '5799-2', 'URINE_LEU', 'Urine Leukocyte Esterase', 'Esterase Leukosit Urin', 3, '', 1, 1),
    ('MLC0094', '2965-2', 'URINE_SG', 'Urine Specific Gravity', 'Berat Jenis Urin', 1, '', 1, 1),
    ('MLC0095', '32727-9', 'URINE_UBG', 'Urine Urobilinogen', 'Urobilinogen Urin', 3, '', 1, 1),
    ('MLC0096', '1977-8', 'URINE_BILI', 'Urine Bilirubin', 'Bilirubin Urin', 3, '', 1, 1),
    ('MLC0097', '87827-2', 'URINE_CAST', 'Urine Casts', 'Silinder Urin', 2, '', 1, 1),
    ('MLC0098', NULL, 'URINE_CRYS', 'Urine Crystals', 'Kristal Urin', 2, '', 1, 1),
    ('MLC0099', '13945-1', 'URINE_RBC', 'Urine Red Blood Cell', 'Eritrosit Urin', 2, '', 1, 1),
    ('MLC009A', '13946-9', 'URINE_WBC', 'Urine White Blood Cell', 'Leukosit Urin', 2, '', 1, 1),
    ('MLC009B', NULL, 'URINE_EPI', 'Urine Epithelial Cell', 'Sel Epitel Urin', 2, '', 1, 1),
    ('MLC009C', NULL, 'URINE_BACT', 'Urine Bacteria', 'Bakteri Urin', 2, '', 1, 1),
    ('MLC009D', NULL, 'URINE_COLOR', 'Urine Color', 'Warna Urin', 2, '', 1, 1),
    ('MLC009E', NULL, 'BLOOD_CULT_GR', 'Blood Culture Growth', 'Hasil Kultur Darah', 2, '', 1, 1),
    ('MLC009F', NULL, 'URINE_CULT_GR', 'Urine Culture Growth', 'Hasil Kultur Urin', 2, '', 1, 1),
    ('MLC00A0', NULL, 'STOOL_CULT_GR', 'Stool Culture Growth', 'Hasil Kultur Feses', 2, '', 1, 1),
    ('MLC00A1', NULL, 'SPUTUM_CULT_GR', 'Sputum Culture Growth', 'Hasil Kultur Sputum', 2, '', 1, 1),
    ('MLC00A2', NULL, 'GRAM_STN', 'Gram Stain Result', 'Pewarnaan Gram', 2, '', 1, 1),
    ('MLC00A3', NULL, 'AFB_STN', 'Acid Fast Bacilli Stain', 'BTA', 2, '', 1, 1),
    ('MLC00A4', NULL, 'KOH_PREP', 'KOH Preparation', 'Preparat KOH', 2, '', 1, 1),
    ('MLC00A5', NULL, 'INK_STN', 'India Ink Stain', 'Tinta India', 2, '', 1, 1),
    ('MLC00A6', NULL, 'STOOL_PARA', 'Stool Parasite Exam', 'Parasit Feses', 2, '', 1, 1),
    ('MLC00A7', NULL, 'CANDIDA_GRAM', 'Candida on Gram Stain', 'Candida Gram', 2, '', 1, 1),
    ('MLC00A8', NULL, 'CULT_SENS', 'Culture Sensitivity Summary', 'Kepekaan Antibiotik', 2, '', 1, 1),
    ('MLC00A9', NULL, 'URINE_CULT_COL', 'Urine Culture Colony Count', 'Hitung Koloni Urin', 2, '', 1, 1),
    -- Standard RS Enrichment (MLC00AA .. MLC00D2)
    ('MLC00AA', '2501-5', 'UIBC', 'Unsaturated Iron Binding Capacity', 'UIBC', 1, 'ug/dL', 0, 1),
    ('MLC00AB', NULL, 'LE_CELL', 'LE Cell', 'Sel LE', 2, '', 0, 1),
    ('MLC00AC', NULL, 'MICROFILARIA', 'Microfilaria', 'Mikrofilaria', 2, '', 0, 1),
    ('MLC00AD', NULL, 'PLASMA_SG', 'Plasma Specific Gravity', 'Berat Jenis Plasma', 1, '', 0, 1),
    ('MLC00AE', NULL, 'GDT_RBC', 'Peripheral Blood Smear - RBC Morphology', 'GDT Morfologi Eritrosit', 2, '', 0, 1),
    ('MLC00AF', NULL, 'GDT_WBC', 'Peripheral Blood Smear - WBC Morphology', 'GDT Morfologi Leukosit', 2, '', 0, 1),
    ('MLC00B0', NULL, 'GDT_PLT', 'Peripheral Blood Smear - Platelet Morphology', 'GDT Morfologi Trombosit', 2, '', 0, 1),
    ('MLC00B1', NULL, 'GDT_IMPRESSION', 'Peripheral Blood Smear - Impression', 'GDT Kesan', 4, '', 0, 1),
    ('MLC00B2', NULL, 'GDT_DD', 'Peripheral Blood Smear - Differential Diagnosis', 'GDT Diagnosis Banding', 4, '', 0, 1),
    ('MLC00B3', NULL, 'GDT_ADVICE', 'Peripheral Blood Smear - Suggestion', 'GDT Saran', 4, '', 0, 1),
    ('MLC00B4', NULL, 'DENGUE_IGG_IGM', 'Dengue IgG & IgM Combo', 'Dengue IgG & IgM Combo', 3, '', 0, 1),
    ('MLC00B5', NULL, 'WIDAL_AO', 'Widal S. Paratyphi A-O', 'Widal Paratyphi A-O', 3, '', 0, 1),
    ('MLC00B6', NULL, 'WIDAL_AH', 'Widal S. Paratyphi A-H', 'Widal Paratyphi A-H', 3, '', 0, 1),
    ('MLC00B7', NULL, 'WIDAL_BO', 'Widal S. Paratyphi B-O', 'Widal Paratyphi B-O', 3, '', 0, 1),
    ('MLC00B8', NULL, 'WIDAL_BH', 'Widal S. Paratyphi B-H', 'Widal Paratyphi B-H', 3, '', 0, 1),
    ('MLC00B9', NULL, 'WIDAL_CO', 'Widal S. Paratyphi C-O', 'Widal Paratyphi C-O', 3, '', 0, 1),
    ('MLC00BA', NULL, 'WIDAL_CH', 'Widal S. Paratyphi C-H', 'Widal Paratyphi C-H', 3, '', 0, 1),
    ('MLC00BB', NULL, 'STOOL_COLOR', 'Stool Color', 'Warna Feses', 2, '', 0, 1),
    ('MLC00BC', NULL, 'STOOL_CONSIST', 'Stool Consistency', 'Konsistensi Feses', 2, '', 0, 1),
    ('MLC00BD', NULL, 'STOOL_MUCUS', 'Stool Mucus', 'Lendir Feses', 2, '', 0, 1),
    ('MLC00BE', NULL, 'STOOL_BLOOD', 'Stool Blood (Macroscopic)', 'Darah Feses', 2, '', 0, 1),
    ('MLC00BF', NULL, 'STOOL_BENZIDIN', 'Stool Occult Blood (Benzidine/Hematest)', 'Darah Samar / Hematest Feses', 3, '', 0, 1),
    ('MLC00C0', NULL, 'STOOL_WBC', 'Stool Leukocyte', 'Leukosit Feses', 2, '/LPB', 0, 1),
    ('MLC00C1', NULL, 'STOOL_RBC', 'Stool Erythrocyte', 'Eritrosit Feses', 2, '/LPB', 0, 1),
    ('MLC00C2', NULL, 'STOOL_EPI', 'Stool Epithelial Cell', 'Epitel Feses', 2, '/LPB', 0, 1),
    ('MLC00C3', NULL, 'STOOL_FAT', 'Stool Fat', 'Lemak Feses', 2, '', 0, 1),
    ('MLC00C4', NULL, 'STOOL_STARCH', 'Stool Starch (Amilum)', 'Amilum Feses', 2, '', 0, 1),
    ('MLC00C5', NULL, 'ANTI_TB_RAPID', 'Anti TB Rapid', 'Anti TB Rapid', 3, '', 0, 1),
    ('MLC00C6', NULL, 'URINE_PROT_ESBACH', 'Urine Protein Quantitative (Esbach)', 'Protein Urin Kuantitatif (Esbach)', 1, 'g/24h', 0, 1),
    ('MLC00C7', NULL, 'SEKRET_DIFTERI', 'Diphtheria Secretion Smear', 'Sekret Difteri', 2, '', 0, 1),
    ('MLC00C8', NULL, 'SEKRET_UMUM', 'General Secretion Exam', 'Sekret Umum', 2, '', 0, 1),
    ('MLC00C9', NULL, 'CSF_ANALYSIS', 'Cerebrospinal Fluid Analysis', 'Analisa LCS', 2, '', 0, 1),
    ('MLC00CA', NULL, 'SEMEN_ANALYSIS', 'Semen Analysis Summary', 'Sperma Analisa', 2, '', 0, 1),
    ('MLC00CB', '2039-6', 'CEA', 'Carcinoembryonic Antigen', 'CEA', 1, 'ng/mL', 0, 1),
    ('MLC00CC', '1834-1', 'AFP', 'Alpha Fetoprotein', 'AFP', 1, 'ng/mL', 0, 1),
    ('MLC00CD', NULL, 'PAP_SMEAR', 'Pap Smear Cytology', 'Sitologi Pap Smear', 4, '', 0, 1),
    ('MLC00CE', NULL, 'PLEURA_CYTOL', 'Pleural Fluid Cytology', 'Sitologi Cairan Pleura', 4, '', 0, 1),
    ('MLC00CF', NULL, 'BIOPSY_HISTO', 'Biopsy Histopathology', 'Histopatologi Biopsi', 4, '', 0, 1),
    ('MLC00D0', '4538-5', 'ESR_2H', 'Erythrocyte Sedimentation Rate 2h', 'Laju Endap Darah 2 Jam', 1, 'mm/jam', 0, 1),
    ('MLC00D1', '5767-9', 'URINE_CLARITY', 'Urine Clarity', 'Kejernihan Urin', 2, '', 0, 1),
    ('MLC00D2', '3167-4', 'URINE_VOLUME', 'Urine Volume', 'Volume Urin', 1, 'mL', 0, 1),
    -- Client-Specific Clinical Enrichment (MLC00D3 .. MLC0113)
    ('MLC00D3', '3173-2', 'CT', 'Clotting Time', 'Masa Pembekuan (CT)', 1, 'menit', 0, 1),
    ('MLC00D4', '3174-0', 'BT', 'Bleeding Time', 'Masa Perdarahan (BT)', 1, 'menit', 0, 1),
    ('MLC00D5', '2118-8', 'URINE_HCG', 'Urine Pregnancy Test (PP Test)', 'Tes Kehamilan (PP Test)', 3, '', 0, 1),
    ('MLC00D6', NULL, 'STOOL_CRYSTAL', 'Stool Crystals', 'Kristal Feses', 2, '', 0, 1),
    ('MLC00D7', NULL, 'STOOL_MUSCLE_FIB', 'Stool Muscle Fibers', 'Serat Otot Feses', 2, '', 0, 1),
    ('MLC00D8', NULL, 'STOOL_PLANT_FIB', 'Stool Plant Fibers', 'Serat Tumbuhan Feses', 2, '', 0, 1),
    ('MLC00D9', NULL, 'STOOL_BACT', 'Stool Bacteria', 'Bakteri Feses', 2, '', 0, 1),
    ('MLC00DA', NULL, 'STOOL_OTHER', 'Stool Other Findings', 'Lain-Lain Feses', 2, '', 0, 1),
    ('MLC00DB', NULL, 'URINE_YEAST', 'Urine Yeast', 'Ragi Urin', 2, '', 0, 1),
    ('MLC00DC', '1558-6', 'GLU_FASTING', 'Fasting Glucose', 'Glukosa Puasa', 1, 'mg/dL', 0, 1),
    ('MLC00DD', '1521-4', 'GLU_2HPP', '2-Hour Postprandial Glucose', 'Glukosa PP 2 Jam', 1, 'mg/dL', 0, 1),
    -- Semen Analysis (ANSxx)
    ('MLC00DE', NULL, 'SEMEN_ABSTINENCE', 'Semen Abstinence Days', 'Abstinensia (Hari)', 1, 'hari', 0, 1),
    ('MLC00DF', NULL, 'SEMEN_COLLECTION', 'Semen Collection Method', 'Cara Pengeluaran Sperma', 2, '', 0, 1),
    ('MLC00E0', '10620-3', 'SEMEN_COLOR', 'Semen Color', 'Warna Sperma', 2, '', 0, 1),
    ('MLC00E1', '10622-9', 'SEMEN_LIQUEFACTION', 'Semen Liquefaction Time', 'Likuifaksi Sperma', 1, 'menit', 0, 1),
    ('MLC00E2', '10623-7', 'SEMEN_CONSISTENCY', 'Semen Consistency', 'Konsistensi Sperma', 2, '', 0, 1),
    ('MLC00E3', NULL, 'SEMEN_ODOR', 'Semen Odor', 'Bau Sperma', 2, '', 0, 1),
    ('MLC00E4', '3160-9', 'SEMEN_VOLUME', 'Semen Volume', 'Volume Sperma', 1, 'ml', 0, 1),
    ('MLC00E5', '2750-8', 'SEMEN_PH', 'Semen pH', 'pH Sperma', 1, '', 0, 1),
    ('MLC00E6', '9780-8', 'SEMEN_CONC', 'Sperm Concentration', 'Konsentrasi Sperma', 1, 'jt/ml', 0, 1),
    ('MLC00E7', NULL, 'SEMEN_MOT_A', 'Sperm Motility A (Rapid Linear)', 'Motilitas A (Linier Cepat)', 1, '%', 0, 1),
    ('MLC00E8', NULL, 'SEMEN_MOT_B', 'Sperm Motility B (Slow Linear)', 'Motilitas B (Linier Lambat)', 1, '%', 0, 1),
    ('MLC00E9', NULL, 'SEMEN_MOT_C', 'Sperm Motility C (Non-Progressive)', 'Motilitas C (Tidak Progresif)', 1, '%', 0, 1),
    ('MLC00EA', NULL, 'SEMEN_MOT_D', 'Sperm Motility D (Immotile)', 'Motilitas D (Tidak Motil)', 1, '%', 0, 1),
    ('MLC00EB', '10624-5', 'SEMEN_VIABILITY', 'Sperm Viability', 'Viabilitas (% Hidup)', 1, '%', 0, 1),
    ('MLC00EC', '10618-7', 'SEMEN_MORPH_NORM', 'Sperm Normal Morphology', 'Morfologi Normal Sperma', 1, '%', 0, 1),
    ('MLC00ED', NULL, 'SEMEN_MORPH_AB_K', 'Sperm Abnormal Morphology (Head)', 'Morfologi Abnormal Kepala', 1, '%', 0, 1),
    ('MLC00EE', NULL, 'SEMEN_MORPH_AB_L', 'Sperm Abnormal Morphology (Neck)', 'Morfologi Abnormal Leher', 1, '%', 0, 1),
    ('MLC00EF', NULL, 'SEMEN_MORPH_AB_E', 'Sperm Abnormal Morphology (Tail)', 'Morfologi Abnormal Ekor', 1, '%', 0, 1),
    ('MLC00F0', NULL, 'SEMEN_MORPH_AB_CYT', 'Sperm Abnormal Morphology (Cytoplasmic)', 'Morfologi Abnormal Sitoplasma', 1, '%', 0, 1),
    ('MLC00F1', NULL, 'SEMEN_ROUND_CELL', 'Semen Round Cells', 'Sel Bulat Sperma', 1, 'jt/ml', 0, 1),
    ('MLC00F2', NULL, 'SEMEN_WBC', 'Semen Leukocytes', 'Sel Leukosit Sperma', 1, 'jt/ml', 0, 1),
    ('MLC00F3', '15111-8', 'SEMEN_FRUCTOSE', 'Semen Fructose', 'Fruktosa Sperma', 1, 'umol/ejk', 0, 1),
    ('MLC00F4', '10619-5', 'SEMEN_AGGLUT', 'Sperm Agglutination', 'Aglutinasi Sperma', 2, '', 0, 1),
    -- Capacitation & Insemination (KPSxx)
    ('MLC00F5', NULL, 'KPS_PREV_RESULT', 'Previous Semen Analysis Result', 'Hasil Analisa Sperma Sebelumnya', 4, '', 0, 1),
    ('MLC00F6', NULL, 'KPS_CURR_RESULT', 'Current Semen Analysis Result', 'Hasil Analisa Sperma Sekarang', 4, '', 0, 1),
    ('MLC00F7', NULL, 'KPS_COLLECTION', 'Capacitation Semen Collection', 'Pengeluaran (Kapasitasi)', 2, '', 0, 1),
    ('MLC00F8', NULL, 'KPS_ABSTINENCE', 'Capacitation Abstinence', 'Abstinensia (Kapasitasi)', 2, '', 0, 1),
    ('MLC00F9', NULL, 'KPS_MEDIUM_USED', 'Capacitation Medium Used', 'Medium yang Dipakai', 2, '', 0, 1),
    ('MLC00FA', NULL, 'KPS_MED_RINSE', 'Medium A (Sperm Rinse)', 'Medium (A) Sperm Rinse', 2, '', 0, 1),
    ('MLC00FB', NULL, 'KPS_MED_GRAD', 'Medium B (Sperm Grad)', 'Medium (B) Sperm Grad', 2, '', 0, 1),
    ('MLC00FC', NULL, 'KPS_MED_C', 'Medium C', 'Medium (C)', 2, '', 0, 1),
    ('MLC00FD', NULL, 'KPS_METHOD_USED', 'Capacitation Method Used', 'Metode Kapasitasi yang Dipakai', 2, '', 0, 1),
    ('MLC00FE', NULL, 'KPS_METH_DENSITY', 'Method Density Layer', 'Metode Density Layer', 1, '%', 0, 1),
    ('MLC00FF', NULL, 'KPS_METH_SWIMUP', 'Method Swim-Up', 'Metode Swim-Up', 1, 'menit', 0, 1),
    ('MLC0100', NULL, 'KPS_METH_WASHING', 'Method Washing', 'Metode Washing', 1, 'menit', 0, 1),
    ('MLC0101', NULL, 'KPS_HARVEST_CONC', 'Harvest Sperm Concentration', 'Panen Konsentrasi', 1, 'juta/ml', 0, 1),
    ('MLC0102', NULL, 'KPS_HARVEST_A', 'Harvest Motility A', 'Panen Motilitas A', 1, '%', 0, 1),
    ('MLC0103', NULL, 'KPS_HARVEST_B', 'Harvest Motility B', 'Panen Motilitas B', 1, '%', 0, 1),
    ('MLC0104', NULL, 'KPS_HARVEST_C', 'Harvest Motility C', 'Panen Motilitas C', 1, '%', 0, 1),
    ('MLC0105', NULL, 'KPS_HARVEST_D', 'Harvest Motility D', 'Panen Motilitas D', 1, '%', 0, 1),
    ('MLC0106', NULL, 'KPS_FINAL_VOL', 'Capacitation Final Volume', 'Volume Akhir Kapasitasi', 1, 'ml', 0, 1),
    ('MLC0107', NULL, 'KPS_GOOD_MOTILITY', 'Total Motile Sperm (A+B)', 'Motilitas Baik (A+B)', 1, 'juta/ml', 0, 1),
    ('MLC0108', NULL, 'IUI_VOLUME', 'Insemination Volume', 'Volume Inseminasi', 1, 'ml', 0, 1),
    ('MLC0109', NULL, 'IUI_TIME', 'Insemination Time', 'Jam Inseminasi', 4, '', 0, 1),
    ('MLC010A', NULL, 'IUI_PERFORMER', 'Insemination Performed By', 'Inseminasi Dilakukan Oleh', 4, '', 0, 1);

    INSERT INTO BILRG_LabComponentMaster (
        ComponentId, LoincCode, ComponentCode, ComponentName, ComponentNameIndonesia,
        ResultType, DefaultUnit, IsSystem, IsActive,
        CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate
    )
    SELECT
        m.ComponentId, m.LoincCode, m.ComponentCode, m.ComponentName, m.ComponentNameIndonesia,
        m.ResultType, m.DefaultUnit, m.IsSystem, m.IsActive,
        @CrtUser, @Now, @CrtUser, @Now, '', '3000-01-01'
    FROM #MasterAnalytes m
    WHERE NOT EXISTS (SELECT 1 FROM BILRG_LabComponentMaster WHERE ComponentId = m.ComponentId);

    -- -----------------------------------------------------------------------------------------
    -- STEP 4: COMPONENT ALIAS RESOLUTION (#ComponentAlias & #ExcludedHeaders)
    -- -----------------------------------------------------------------------------------------
    IF OBJECT_ID('tempdb..#ExcludedHeaders') IS NOT NULL DROP TABLE #ExcludedHeaders;
    CREATE TABLE #ExcludedHeaders (LegacyCode VARCHAR(20) NOT NULL PRIMARY KEY);
    INSERT INTO #ExcludedHeaders (LegacyCode) VALUES
    ('FAE00'), ('ANS00'), ('ANS07'), ('ANS09'),
    ('KPS03'), ('KPS10'), ('KPS19'), ('KPS24'), ('KPS38');

    IF OBJECT_ID('tempdb..#ComponentAlias') IS NOT NULL DROP TABLE #ComponentAlias;
    CREATE TABLE #ComponentAlias (
        LegacyCode        VARCHAR(20) NOT NULL PRIMARY KEY,
        TargetComponentId VARCHAR(7)  NOT NULL
    );

    INSERT INTO #ComponentAlias (LegacyCode, TargetComponentId) VALUES
    -- Hematologi
    ('HET02', 'MLC000E'), ('HET03', 'MLC000F'), ('HET04', 'MLC0010'), ('HET05', 'MLC001C'),
    ('HET06', 'MLC0016'), ('HET07', 'MLC0015'), ('HET10', 'MLC0013'), ('HET11', 'MLC0014'),
    ('HET14', 'MLC0001'), ('HET15', 'MLC000D'), ('HET21', 'MLC0022'), ('HET23', 'MLC0003'),
    ('HET30', 'MLC0023'), ('HET31', 'MLC0012'), ('HET32', 'MLC0004'), ('HET33', 'MLC0002'),
    -- Koagulasi
    ('HES01', 'MLC00D4'), ('HES02', 'MLC00D3'),
    -- Kimia Klinik
    ('KIM04', 'MLC0027'), ('KIM05', 'MLC0028'), ('KIM06', 'MLC0029'),
    ('KIM08', 'MLC00DC'), ('KIM11', 'MLC0005'), ('KIM12', 'MLC00DD'),
    ('KIM15', 'MLC000A'), ('KIM16', 'MLC004D'), ('KIM17', 'MLC004E'),
    ('KIM18', 'MLC004F'), ('KIM21', 'MLC0033'),
    -- Imunologi & Serologi
    ('IMU02', 'MLC0070'), ('IMU16', 'MLC0069'), ('IMU25', 'MLC0089'),
    ('SER01', 'MLC007A'), ('SER02', 'MLC00B5'), ('SER03', 'MLC00B7'), ('SER04', 'MLC00B9'),
    ('SER05', 'MLC007B'), ('SER06', 'MLC00B6'), ('SER07', 'MLC00B8'), ('SER08', 'MLC00BA'),
    ('SER12', 'MLC0074'),
    -- Urinalisis
    ('URI01', 'MLC009D'), ('URI02', 'MLC00D1'), ('URI03', 'MLC0094'), ('URI04', 'MLC000B'),
    ('URI05', 'MLC008E'), ('URI06', 'MLC008F'), ('URI07', 'MLC0090'), ('URI08', 'MLC0096'),
    ('URI09', 'MLC0095'), ('URI10', 'MLC0093'), ('URI11', 'MLC0092'), ('URI12', 'MLC0091'),
    ('URI13', 'MLC009A'), ('URI14', 'MLC0099'), ('URI15', 'MLC009B'), ('URI16', 'MLC0097'),
    ('URI17', 'MLC0098'), ('URI18', 'MLC009C'), ('URI19', 'MLC00DB'), ('URI20', 'MLC00D5'),
    -- Feses
    ('FAE01', 'MLC00BB'), ('FAE02', 'MLC00BC'), ('FAE03', 'MLC00D6'), ('FAE04', 'MLC00A6'),
    ('FAE05', 'MLC00C0'), ('FAE06', 'MLC00C1'), ('FAE07', 'MLC00D7'), ('FAE08', 'MLC00D8'),
    ('FAE09', 'MLC00C3'), ('FAE10', 'MLC00D9'), ('FAE11', 'MLC00DA'), ('FAE12', 'MLC00BF'),
    -- Analisa Sperma (ANSxx)
    ('ANS01', 'MLC00E0'), ('ANS02', 'MLC00E1'), ('ANS03', 'MLC00E2'), ('ANS04', 'MLC00E3'),
    ('ANS05', 'MLC00E4'), ('ANS06', 'MLC00E5'), ('ANS08', 'MLC00E6'), ('ANS10', 'MLC00E7'),
    ('ANS11', 'MLC00E8'), ('ANS12', 'MLC00E9'), ('ANS13', 'MLC00EA'), ('ANS14', 'MLC00EB'),
    ('ANS15', 'MLC00EC'), ('ANS16', 'MLC00ED'), ('ANS17', 'MLC00F1'), ('ANS18', 'MLC00F2'),
    ('ANS19', 'MLC00F3'), ('ANS20', 'MLC00F4'), ('ANS22', 'MLC00EE'), ('ANS23', 'MLC00EF'),
    ('ANS24', 'MLC00F0'), ('ANS29', 'MLC00DE'), ('ANS30', 'MLC00DF'),
    -- Kapasitas Sperma & Inseminasi (KPSxx)
    ('KPS00', 'MLC00F7'), ('KPS01', 'MLC00F5'), ('KPS02', 'MLC00F6'), ('KPS04', 'MLC00E0'),
    ('KPS05', 'MLC00E3'), ('KPS06', 'MLC00E1'), ('KPS07', 'MLC00E2'), ('KPS08', 'MLC00E5'),
    ('KPS09', 'MLC00E4'), ('KPS11', 'MLC00E6'), ('KPS12', 'MLC00E7'), ('KPS13', 'MLC00E8'),
    ('KPS14', 'MLC00E9'), ('KPS15', 'MLC00EA'), ('KPS16', 'MLC00F2'), ('KPS17', 'MLC00F1'),
    ('KPS18', 'MLC00EC'), ('KPS20', 'MLC0108'), ('KPS21', 'MLC0109'), ('KPS22', 'MLC010A'),
    ('KPS23', 'MLC00F8'), ('KPS25', 'MLC00F9'), ('KPS26', 'MLC00FA'), ('KPS27', 'MLC00FB'),
    ('KPS28', 'MLC00FC'), ('KPS29', 'MLC00FD'), ('KPS30', 'MLC00FE'), ('KPS31', 'MLC00FF'),
    ('KPS32', 'MLC0100'), ('KPS33', 'MLC0101'), ('KPS34', 'MLC0102'), ('KPS35', 'MLC0103'),
    ('KPS36', 'MLC0104'), ('KPS37', 'MLC0105'), ('KPS39', 'MLC0106'), ('KPS40', 'MLC0107');

    -- -----------------------------------------------------------------------------------------
    -- STEP 5: RESOLVE COMPONENTS & GENERATE BILRG_LabTestDefinition & BILRG_LabTestComponent
    -- -----------------------------------------------------------------------------------------
    IF OBJECT_ID('tempdb..#ResolvedComponents') IS NOT NULL DROP TABLE #ResolvedComponents;
    SELECT
        t.fs_kd_tarif AS TarifId,
        t.fs_nm_tarif AS TarifName,
        t6.fn_no_urut AS LegacySeq,
        t6.fs_kd_jenis_pemeriksaan AS LegacyCode,
        jp.fs_nm_jenis_pemeriksaan AS LegacyName,
        ca.TargetComponentId AS ResolvedComponentId
    INTO #ResolvedComponents
    FROM TA_TARIF t
    JOIN TA_TARIF6 t6 ON t.fs_kd_tarif = t6.fs_kd_tarif
    JOIN TA_JENIS_PEMERIKSAAN jp ON t6.fs_kd_jenis_pemeriksaan = jp.fs_kd_jenis_pemeriksaan
    LEFT JOIN #ComponentAlias ca ON t6.fs_kd_jenis_pemeriksaan = ca.LegacyCode
    WHERE t.fs_kd_tarif LIKE 'LAB%'
      AND NOT EXISTS (SELECT 1 FROM #ExcludedHeaders eh WHERE eh.LegacyCode = t6.fs_kd_jenis_pemeriksaan);

    IF OBJECT_ID('tempdb..#CandidateDefinitions') IS NOT NULL DROP TABLE #CandidateDefinitions;
    SELECT
        t.fs_kd_tarif AS TarifId,
        LTRIM(RTRIM(t.fs_nm_tarif)) AS TarifName,
        ISNULL(COUNT(rc.LegacyCode), 0) AS TotalComponents,
        ISNULL(SUM(CASE WHEN rc.ResolvedComponentId IS NOT NULL THEN 1 ELSE 0 END), 0) AS MappedComponents,
        CASE
            WHEN COUNT(rc.LegacyCode) > 0 AND COUNT(rc.LegacyCode) = SUM(CASE WHEN rc.ResolvedComponentId IS NOT NULL THEN 1 ELSE 0 END)
            THEN CAST(1 AS BIT)
            ELSE CAST(0 AS BIT)
        END AS IsActive,
        CASE
            WHEN t.fs_kd_tarif IN ('LAB0000005', 'LAB0000008') THEN 'Urine'
            WHEN t.fs_kd_tarif IN ('LAB0000007') THEN 'Feces'
            WHEN t.fs_kd_tarif IN ('LAB0000018') THEN 'Swab'
            WHEN t.fs_kd_tarif IN ('LAB0000016', 'LAB0000017', 'LAB0000019', 'LAB0000023') THEN 'Sperma'
            ELSE 'Darah'
        END AS SpecimenType,
        CASE
            WHEN t.fs_kd_tarif IN ('LAB0000001', 'LAB0000011', 'LAB0000024') THEN 1 -- EDTA
            WHEN t.fs_kd_tarif IN ('LAB0000004', 'LAB0000006', 'LAB0000009', 'LAB0000010', 'LAB0000012', 'LAB0000013', 'LAB0000014', 'LAB0000015', 'LAB0000020', 'LAB0000022') THEN 2 -- Serum
            ELSE 0 -- None/Pot
        END AS VacutainerType,
        1 AS ServiceType, -- Clinical Pathology
        CASE
            WHEN t.fs_kd_tarif IN ('LAB0000001', 'LAB0000002', 'LAB0000003', 'LAB0000011', 'LAB0000024') THEN 'DISC-HEM'
            WHEN t.fs_kd_tarif IN ('LAB0000004', 'LAB0000006', 'LAB0000009', 'LAB0000010', 'LAB0000018') THEN 'DISC-IMM'
            WHEN t.fs_kd_tarif IN ('LAB0000005', 'LAB0000007', 'LAB0000008') THEN 'DISC-URI'
            WHEN t.fs_kd_tarif IN ('LAB0000016', 'LAB0000017', 'LAB0000019', 'LAB0000023') THEN 'DISC-PAS'
            ELSE 'DISC-KIM'
        END AS DisciplineId,
        CASE
            WHEN t.fs_kd_tarif IN ('LAB0000001', 'LAB0000011', 'LAB0000024') THEN 'GRP-HEM'
            WHEN t.fs_kd_tarif IN ('LAB0000002', 'LAB0000003') THEN 'GRP-KOA'
            WHEN t.fs_kd_tarif IN ('LAB0000004', 'LAB0000006', 'LAB0000009', 'LAB0000010', 'LAB0000018') THEN 'GRP-IMM'
            WHEN t.fs_kd_tarif IN ('LAB0000005', 'LAB0000008') THEN 'GRP-URI'
            WHEN t.fs_kd_tarif IN ('LAB0000007') THEN 'GRP-FCS'
            WHEN t.fs_kd_tarif IN ('LAB0000020') THEN 'GRP-LIP'
            WHEN t.fs_kd_tarif IN ('LAB0000016', 'LAB0000017', 'LAB0000019', 'LAB0000023') THEN 'GRP-LL'
            ELSE 'GRP-KIM'
        END AS TestGroupId,
        CAST(NULL AS VARCHAR(7)) AS FinalLtdId
    INTO #CandidateDefinitions
    FROM TA_TARIF t
    LEFT JOIN #ResolvedComponents rc ON t.fs_kd_tarif = rc.TarifId
    WHERE t.fs_kd_tarif LIKE 'LAB%'
    GROUP BY t.fs_kd_tarif, t.fs_nm_tarif;

    -- Assign sequential LTDxxxx (reuse existing if present)
    DECLARE @MaxSuffix INT = ISNULL((
        SELECT MAX(CONVERT(INT, CONVERT(VARBINARY(2), SUBSTRING(TestDefinitionId, 4, 4), 2)))
        FROM BILRG_LabTestDefinition
        WHERE TestDefinitionId LIKE 'LTD[0-9A-F][0-9A-F][0-9A-F][0-9A-F]'
    ), 0);

    ;WITH Numbered AS (
        SELECT
            cd.TarifId,
            existing.TestDefinitionId AS ExistingId,
            ROW_NUMBER() OVER (ORDER BY cd.TarifId) AS Rn
        FROM #CandidateDefinitions cd
        LEFT JOIN BILRG_LabTestDefinition existing ON cd.TarifId = existing.TarifId
    )
    UPDATE cd
    SET FinalLtdId = COALESCE(n.ExistingId, 'LTD' + RIGHT('0000' + CONVERT(VARCHAR(4), CONVERT(VARBINARY(2), @MaxSuffix + n.Rn), 2), 4))
    FROM #CandidateDefinitions cd
    JOIN Numbered n ON cd.TarifId = n.TarifId;

    -- Upsert BILRG_LabTestDefinition
    UPDATE def
    SET
        def.TarifCode      = cd.TarifId,
        def.TarifName      = cd.TarifName,
        def.LabTestCode    = cd.TarifId,
        def.LabTestName    = cd.TarifName,
        def.SpecimenType   = cd.SpecimenType,
        def.VacutainerType = cd.VacutainerType,
        def.IsActive       = cd.IsActive,
        def.ServiceType    = cd.ServiceType,
        def.DisciplineId   = cd.DisciplineId,
        def.TestGroupId    = cd.TestGroupId,
        def.UpdUser        = @CrtUser,
        def.UpdDate        = @Now
    FROM BILRG_LabTestDefinition def
    JOIN #CandidateDefinitions cd ON def.TestDefinitionId = cd.FinalLtdId;

    INSERT INTO BILRG_LabTestDefinition (
        TestDefinitionId, TarifId, TarifCode, TarifName, LabTestCode, LabTestName,
        SpecimenType, VacutainerType, IsActive, ServiceType, DisciplineId, TestGroupId,
        CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate
    )
    SELECT
        cd.FinalLtdId, cd.TarifId, cd.TarifId, cd.TarifName, cd.TarifId, cd.TarifName,
        cd.SpecimenType, cd.VacutainerType, cd.IsActive, cd.ServiceType, cd.DisciplineId, cd.TestGroupId,
        @CrtUser, @Now, @CrtUser, @Now, '', '3000-01-01'
    FROM #CandidateDefinitions cd
    WHERE NOT EXISTS (SELECT 1 FROM BILRG_LabTestDefinition WHERE TestDefinitionId = cd.FinalLtdId);

    -- Upsert BILRG_LabTestComponent
    DELETE tc
    FROM BILRG_LabTestComponent tc
    JOIN #CandidateDefinitions cd ON tc.TestDefinitionId = cd.FinalLtdId;

    INSERT INTO BILRG_LabTestComponent (
        TestDefinitionId, SequenceNo, ComponentId, ReferenceRangeOverride, RequiredFlagging, IsMandatory
    )
    SELECT
        cd.FinalLtdId,
        ROW_NUMBER() OVER (PARTITION BY cd.FinalLtdId ORDER BY rc.LegacySeq, rc.LegacyCode) AS SequenceNo,
        rc.ResolvedComponentId,
        '',
        0,
        1
    FROM #ResolvedComponents rc
    JOIN #CandidateDefinitions cd ON rc.TarifId = cd.TarifId
    WHERE rc.ResolvedComponentId IS NOT NULL;

    -- -----------------------------------------------------------------------------------------
    -- STEP 6: SYNC REFERENCE RANGE (#StdRef)
    -- -----------------------------------------------------------------------------------------
    IF OBJECT_ID('tempdb..#StdRef') IS NOT NULL DROP TABLE #StdRef;
    CREATE TABLE #StdRef (
        ComponentCode VARCHAR(30)  NOT NULL PRIMARY KEY,
        StandardRef   VARCHAR(200) NOT NULL
    );

    INSERT INTO #StdRef (ComponentCode, StandardRef) VALUES
    ('HB',          'L: 14.0 - 18.0, P: 12.0 - 16.0'),
    ('WBC',         '4.0 - 10.0'),
    ('PLT',         '150 - 450'),
    ('HCT',         'L: 40 - 52, P: 36 - 48'),
    ('RBC',         'L: 4.5 - 5.5, P: 4.0 - 5.0'),
    ('MCV',         '80 - 100'),
    ('MCH',         '26 - 34'),
    ('MCHC',        '32 - 36'),
    ('ESR',         'L: 0 - 15, P: 0 - 20'),
    ('ESR_2H',      'L: 0 - 20, P: 0 - 25'),
    ('BASO_PCT',    '0 - 1'),
    ('EO_PCT',      '1 - 3'),
    ('BAND_PCT',    '2 - 6'),
    ('NEUT_PCT',    '50 - 70'),
    ('LYMPH_PCT',   '20 - 40'),
    ('MONO_PCT',    '2 - 8'),
    ('CT',          '5 - 15'),
    ('BT',          '1 - 6'),
    ('GLU',         '70 - 140'),
    ('GLU_FASTING', '70 - 100'),
    ('GLU_2HPP',    '< 140'),
    ('UREA',        '15 - 45'),
    ('CREA',        'L: 0.7 - 1.3, P: 0.6 - 1.1'),
    ('UA',          'L: 3.5 - 7.2, P: 2.6 - 6.0'),
    ('CHOL',        '< 200'),
    ('TRIG',        '< 150'),
    ('HDL',         '> 40'),
    ('LDL',         '< 130'),
    ('AST',         'L: < 37, P: < 31'),
    ('ALT',         'L: < 42, P: < 32'),
    ('BILI_T',      '< 1.2'),
    ('BILI_D',      '< 0.3'),
    ('BILI_I',      '< 0.9'),
    ('ALB',         '3.5 - 5.2'),
    ('HBA1C',       '< 6.5'),
    ('URINE_COLOR', 'Kuning Muda'),
    ('URINE_CLARITY','Jernih'),
    ('URINE_PH',    '4.5 - 8.0'),
    ('URINE_SG',    '1.003 - 1.030'),
    ('URINE_PROT',  'Negatif'),
    ('URINE_GLU',   'Negatif'),
    ('URINE_KET',   'Negatif'),
    ('URINE_BILI',  'Negatif'),
    ('URINE_NIT',   'Negatif'),
    ('URINE_LEU',   'Negatif'),
    ('URINE_BLD',   'Negatif'),
    ('URINE_UBG',   'Normal (< 1.0)'),
    ('URINE_RBC',   '0 - 1 /LPB'),
    ('URINE_WBC',   '0 - 5 /LPB'),
    ('URINE_HCG',   'Negatif'),
    ('STOOL_BLOOD', 'Negatif'),
    ('STOOL_MUCUS', 'Negatif'),
    ('STOOL_BENZIDIN','Negatif'),
    ('STOOL_PARA',  'Negatif'),
    ('HBSAG',       'NON REAKTIF'),
    ('ANTI_HBS',    'NON REAKTIF'),
    ('VDRL',        'NON REAKTIF'),
    ('TPHA',        'NON REAKTIF'),
    ('ANTI_HIV',    'NON REAKTIF'),
    ('COVID_AG',    'NEGATIF'),
    ('WIDAL_O',     '< 1/80'),
    ('WIDAL_H',     '< 1/80'),
    ('WIDAL_AO',    '< 1/80'),
    ('WIDAL_AH',    '< 1/80'),
    ('WIDAL_BO',    '< 1/80'),
    ('WIDAL_BH',    '< 1/80'),
    ('WIDAL_CO',    '< 1/80'),
    ('WIDAL_CH',    '< 1/80');

    UPDATE tc
    SET tc.ReferenceRangeOverride = s.StandardRef
    FROM BILRG_LabTestComponent tc
    JOIN BILRG_LabComponentMaster cm ON tc.ComponentId = cm.ComponentId
    JOIN #StdRef s ON cm.ComponentCode = s.ComponentCode;

    IF OBJECT_ID('BILRG_LabOrderItemComponent') IS NOT NULL
    BEGIN
        UPDATE oic
        SET ReferenceRangeText = s.StandardRef
        FROM BILRG_LabOrderItemComponent oic
        JOIN #StdRef s ON oic.ComponentCode = s.ComponentCode
        WHERE oic.ReferenceRangeText = '' OR oic.ReferenceRangeText IS NULL;
    END;

    -- -----------------------------------------------------------------------------------------
    -- STEP 7: VALIDATION & REPORTING
    -- -----------------------------------------------------------------------------------------
    -- 1. Duplicate ComponentId check (MUST BE 0 ROWS)
    SELECT tc.TestDefinitionId, tc.ComponentId, COUNT(*) AS DupCount
    FROM BILRG_LabTestComponent tc
    GROUP BY tc.TestDefinitionId, tc.ComponentId
    HAVING COUNT(*) > 1;

    -- 2. Unmapped components check (MUST BE 0 ROWS)
    SELECT rc.TarifId, rc.LegacyCode, rc.LegacyName
    FROM #ResolvedComponents rc
    WHERE rc.ResolvedComponentId IS NULL;

    -- 3. Summary by TestGroupId and IsActive
    SELECT
        g.TestGroupId,
        g.TestGroupName,
        COUNT(d.TestDefinitionId) AS TotalDefinitions,
        SUM(CASE WHEN d.IsActive = 1 THEN 1 ELSE 0 END) AS ActiveCount,
        SUM(CASE WHEN d.IsActive = 0 THEN 1 ELSE 0 END) AS InactiveDraftCount
    FROM BILRG_LabTestDefinition d
    JOIN BILRG_LabTestGroup g ON d.TestGroupId = g.TestGroupId
    GROUP BY g.TestGroupId, g.TestGroupName
    ORDER BY g.TestGroupId;

    -- 4. Detail list
    SELECT
        d.TestDefinitionId, d.TarifId, d.LabTestName, d.TestGroupId, d.DisciplineId,
        d.SpecimenType, d.VacutainerType, d.IsActive,
        COUNT(tc.ComponentId) AS ComponentCount
    FROM BILRG_LabTestDefinition d
    LEFT JOIN BILRG_LabTestComponent tc ON d.TestDefinitionId = tc.TestDefinitionId
    GROUP BY d.TestDefinitionId, d.TarifId, d.LabTestName, d.TestGroupId, d.DisciplineId,
             d.SpecimenType, d.VacutainerType, d.IsActive
    ORDER BY d.TestDefinitionId;

    IF @DryRun = 1
    BEGIN
        ROLLBACK TRANSACTION;
        PRINT 'DRY_RUN_SUCCESS: Rolled back cleanly.';
    END
    ELSE
    BEGIN
        COMMIT TRANSACTION;
        PRINT 'LIVE_COMMIT_SUCCESS: Committed cleanly.';
    END
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    DECLARE @ErrMsg NVARCHAR(4000) = ERROR_MESSAGE();
    DECLARE @ErrSeverity INT = ERROR_SEVERITY();
    DECLARE @ErrState INT = ERROR_STATE();
    RAISERROR(@ErrMsg, @ErrSeverity, @ErrState);
END CATCH;
