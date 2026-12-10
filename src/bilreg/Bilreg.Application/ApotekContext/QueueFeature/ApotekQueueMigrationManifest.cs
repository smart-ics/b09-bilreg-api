namespace Bilreg.Application.ApotekContext.QueueFeature;

/// <summary>
/// Single source of truth for Apotek Queue migration scripts.
/// Includes alter scripts for IS013 (DepoFarmasiId → LayananId rename).
/// Used by real-SQL fixture and rollout preflight.
/// </summary>
public static class ApotekQueueMigrationManifest
{
    public sealed record Script(string RelativePath, string? GuardTable);

    public static IReadOnlyList<Script> Scripts { get; } =
    [
        new("ApotekContext/BILRG_AptConfig.sql", "BILRG_AptConfig"),
        new("ApotekContext/BILRG_AptServicePoint.sql", "BILRG_AptServicePoint"),
        new("ApotekContext/BILRG_AptLoketCurrentCall.sql", "BILRG_AptLoketCurrentCall"),
        new("ApotekContext/BILRG_AptQueueEntry.sql", "BILRG_AptQueueEntry"),
        new("ApotekContext/BILRG_AptQueueMapping.sql", "BILRG_AptQueueMapping"),
        // IS013: Idempotent alter scripts for brownfield migrations
        // Rename DepoFarmasiId → LayananId on existing tables
        new("ApotekContext/BILRG_AptServicePoint_Alter_LayananId.sql", null),
        new("ApotekContext/BILRG_AptLoketCurrentCall_Alter_LayananId.sql", null),
    ];

    public static IReadOnlyList<string> RequiredTables { get; } =
    [
        "BILRG_AptConfig",
        "BILRG_AptServicePoint",
        "BILRG_AptLoketCurrentCall",
        "BILRG_AptQueueEntry",
        "BILRG_AptQueueMapping",
    ];

    public static IReadOnlyList<RequiredIndex> RequiredIndexes { get; } =
    [
        new("IX_BILRG_AptServicePoint_Layanan", "BILRG_AptServicePoint"),
        new("IX_BILRG_AptLoketCurrentCall_Layanan_Type", "BILRG_AptLoketCurrentCall"),
    ];

    public sealed record RequiredIndex(string IndexName, string TableName);
}