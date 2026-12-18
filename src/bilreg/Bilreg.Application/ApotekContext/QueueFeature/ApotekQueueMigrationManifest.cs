namespace Bilreg.Application.ApotekContext.QueueFeature;

/// <summary>
/// Single source of truth for Apotek Queue migration scripts.
/// Used by real-SQL fixture and rollout preflight.
/// </summary>
public static class ApotekQueueMigrationManifest
{
    public sealed record Script(string RelativePath, string? GuardTable);

    public static IReadOnlyList<Script> Scripts { get; } =
    [
        new("ApotekContext/BILRG_AptConfig.sql", "BILRG_AptConfig"),
        new("ApotekContext/BILRG_AptConfigLocal.sql", "BILRG_AptConfigLocal"),
        new("ApotekContext/BILRG_AptServicePoint.sql", "BILRG_AptServicePoint"),
        new("ApotekContext/BILRG_AptWorkstation.sql", "BILRG_AptWorkstation"),
        new("ApotekContext/BILRG_AptWorkstationCall.sql", "BILRG_AptWorkstationCall"),
        new("ApotekContext/BILRG_AptServicePointWorkstation.sql", "BILRG_AptServicePointWorkstation"),
        new("ApotekContext/BILRG_AptQueueEntry.sql", "BILRG_AptQueueEntry"),
        new("ApotekContext/BILRG_AptQueueMapping.sql", "BILRG_AptQueueMapping"),
        new("ApotekContext/BILRG_AptQueueClose.sql", "BILRG_AptQueueClose"),
        new("ApotekContext/BILRG_AptServicePoint_Alter_LayananId.sql", null),
        new("ApotekContext/BILRG_Apt_Migrate_I0353_Workstation.sql", null),
    ];

    public static IReadOnlyList<string> RequiredTables { get; } =
    [
        "BILRG_AptConfig",
        "BILRG_AptServicePoint",
        "BILRG_AptWorkstation",
        "BILRG_AptWorkstationCall",
        "BILRG_AptServicePointWorkstation",
        "BILRG_AptQueueEntry",
        "BILRG_AptQueueMapping",
    ];

    public static IReadOnlyList<RequiredIndex> RequiredIndexes { get; } =
    [
        new("IX_BILRG_AptServicePoint_Layanan", "BILRG_AptServicePoint"),
        new("IX_BILRG_AptServicePoint_LayananStage", "BILRG_AptServicePoint"),
        new("IX_BILRG_AptWorkstation_Layanan_Type", "BILRG_AptWorkstation"),
        new("IX_BILRG_AptWorkstationCall_Queue", "BILRG_AptWorkstationCall"),
        new("IX_BILRG_AptWorkstationCall_ServicePoint_Active", "BILRG_AptWorkstationCall"),
        new("IX_BILRG_AptServicePointWorkstation_Workstation", "BILRG_AptServicePointWorkstation"),
    ];

    public sealed record RequiredIndex(string IndexName, string TableName);
}
