namespace Bilreg.Domain.ApotekContext.QueueFeature;

public enum ApotekPhaseEnum
{
    TAKEN = 1,
    PENERIMAAN = 2,
    PENYIAPAN = 3,
    SIAP_SERAH = 4,
    SERAH_OBAT = 5,
    SELESAI = 6,
    DILEWATI = 7,
    BATAL = 8,
    NO_SHOW = 9
}

public enum ServiceStageEnum
{
    Intake = 1,
    Handover = 2
}

public enum IntakeScopeEnum
{
    None = 0,
    Bpjs = 1,
    Umum = 2,
    All = 3
}

public enum WorkstationTypeEnum
{
    Operator = 1,
    Kiosk = 2,
    Display = 3
}

public enum WorkstationClaimStateEnum
{
    Idle = 0,
    Called = 1,
    InService = 2
}

public interface IApotekQueueEntryKey
{
    string AntrianId { get; }
    int NoUrut { get; }
}

public interface IPharmacyServicePointKey
{
    string ServicePointId { get; }
}

public interface IPharmacyWorkstationKey
{
    string WorkstationId { get; }
}
