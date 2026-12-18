-- Official seed script for Apotek Service Points (Intake BPJS/Umum & Handover) and default Operator Workstation.
-- Idempotent.

SET NOCOUNT ON;

-- 1. Service Points (Intake & Handover)
IF NOT EXISTS (SELECT 1 FROM BILRG_AptServicePoint WHERE ServicePointId = 'SP-FAR-BPJS')
BEGIN
    INSERT INTO BILRG_AptServicePoint (
        ServicePointId, LayananId, DisplayName, QueuePrefix, ServiceStage, IntakeScope, Active,
        CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate
    )
    VALUES (
        'SP-FAR-BPJS', 'LYAPT', 'Antrean Resep BPJS', 'A', 1, 1, 1,
        'SYSTEM', GETDATE(), '', '3000-01-01', '', '3000-01-01'
    );
END;

IF NOT EXISTS (SELECT 1 FROM BILRG_AptServicePoint WHERE ServicePointId = 'SP-FAR-UMUM')
BEGIN
    INSERT INTO BILRG_AptServicePoint (
        ServicePointId, LayananId, DisplayName, QueuePrefix, ServiceStage, IntakeScope, Active,
        CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate
    )
    VALUES (
        'SP-FAR-UMUM', 'LYAPT', 'Antrean Obat Umum', 'B', 1, 2, 1,
        'SYSTEM', GETDATE(), '', '3000-01-01', '', '3000-01-01'
    );
END;

IF NOT EXISTS (SELECT 1 FROM BILRG_AptServicePoint WHERE ServicePointId = 'SP-FAR-SERAH')
BEGIN
    INSERT INTO BILRG_AptServicePoint (
        ServicePointId, LayananId, DisplayName, QueuePrefix, ServiceStage, IntakeScope, Active,
        CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate
    )
    VALUES (
        'SP-FAR-SERAH', 'LYAPT', 'Penyerahan Obat', '', 2, 0, 1,
        'SYSTEM', GETDATE(), '', '3000-01-01', '', '3000-01-01'
    );
END;

-- 2. Default Operator Workstation APT-RCV-01
IF NOT EXISTS (SELECT 1 FROM BILRG_AptWorkstation WHERE WorkstationId = 'APT-RCV-01')
BEGIN
    INSERT INTO BILRG_AptWorkstation (
        WorkstationId, LayananId, WorkstationType, DisplayName, Active,
        CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate
    )
    VALUES (
        'APT-RCV-01', 'LYAPT', 1, 'Loket Penerimaan 1', 1,
        'SYSTEM', GETDATE(), '', '3000-01-01', '', '3000-01-01'
    );
END;

-- 3. Pemetaan Awal Workstation APT-RCV-01 ke Service Points (BPJS & UMUM)
IF NOT EXISTS (SELECT 1 FROM BILRG_AptServicePointWorkstation WHERE ServicePointId = 'SP-FAR-BPJS' AND WorkstationId = 'APT-RCV-01')
BEGIN
    INSERT INTO BILRG_AptServicePointWorkstation (ServicePointId, WorkstationId, SortOrder, CrtUser, CrtDate)
    VALUES ('SP-FAR-BPJS', 'APT-RCV-01', 1, 'SYSTEM', GETDATE());
END;

IF NOT EXISTS (SELECT 1 FROM BILRG_AptServicePointWorkstation WHERE ServicePointId = 'SP-FAR-UMUM' AND WorkstationId = 'APT-RCV-01')
BEGIN
    INSERT INTO BILRG_AptServicePointWorkstation (ServicePointId, WorkstationId, SortOrder, CrtUser, CrtDate)
    VALUES ('SP-FAR-UMUM', 'APT-RCV-01', 2, 'SYSTEM', GETDATE());
END;
