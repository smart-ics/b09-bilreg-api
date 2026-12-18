using System.Data.SqlClient;
using Bilreg.Application.ApotekContext.QueueFeature;
using Bilreg.Domain.ApotekContext.QueueFeature;
using Bilreg.Domain.ApotekContext.Shared;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.TransactionHelper;

namespace Bilreg.Infrastructure.ApotekContext.QueueFeature;

public sealed class PharmacyQueueOperationRepo : IPharmacyQueueOperationRepo
{
    private readonly DatabaseOptions _opt;
    private readonly ITrackerPharmacyPort? _tracker;

    public PharmacyQueueOperationRepo(
        IOptions<DatabaseOptions> opt,
        ITrackerPharmacyPort? tracker = null)
    {
        _opt = opt.Value;
        _tracker = tracker;
    }

    public MayBe<PharmacyWorkstationCallRecord> GetWorkstationCall(string workstationId)
    {
        const string sql = """
            SELECT w.WorkstationId, w.LayananId, w.WorkstationType, w.DisplayName, w.Active,
                   c.AntrianId, c.NoUrut, c.CalledServicePointId, c.ClaimState, c.IsActive,
                   c.AnnouncementVersion, c.CalledAt, c.ServiceStartedAt, c.ReleasedAt, c.RowVersion
            FROM BILRG_AptWorkstation w
            LEFT JOIN BILRG_AptWorkstationCall c ON c.WorkstationId = w.WorkstationId
            WHERE w.WorkstationId = @workstationId
              AND w.VodDate = '3000-01-01';
            """;

        using var conn = Open();
        var dto = conn.QuerySingleOrDefault<WorkstationCallJoinDto>(sql, new { workstationId });
        return dto is null
            ? MayBe<PharmacyWorkstationCallRecord>.None
            : MayBe.From(dto.ToRecord());
    }

    public IReadOnlyList<PharmacyWorkstationCallRecord> ListActiveWorkstationCalls(string layananId)
    {
        const string sql = """
            SELECT w.WorkstationId, w.LayananId, w.WorkstationType, w.DisplayName, w.Active,
                   c.AntrianId, c.NoUrut, c.CalledServicePointId, c.ClaimState, c.IsActive,
                   c.AnnouncementVersion, c.CalledAt, c.ServiceStartedAt, c.ReleasedAt, c.RowVersion
            FROM BILRG_AptWorkstation w
            INNER JOIN BILRG_AptWorkstationCall c ON c.WorkstationId = w.WorkstationId
            WHERE w.VodDate = '3000-01-01'
              AND w.Active = 1
              AND w.WorkstationType = 1
              AND c.IsActive = 1
              AND (@layananId = '' OR w.LayananId = @layananId)
            ORDER BY w.WorkstationId ASC;
            """;

        using var conn = Open();
        return conn.Query<WorkstationCallJoinDto>(sql, new { layananId = layananId ?? string.Empty })
            .Select(d => d.ToRecord())
            .ToList();
    }

    public WorkstationCallMutationResult CallNextWorkstation(
        string workstationId,
        string? antrianId,
        int? noUrut,
        byte[] expectedRowVersion,
        string userId,
        DateTime at)
    {
        var rowVersionParam = expectedRowVersion is { Length: > 0 } ? expectedRowVersion : null;
        var hasExplicitTicket = !string.IsNullOrWhiteSpace(antrianId) && noUrut is > 0;

        using var trans = TransHelper.NewScope();
        try
        {
            const string sql = """
                SET XACT_ABORT ON;

                DECLARE @layananId VARCHAR(5) = '', @wsType INT = 0, @wsActive BIT = 0;
                SELECT @layananId = LayananId, @wsType = WorkstationType, @wsActive = Active
                FROM BILRG_AptWorkstation WITH (UPDLOCK, HOLDLOCK)
                WHERE WorkstationId = @workstationId AND VodDate = '3000-01-01';

                IF @wsType <> 1 OR @wsActive <> 1
                BEGIN
                    SELECT CAST(0 AS BIT) AS Success, '' AS AntrianId, 0 AS NoUrut, '' AS CalledServicePointId, CAST(0 AS BIGINT) AS AnnouncementVersion, CAST(0x AS VARBINARY(8)) AS RowVersion, 'Workstation must be an active Operator.' AS FailureReason;
                    RETURN;
                END

                IF NOT EXISTS (
                    SELECT 1
                    FROM BILRG_AptServicePointWorkstation spw
                    INNER JOIN BILRG_AptServicePoint sp ON sp.ServicePointId = spw.ServicePointId
                    WHERE spw.WorkstationId = @workstationId
                      AND sp.LayananId = @layananId
                      AND sp.ServiceStage = 1
                      AND sp.Active = 1
                      AND sp.VodDate = '3000-01-01'
                )
                BEGIN
                    SELECT CAST(0 AS BIT) AS Success, '' AS AntrianId, 0 AS NoUrut, '' AS CalledServicePointId, CAST(0 AS BIGINT) AS AnnouncementVersion, CAST(0x AS VARBINARY(8)) AS RowVersion, 'Operator workstation has no assigned active Intake ServicePoint.' AS FailureReason;
                    RETURN;
                END

                DECLARE @callExists BIT = 0;
                SELECT @callExists = 1
                FROM BILRG_AptWorkstationCall WITH (UPDLOCK, HOLDLOCK)
                WHERE WorkstationId = @workstationId;

                IF @callExists = 1
                BEGIN
                    IF NOT EXISTS (
                        SELECT 1 FROM BILRG_AptWorkstationCall WITH (UPDLOCK, HOLDLOCK)
                        WHERE WorkstationId = @workstationId
                          AND ClaimState = 0
                          AND IsActive = 0
                          AND (@rowVersionParam IS NULL OR RowVersion = @rowVersionParam)
                    )
                    BEGIN
                        SELECT CAST(0 AS BIT) AS Success, '' AS AntrianId, 0 AS NoUrut, '' AS CalledServicePointId, CAST(0 AS BIGINT) AS AnnouncementVersion, CAST(0x AS VARBINARY(8)) AS RowVersion, 'Workstation is busy or RowVersion is stale.' AS FailureReason;
                        RETURN;
                    END
                END
                ELSE IF @rowVersionParam IS NOT NULL
                BEGIN
                    SELECT CAST(0 AS BIT) AS Success, '' AS AntrianId, 0 AS NoUrut, '' AS CalledServicePointId, CAST(0 AS BIGINT) AS AnnouncementVersion, CAST(0x AS VARBINARY(8)) AS RowVersion, 'Stale RowVersion.' AS FailureReason;
                    RETURN;
                END

                DECLARE @targetAntrianId VARCHAR(26) = '', @targetNoUrut INT = 0, @calledSpId VARCHAR(26) = '';

                IF @hasExplicitTicket = 1
                BEGIN
                    SELECT @targetAntrianId = q.AntrianId, @targetNoUrut = q.NoUrut, @calledSpId = q.ServicePointId
                    FROM BILRG_AptQueueEntry q WITH (UPDLOCK, HOLDLOCK)
                    INNER JOIN BILRG_AptServicePointWorkstation spw ON spw.ServicePointId = q.ServicePointId AND spw.WorkstationId = @workstationId
                    INNER JOIN BILRG_AptServicePoint sp ON sp.ServicePointId = spw.ServicePointId AND sp.ServiceStage = 1 AND sp.Active = 1 AND sp.LayananId = @layananId
                    WHERE q.AntrianId = @antrianId AND q.NoUrut = @noUrut
                      AND q.ApotekPhase IN (1, 2, 7)
                      AND NOT EXISTS (
                          SELECT 1 FROM BILRG_AptWorkstationCall wc WITH (UPDLOCK, HOLDLOCK)
                          WHERE wc.AntrianId = q.AntrianId AND wc.NoUrut = q.NoUrut AND wc.IsActive = 1
                      );
                END
                ELSE
                BEGIN
                    SELECT TOP 1 @targetAntrianId = q.AntrianId, @targetNoUrut = q.NoUrut, @calledSpId = q.ServicePointId
                    FROM BILRG_AptQueueEntry q WITH (UPDLOCK, HOLDLOCK)
                    INNER JOIN BILRG_AptServicePointWorkstation spw ON spw.ServicePointId = q.ServicePointId AND spw.WorkstationId = @workstationId
                    INNER JOIN BILRG_AptServicePoint sp ON sp.ServicePointId = spw.ServicePointId AND sp.ServiceStage = 1 AND sp.Active = 1 AND sp.LayananId = @layananId
                    WHERE q.ApotekPhase = 1
                      AND NOT EXISTS (
                          SELECT 1 FROM BILRG_AptWorkstationCall wc WITH (UPDLOCK, HOLDLOCK)
                          WHERE wc.AntrianId = q.AntrianId AND wc.NoUrut = q.NoUrut AND wc.IsActive = 1
                      )
                    ORDER BY q.TakenAt ASC, q.NoUrut ASC;
                END

                IF @targetAntrianId = '' OR @targetNoUrut <= 0
                BEGIN
                    SELECT CAST(0 AS BIT) AS Success, '' AS AntrianId, 0 AS NoUrut, '' AS CalledServicePointId, CAST(0 AS BIGINT) AS AnnouncementVersion, CAST(0x AS VARBINARY(8)) AS RowVersion, 'No eligible Intake ticket available.' AS FailureReason;
                    RETURN;
                END

                UPDATE BILRG_AptQueueEntry
                SET CallCountPenerimaan = CallCountPenerimaan + 1,
                    LastCalledPenerimaanAt = @at,
                    ApotekPhase = 2,
                    UpdUser = @userId,
                    UpdDate = @at
                WHERE AntrianId = @targetAntrianId AND NoUrut = @targetNoUrut;

                IF @callExists = 1
                BEGIN
                    UPDATE BILRG_AptWorkstationCall
                    SET AntrianId = @targetAntrianId,
                        NoUrut = @targetNoUrut,
                        CalledServicePointId = @calledSpId,
                        ClaimState = 1,
                        IsActive = 1,
                        AnnouncementVersion = AnnouncementVersion + 1,
                        CalledAt = @at,
                        ServiceStartedAt = '3000-01-01',
                        ReleasedAt = '3000-01-01',
                        UpdUser = @userId,
                        UpdDate = @at
                    WHERE WorkstationId = @workstationId
                      AND ClaimState = 0
                      AND IsActive = 0
                      AND (@rowVersionParam IS NULL OR RowVersion = @rowVersionParam);

                    IF @@ROWCOUNT <> 1
                    BEGIN
                        SELECT CAST(0 AS BIT) AS Success, '' AS AntrianId, 0 AS NoUrut, '' AS CalledServicePointId, CAST(0 AS BIGINT) AS AnnouncementVersion, CAST(0x AS VARBINARY(8)) AS RowVersion, 'Concurrency conflict.' AS FailureReason;
                        RETURN;
                    END
                END
                ELSE
                BEGIN
                    INSERT INTO BILRG_AptWorkstationCall (
                        WorkstationId, AntrianId, NoUrut, CalledServicePointId,
                        ClaimState, IsActive, AnnouncementVersion,
                        CalledAt, ServiceStartedAt, ReleasedAt,
                        CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate)
                    VALUES (
                        @workstationId, @targetAntrianId, @targetNoUrut, @calledSpId,
                        1, 1, 1,
                        @at, '3000-01-01', '3000-01-01',
                        @userId, @at, @userId, @at, '', '3000-01-01');
                END

                SELECT CAST(1 AS BIT) AS Success, AntrianId, NoUrut, CalledServicePointId, AnnouncementVersion, CAST(RowVersion AS VARBINARY(8)) AS RowVersion, '' AS FailureReason
                FROM BILRG_AptWorkstationCall
                WHERE WorkstationId = @workstationId;
                """;

            using var conn = Open();
            var res = conn.QuerySingleOrDefault<WorkstationCallMutationDbResult>(
                sql,
                new
                {
                    workstationId,
                    hasExplicitTicket = hasExplicitTicket ? 1 : 0,
                    antrianId = antrianId ?? string.Empty,
                    noUrut = noUrut ?? 0,
                    rowVersionParam,
                    userId = userId ?? string.Empty,
                    at
                });

            if (res is null || !res.Success)
                return WorkstationCallMutationResult.Failed(res?.FailureReason ?? "Failed to call next intake ticket.");

            trans.Complete();
            return res.ToResult();
        }
        catch (SqlException e) when (e.Number is 2601 or 2627)
        {
            return WorkstationCallMutationResult.Failed("Concurrency conflict.");
        }
    }

    public WorkstationCallMutationResult CallSerahWorkstation(
        string workstationId,
        string? antrianId,
        int? noUrut,
        byte[] expectedRowVersion,
        string userId,
        DateTime at)
    {
        var rowVersionParam = expectedRowVersion is { Length: > 0 } ? expectedRowVersion : null;
        var hasExplicitTicket = !string.IsNullOrWhiteSpace(antrianId) && noUrut is > 0;

        using var trans = TransHelper.NewScope();
        try
        {
            const string sql = """
                SET XACT_ABORT ON;

                DECLARE @layananId VARCHAR(5) = '', @wsType INT = 0, @wsActive BIT = 0;
                SELECT @layananId = LayananId, @wsType = WorkstationType, @wsActive = Active
                FROM BILRG_AptWorkstation WITH (UPDLOCK, HOLDLOCK)
                WHERE WorkstationId = @workstationId AND VodDate = '3000-01-01';

                IF @wsType <> 1 OR @wsActive <> 1
                BEGIN
                    SELECT CAST(0 AS BIT) AS Success, '' AS AntrianId, 0 AS NoUrut, '' AS CalledServicePointId, CAST(0 AS BIGINT) AS AnnouncementVersion, CAST(0x AS VARBINARY(8)) AS RowVersion, 'Workstation must be an active Operator.' AS FailureReason;
                    RETURN;
                END

                DECLARE @handoverSpId VARCHAR(26) = '';
                SELECT TOP 1 @handoverSpId = sp.ServicePointId
                FROM BILRG_AptServicePointWorkstation spw
                INNER JOIN BILRG_AptServicePoint sp ON sp.ServicePointId = spw.ServicePointId
                WHERE spw.WorkstationId = @workstationId
                  AND sp.LayananId = @layananId
                  AND sp.ServiceStage = 2
                  AND sp.Active = 1
                  AND sp.VodDate = '3000-01-01'
                ORDER BY spw.SortOrder ASC, sp.ServicePointId ASC;

                IF @handoverSpId = ''
                BEGIN
                    SELECT CAST(0 AS BIT) AS Success, '' AS AntrianId, 0 AS NoUrut, '' AS CalledServicePointId, CAST(0 AS BIGINT) AS AnnouncementVersion, CAST(0x AS VARBINARY(8)) AS RowVersion, 'Operator workstation has no assigned active Handover ServicePoint.' AS FailureReason;
                    RETURN;
                END

                DECLARE @callExists BIT = 0;
                SELECT @callExists = 1
                FROM BILRG_AptWorkstationCall WITH (UPDLOCK, HOLDLOCK)
                WHERE WorkstationId = @workstationId;

                IF @callExists = 1
                BEGIN
                    IF NOT EXISTS (
                        SELECT 1 FROM BILRG_AptWorkstationCall WITH (UPDLOCK, HOLDLOCK)
                        WHERE WorkstationId = @workstationId
                          AND ClaimState = 0
                          AND IsActive = 0
                          AND (@rowVersionParam IS NULL OR RowVersion = @rowVersionParam)
                    )
                    BEGIN
                        SELECT CAST(0 AS BIT) AS Success, '' AS AntrianId, 0 AS NoUrut, '' AS CalledServicePointId, CAST(0 AS BIGINT) AS AnnouncementVersion, CAST(0x AS VARBINARY(8)) AS RowVersion, 'Workstation is busy or RowVersion is stale.' AS FailureReason;
                        RETURN;
                    END
                END
                ELSE IF @rowVersionParam IS NOT NULL
                BEGIN
                    SELECT CAST(0 AS BIT) AS Success, '' AS AntrianId, 0 AS NoUrut, '' AS CalledServicePointId, CAST(0 AS BIGINT) AS AnnouncementVersion, CAST(0x AS VARBINARY(8)) AS RowVersion, 'Stale RowVersion.' AS FailureReason;
                    RETURN;
                END

                DECLARE @targetAntrianId VARCHAR(26) = '', @targetNoUrut INT = 0;

                IF @hasExplicitTicket = 1
                BEGIN
                    SELECT @targetAntrianId = q.AntrianId, @targetNoUrut = q.NoUrut
                    FROM BILRG_AptQueueEntry q WITH (UPDLOCK, HOLDLOCK)
                    INNER JOIN BILRG_AptServicePoint sp ON sp.ServicePointId = q.ServicePointId
                    WHERE q.AntrianId = @antrianId AND q.NoUrut = @noUrut
                      AND sp.LayananId = @layananId
                      AND q.ApotekPhase IN (4, 5, 7)
                      AND NOT EXISTS (
                          SELECT 1 FROM BILRG_AptWorkstationCall wc WITH (UPDLOCK, HOLDLOCK)
                          WHERE wc.AntrianId = q.AntrianId AND wc.NoUrut = q.NoUrut AND wc.IsActive = 1
                      );
                END
                ELSE
                BEGIN
                    SELECT TOP 1 @targetAntrianId = q.AntrianId, @targetNoUrut = q.NoUrut
                    FROM BILRG_AptQueueEntry q WITH (UPDLOCK, HOLDLOCK)
                    INNER JOIN BILRG_AptServicePoint sp ON sp.ServicePointId = q.ServicePointId
                    WHERE sp.LayananId = @layananId
                      AND q.ApotekPhase = 4
                      AND NOT EXISTS (
                          SELECT 1 FROM BILRG_AptWorkstationCall wc WITH (UPDLOCK, HOLDLOCK)
                          WHERE wc.AntrianId = q.AntrianId AND wc.NoUrut = q.NoUrut AND wc.IsActive = 1
                      )
                    ORDER BY q.PreparedAt ASC, q.NoUrut ASC;
                END

                IF @targetAntrianId = '' OR @targetNoUrut <= 0
                BEGIN
                    SELECT CAST(0 AS BIT) AS Success, '' AS AntrianId, 0 AS NoUrut, '' AS CalledServicePointId, CAST(0 AS BIGINT) AS AnnouncementVersion, CAST(0x AS VARBINARY(8)) AS RowVersion, 'No eligible Handover ticket available.' AS FailureReason;
                    RETURN;
                END

                UPDATE BILRG_AptQueueEntry
                SET CallCountSerah = CallCountSerah + 1,
                    LastCalledSerahAt = @at,
                    ApotekPhase = 5,
                    UpdUser = @userId,
                    UpdDate = @at
                WHERE AntrianId = @targetAntrianId AND NoUrut = @targetNoUrut;

                IF @callExists = 1
                BEGIN
                    UPDATE BILRG_AptWorkstationCall
                    SET AntrianId = @targetAntrianId,
                        NoUrut = @targetNoUrut,
                        CalledServicePointId = @handoverSpId,
                        ClaimState = 1,
                        IsActive = 1,
                        AnnouncementVersion = AnnouncementVersion + 1,
                        CalledAt = @at,
                        ServiceStartedAt = '3000-01-01',
                        ReleasedAt = '3000-01-01',
                        UpdUser = @userId,
                        UpdDate = @at
                    WHERE WorkstationId = @workstationId
                      AND ClaimState = 0
                      AND IsActive = 0
                      AND (@rowVersionParam IS NULL OR RowVersion = @rowVersionParam);

                    IF @@ROWCOUNT <> 1
                    BEGIN
                        SELECT CAST(0 AS BIT) AS Success, '' AS AntrianId, 0 AS NoUrut, '' AS CalledServicePointId, CAST(0 AS BIGINT) AS AnnouncementVersion, CAST(0x AS VARBINARY(8)) AS RowVersion, 'Concurrency conflict.' AS FailureReason;
                        RETURN;
                    END
                END
                ELSE
                BEGIN
                    INSERT INTO BILRG_AptWorkstationCall (
                        WorkstationId, AntrianId, NoUrut, CalledServicePointId,
                        ClaimState, IsActive, AnnouncementVersion,
                        CalledAt, ServiceStartedAt, ReleasedAt,
                        CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate)
                    VALUES (
                        @workstationId, @targetAntrianId, @targetNoUrut, @handoverSpId,
                        1, 1, 1,
                        @at, '3000-01-01', '3000-01-01',
                        @userId, @at, @userId, @at, '', '3000-01-01');
                END

                SELECT CAST(1 AS BIT) AS Success, AntrianId, NoUrut, CalledServicePointId, AnnouncementVersion, CAST(RowVersion AS VARBINARY(8)) AS RowVersion, '' AS FailureReason
                FROM BILRG_AptWorkstationCall
                WHERE WorkstationId = @workstationId;
                """;

            using var conn = Open();
            var res = conn.QuerySingleOrDefault<WorkstationCallMutationDbResult>(
                sql,
                new
                {
                    workstationId,
                    hasExplicitTicket = hasExplicitTicket ? 1 : 0,
                    antrianId = antrianId ?? string.Empty,
                    noUrut = noUrut ?? 0,
                    rowVersionParam,
                    userId = userId ?? string.Empty,
                    at
                });

            if (res is null || !res.Success)
                return WorkstationCallMutationResult.Failed(res?.FailureReason ?? "Failed to call handover ticket.");

            trans.Complete();
            return res.ToResult();
        }
        catch (SqlException e) when (e.Number is 2601 or 2627)
        {
            return WorkstationCallMutationResult.Failed("Concurrency conflict.");
        }
    }

    public WorkstationCallMutationResult RecallWorkstation(
        string workstationId,
        byte[] expectedRowVersion,
        string userId,
        DateTime at)
    {
        var rowVersionParam = expectedRowVersion is { Length: > 0 } ? expectedRowVersion : null;

        using var trans = TransHelper.NewScope();
        try
        {
            const string sql = """
                SET XACT_ABORT ON;

                DECLARE @antrianId VARCHAR(26), @noUrut INT, @calledSpId VARCHAR(26), @stage INT = 1;
                SELECT @antrianId = c.AntrianId, @noUrut = c.NoUrut, @calledSpId = c.CalledServicePointId,
                       @stage = COALESCE(sp.ServiceStage, 1)
                FROM BILRG_AptWorkstationCall c WITH (UPDLOCK, HOLDLOCK)
                LEFT JOIN BILRG_AptServicePoint sp ON sp.ServicePointId = c.CalledServicePointId
                WHERE c.WorkstationId = @workstationId
                  AND c.ClaimState = 1
                  AND c.IsActive = 1
                  AND (@rowVersionParam IS NULL OR c.RowVersion = @rowVersionParam);

                IF @antrianId IS NULL OR @antrianId = ''
                BEGIN
                    SELECT CAST(0 AS BIT) AS Success, '' AS AntrianId, 0 AS NoUrut, '' AS CalledServicePointId, CAST(0 AS BIGINT) AS AnnouncementVersion, CAST(0x AS VARBINARY(8)) AS RowVersion, 'No active called ticket or RowVersion is stale.' AS FailureReason;
                    RETURN;
                END

                UPDATE BILRG_AptWorkstationCall
                SET AnnouncementVersion = AnnouncementVersion + 1,
                    CalledAt = @at,
                    UpdUser = @userId,
                    UpdDate = @at
                WHERE WorkstationId = @workstationId
                  AND ClaimState = 1
                  AND IsActive = 1
                  AND (@rowVersionParam IS NULL OR RowVersion = @rowVersionParam);

                IF @@ROWCOUNT <> 1
                BEGIN
                    SELECT CAST(0 AS BIT) AS Success, '' AS AntrianId, 0 AS NoUrut, '' AS CalledServicePointId, CAST(0 AS BIGINT) AS AnnouncementVersion, CAST(0x AS VARBINARY(8)) AS RowVersion, 'Concurrency conflict.' AS FailureReason;
                    RETURN;
                END

                IF @stage = 2
                BEGIN
                    UPDATE BILRG_AptQueueEntry
                    SET CallCountSerah = CallCountSerah + 1,
                        LastCalledSerahAt = @at,
                        UpdUser = @userId,
                        UpdDate = @at
                    WHERE AntrianId = @antrianId AND NoUrut = @noUrut
                      AND ApotekPhase NOT IN (6, 8, 9);
                END
                ELSE
                BEGIN
                    UPDATE BILRG_AptQueueEntry
                    SET CallCountPenerimaan = CallCountPenerimaan + 1,
                        LastCalledPenerimaanAt = @at,
                        UpdUser = @userId,
                        UpdDate = @at
                    WHERE AntrianId = @antrianId AND NoUrut = @noUrut
                      AND ApotekPhase NOT IN (6, 8, 9);
                END

                SELECT CAST(1 AS BIT) AS Success, AntrianId, NoUrut, CalledServicePointId, AnnouncementVersion, CAST(RowVersion AS VARBINARY(8)) AS RowVersion, '' AS FailureReason
                FROM BILRG_AptWorkstationCall
                WHERE WorkstationId = @workstationId;
                """;

            using var conn = Open();
            var res = conn.QuerySingleOrDefault<WorkstationCallMutationDbResult>(
                sql, new { workstationId, rowVersionParam, userId = userId ?? string.Empty, at });

            if (res is null || !res.Success)
                return WorkstationCallMutationResult.Failed(res?.FailureReason ?? "Recall failed.");

            trans.Complete();
            return res.ToResult();
        }
        catch (SqlException e) when (e.Number is 2601 or 2627)
        {
            return WorkstationCallMutationResult.Failed("Concurrency conflict.");
        }
    }

    public WorkstationCallMutationResult StartServiceWorkstation(
        string workstationId,
        byte[] expectedRowVersion,
        string userId,
        DateTime at)
    {
        var rowVersionParam = expectedRowVersion is { Length: > 0 } ? expectedRowVersion : null;

        using var trans = TransHelper.NewScope();
        try
        {
            const string sql = """
                SET XACT_ABORT ON;

                DECLARE @antrianId VARCHAR(26), @noUrut INT, @calledSpId VARCHAR(26), @stage INT = 1;
                SELECT @antrianId = c.AntrianId, @noUrut = c.NoUrut, @calledSpId = c.CalledServicePointId,
                       @stage = COALESCE(sp.ServiceStage, 1)
                FROM BILRG_AptWorkstationCall c WITH (UPDLOCK, HOLDLOCK)
                LEFT JOIN BILRG_AptServicePoint sp ON sp.ServicePointId = c.CalledServicePointId
                WHERE c.WorkstationId = @workstationId
                  AND c.ClaimState = 1
                  AND c.IsActive = 1
                  AND (@rowVersionParam IS NULL OR c.RowVersion = @rowVersionParam);

                IF @antrianId IS NULL OR @antrianId = ''
                BEGIN
                    SELECT CAST(0 AS BIT) AS Success, '' AS AntrianId, 0 AS NoUrut, '' AS CalledServicePointId, CAST(0 AS BIGINT) AS AnnouncementVersion, CAST(0x AS VARBINARY(8)) AS RowVersion, 'No active called ticket or RowVersion is stale.' AS FailureReason;
                    RETURN;
                END

                UPDATE BILRG_AptWorkstationCall
                SET ClaimState = 2,
                    ServiceStartedAt = @at,
                    UpdUser = @userId,
                    UpdDate = @at
                WHERE WorkstationId = @workstationId
                  AND ClaimState = 1
                  AND IsActive = 1
                  AND (@rowVersionParam IS NULL OR RowVersion = @rowVersionParam);

                IF @@ROWCOUNT <> 1
                BEGIN
                    SELECT CAST(0 AS BIT) AS Success, '' AS AntrianId, 0 AS NoUrut, '' AS CalledServicePointId, CAST(0 AS BIGINT) AS AnnouncementVersion, CAST(0x AS VARBINARY(8)) AS RowVersion, 'Concurrency conflict.' AS FailureReason;
                    RETURN;
                END

                IF @stage = 2
                BEGIN
                    UPDATE BILRG_AptQueueEntry
                    SET ApotekPhase = 5,
                        UpdUser = @userId,
                        UpdDate = @at
                    WHERE AntrianId = @antrianId AND NoUrut = @noUrut
                      AND ApotekPhase IN (4, 5, 7);
                END
                ELSE
                BEGIN
                    UPDATE BILRG_AptQueueEntry
                    SET ApotekPhase = 2,
                        ServedAt = @at,
                        UpdUser = @userId,
                        UpdDate = @at
                    WHERE AntrianId = @antrianId AND NoUrut = @noUrut
                      AND ApotekPhase IN (1, 2, 7);
                END

                IF @@ROWCOUNT <> 1
                BEGIN
                    SELECT CAST(0 AS BIT) AS Success, '' AS AntrianId, 0 AS NoUrut, '' AS CalledServicePointId, CAST(0 AS BIGINT) AS AnnouncementVersion, CAST(0x AS VARBINARY(8)) AS RowVersion, 'Queue entry phase not eligible.' AS FailureReason;
                    RETURN;
                END

                SELECT CAST(1 AS BIT) AS Success, AntrianId, NoUrut, CalledServicePointId, AnnouncementVersion, CAST(RowVersion AS VARBINARY(8)) AS RowVersion, '' AS FailureReason
                FROM BILRG_AptWorkstationCall
                WHERE WorkstationId = @workstationId;
                """;

            using var conn = Open();
            var res = conn.QuerySingleOrDefault<WorkstationCallMutationDbResult>(
                sql, new { workstationId, rowVersionParam, userId = userId ?? string.Empty, at });

            if (res is null || !res.Success)
                return WorkstationCallMutationResult.Failed(res?.FailureReason ?? "Start service failed.");

            if (_tracker is not null)
                _tracker.ServeOnce(res.AntrianId, res.NoUrut, "-", workstationId, at);

            trans.Complete();
            return res.ToResult();
        }
        catch (ApotekConcurrencyException)
        {
            return WorkstationCallMutationResult.Failed("Tracker concurrency conflict.");
        }
        catch (SqlException e) when (e.Number is 2601 or 2627)
        {
            return WorkstationCallMutationResult.Failed("Concurrency conflict.");
        }
    }

    public WorkstationCallMutationResult ReleaseWorkstation(
        string workstationId,
        byte[] expectedRowVersion,
        string userId,
        DateTime at)
    {
        var rowVersionParam = expectedRowVersion is { Length: > 0 } ? expectedRowVersion : null;

        using var trans = TransHelper.NewScope();
        try
        {
            const string sql = """
                SET XACT_ABORT ON;

                DECLARE @antrianId VARCHAR(26), @noUrut INT, @calledSpId VARCHAR(26);
                SELECT @antrianId = AntrianId, @noUrut = NoUrut, @calledSpId = CalledServicePointId
                FROM BILRG_AptWorkstationCall WITH (UPDLOCK, HOLDLOCK)
                WHERE WorkstationId = @workstationId
                  AND IsActive = 1
                  AND (@rowVersionParam IS NULL OR RowVersion = @rowVersionParam);

                IF @antrianId IS NULL
                BEGIN
                    SELECT CAST(0 AS BIT) AS Success, '' AS AntrianId, 0 AS NoUrut, '' AS CalledServicePointId, CAST(0 AS BIGINT) AS AnnouncementVersion, CAST(0x AS VARBINARY(8)) AS RowVersion, 'No active claim or RowVersion is stale.' AS FailureReason;
                    RETURN;
                END

                UPDATE BILRG_AptWorkstationCall
                SET ClaimState = 0,
                    IsActive = 0,
                    ReleasedAt = @at,
                    UpdUser = @userId,
                    UpdDate = @at
                WHERE WorkstationId = @workstationId
                  AND IsActive = 1
                  AND (@rowVersionParam IS NULL OR RowVersion = @rowVersionParam);

                IF @@ROWCOUNT <> 1
                BEGIN
                    SELECT CAST(0 AS BIT) AS Success, '' AS AntrianId, 0 AS NoUrut, '' AS CalledServicePointId, CAST(0 AS BIGINT) AS AnnouncementVersion, CAST(0x AS VARBINARY(8)) AS RowVersion, 'Concurrency conflict.' AS FailureReason;
                    RETURN;
                END

                SELECT CAST(1 AS BIT) AS Success, @antrianId AS AntrianId, @noUrut AS NoUrut, @calledSpId AS CalledServicePointId, AnnouncementVersion, CAST(RowVersion AS VARBINARY(8)) AS RowVersion, '' AS FailureReason
                FROM BILRG_AptWorkstationCall
                WHERE WorkstationId = @workstationId;
                """;

            using var conn = Open();
            var res = conn.QuerySingleOrDefault<WorkstationCallMutationDbResult>(
                sql, new { workstationId, rowVersionParam, userId = userId ?? string.Empty, at });

            if (res is null || !res.Success)
                return WorkstationCallMutationResult.Failed(res?.FailureReason ?? "Release failed.");

            trans.Complete();
            return res.ToResult();
        }
        catch (SqlException e) when (e.Number is 2601 or 2627)
        {
            return WorkstationCallMutationResult.Failed("Concurrency conflict.");
        }
    }

    public WorkstationCallMutationResult SkipWorkstation(
        string workstationId,
        string reason,
        byte[] expectedRowVersion,
        string userId,
        DateTime at)
    {
        var rowVersionParam = expectedRowVersion is { Length: > 0 } ? expectedRowVersion : null;

        using var trans = TransHelper.NewScope();
        try
        {
            const string sql = """
                SET XACT_ABORT ON;

                DECLARE @antrianId VARCHAR(26), @noUrut INT, @calledSpId VARCHAR(26), @stage INT = 1;
                SELECT @antrianId = c.AntrianId, @noUrut = c.NoUrut, @calledSpId = c.CalledServicePointId,
                       @stage = COALESCE(sp.ServiceStage, 1)
                FROM BILRG_AptWorkstationCall c WITH (UPDLOCK, HOLDLOCK)
                LEFT JOIN BILRG_AptServicePoint sp ON sp.ServicePointId = c.CalledServicePointId
                WHERE c.WorkstationId = @workstationId
                  AND c.IsActive = 1
                  AND (@rowVersionParam IS NULL OR c.RowVersion = @rowVersionParam);

                IF @antrianId IS NULL OR @antrianId = ''
                BEGIN
                    SELECT CAST(0 AS BIT) AS Success, '' AS AntrianId, 0 AS NoUrut, '' AS CalledServicePointId, CAST(0 AS BIGINT) AS AnnouncementVersion, CAST(0x AS VARBINARY(8)) AS RowVersion, 'No active claim or RowVersion is stale.' AS FailureReason;
                    RETURN;
                END

                UPDATE BILRG_AptWorkstationCall
                SET ClaimState = 0,
                    IsActive = 0,
                    ReleasedAt = @at,
                    UpdUser = @userId,
                    UpdDate = @at
                WHERE WorkstationId = @workstationId
                  AND IsActive = 1
                  AND (@rowVersionParam IS NULL OR RowVersion = @rowVersionParam);

                IF @@ROWCOUNT <> 1
                BEGIN
                    SELECT CAST(0 AS BIT) AS Success, '' AS AntrianId, 0 AS NoUrut, '' AS CalledServicePointId, CAST(0 AS BIGINT) AS AnnouncementVersion, CAST(0x AS VARBINARY(8)) AS RowVersion, 'Concurrency conflict.' AS FailureReason;
                    RETURN;
                END

                UPDATE BILRG_AptQueueEntry
                SET ApotekPhase = 7,
                    LastSkippedAt = @at,
                    LastSkippedLoketType = @stage,
                    WithdrawalReason = @reason,
                    UpdUser = @userId,
                    UpdDate = @at
                WHERE AntrianId = @antrianId AND NoUrut = @noUrut
                  AND ApotekPhase NOT IN (6, 8, 9);

                IF @@ROWCOUNT <> 1
                BEGIN
                    SELECT CAST(0 AS BIT) AS Success, '' AS AntrianId, 0 AS NoUrut, '' AS CalledServicePointId, CAST(0 AS BIGINT) AS AnnouncementVersion, CAST(0x AS VARBINARY(8)) AS RowVersion, 'Queue entry not eligible for skip.' AS FailureReason;
                    RETURN;
                END

                SELECT CAST(1 AS BIT) AS Success, @antrianId AS AntrianId, @noUrut AS NoUrut, @calledSpId AS CalledServicePointId, AnnouncementVersion, CAST(RowVersion AS VARBINARY(8)) AS RowVersion, '' AS FailureReason
                FROM BILRG_AptWorkstationCall
                WHERE WorkstationId = @workstationId;
                """;

            using var conn = Open();
            var res = conn.QuerySingleOrDefault<WorkstationCallMutationDbResult>(
                sql, new { workstationId, reason = reason ?? string.Empty, rowVersionParam, userId = userId ?? string.Empty, at });

            if (res is null || !res.Success)
                return WorkstationCallMutationResult.Failed(res?.FailureReason ?? "Skip failed.");

            trans.Complete();
            return res.ToResult();
        }
        catch (SqlException e) when (e.Number is 2601 or 2627)
        {
            return WorkstationCallMutationResult.Failed("Concurrency conflict.");
        }
    }

    public WorkstationCallMutationResult CompleteHandoverWorkstation(
        string workstationId,
        byte[] expectedRowVersion,
        string userId,
        DateTime at)
    {
        var rowVersionParam = expectedRowVersion is { Length: > 0 } ? expectedRowVersion : null;

        using var trans = TransHelper.NewScope();
        try
        {
            const string sql = """
                SET XACT_ABORT ON;

                DECLARE @antrianId VARCHAR(26), @noUrut INT, @calledSpId VARCHAR(26), @stage INT = 0;
                SELECT @antrianId = c.AntrianId, @noUrut = c.NoUrut, @calledSpId = c.CalledServicePointId,
                       @stage = COALESCE(sp.ServiceStage, 0)
                FROM BILRG_AptWorkstationCall c WITH (UPDLOCK, HOLDLOCK)
                LEFT JOIN BILRG_AptServicePoint sp ON sp.ServicePointId = c.CalledServicePointId
                WHERE c.WorkstationId = @workstationId
                  AND c.IsActive = 1
                  AND (@rowVersionParam IS NULL OR c.RowVersion = @rowVersionParam);

                IF @antrianId IS NULL OR @antrianId = '' OR @stage <> 2
                BEGIN
                    SELECT CAST(0 AS BIT) AS Success, '' AS AntrianId, 0 AS NoUrut, '' AS CalledServicePointId, CAST(0 AS BIGINT) AS AnnouncementVersion, CAST(0x AS VARBINARY(8)) AS RowVersion, 'No active handover call or RowVersion is stale.' AS FailureReason;
                    RETURN;
                END

                UPDATE BILRG_AptWorkstationCall
                SET ClaimState = 0,
                    IsActive = 0,
                    ReleasedAt = @at,
                    UpdUser = @userId,
                    UpdDate = @at
                WHERE WorkstationId = @workstationId
                  AND IsActive = 1
                  AND (@rowVersionParam IS NULL OR RowVersion = @rowVersionParam);

                IF @@ROWCOUNT <> 1
                BEGIN
                    SELECT CAST(0 AS BIT) AS Success, '' AS AntrianId, 0 AS NoUrut, '' AS CalledServicePointId, CAST(0 AS BIGINT) AS AnnouncementVersion, CAST(0x AS VARBINARY(8)) AS RowVersion, 'Concurrency conflict.' AS FailureReason;
                    RETURN;
                END

                UPDATE BILRG_AptQueueEntry
                SET ApotekPhase = 6,
                    DoneAt = @at,
                    UpdUser = @userId,
                    UpdDate = @at
                WHERE AntrianId = @antrianId AND NoUrut = @noUrut
                  AND ApotekPhase IN (4, 5, 7);

                IF @@ROWCOUNT <> 1
                BEGIN
                    SELECT CAST(0 AS BIT) AS Success, '' AS AntrianId, 0 AS NoUrut, '' AS CalledServicePointId, CAST(0 AS BIGINT) AS AnnouncementVersion, CAST(0x AS VARBINARY(8)) AS RowVersion, 'Queue entry not eligible for handover completion.' AS FailureReason;
                    RETURN;
                END

                SELECT CAST(1 AS BIT) AS Success, @antrianId AS AntrianId, @noUrut AS NoUrut, @calledSpId AS CalledServicePointId, AnnouncementVersion, CAST(RowVersion AS VARBINARY(8)) AS RowVersion, '' AS FailureReason
                FROM BILRG_AptWorkstationCall
                WHERE WorkstationId = @workstationId;
                """;

            using var conn = Open();
            var res = conn.QuerySingleOrDefault<WorkstationCallMutationDbResult>(
                sql, new { workstationId, rowVersionParam, userId = userId ?? string.Empty, at });

            if (res is null || !res.Success)
                return WorkstationCallMutationResult.Failed(res?.FailureReason ?? "Complete handover failed.");

            trans.Complete();
            return res.ToResult();
        }
        catch (SqlException e) when (e.Number is 2601 or 2627)
        {
            return WorkstationCallMutationResult.Failed("Concurrency conflict.");
        }
    }

    private SqlConnection Open() => new(ConnStringHelper.Get(_opt));


    private sealed class WorkstationCallJoinDto
    {
        public string WorkstationId { get; set; } = string.Empty;
        public string LayananId { get; set; } = string.Empty;
        public int WorkstationType { get; set; } = 1;
        public string DisplayName { get; set; } = string.Empty;
        public bool Active { get; set; } = true;

        public string? AntrianId { get; set; }
        public int? NoUrut { get; set; }
        public string? CalledServicePointId { get; set; }
        public int? ClaimState { get; set; }
        public bool? IsActive { get; set; }
        public long? AnnouncementVersion { get; set; }
        public DateTime? CalledAt { get; set; }
        public DateTime? ServiceStartedAt { get; set; }
        public DateTime? ReleasedAt { get; set; }
        public byte[]? RowVersion { get; set; }

        public PharmacyWorkstationCallRecord ToRecord()
        {
            var workstation = PharmacyWorkstationModel.Rehydrate(
                WorkstationId,
                LayananId,
                (WorkstationTypeEnum)WorkstationType,
                DisplayName,
                Active);

            var call = RowVersion is null
                ? PharmacyWorkstationCallSession.Idle(WorkstationId)
                : new PharmacyWorkstationCallSession(
                    WorkstationId,
                    AntrianId ?? string.Empty,
                    NoUrut ?? 0,
                    CalledServicePointId ?? string.Empty,
                    (WorkstationClaimStateEnum)(ClaimState ?? 0),
                    IsActive ?? false,
                    AnnouncementVersion ?? 0,
                    CalledAt ?? ApotekDate.Empty,
                    ServiceStartedAt ?? ApotekDate.Empty,
                    ReleasedAt ?? ApotekDate.Empty,
                    RowVersion);

            return new PharmacyWorkstationCallRecord(workstation, call);
        }
    }

    private sealed class WorkstationCallMutationDbResult
    {
        public bool Success { get; set; }
        public string AntrianId { get; set; } = string.Empty;
        public int NoUrut { get; set; }
        public string CalledServicePointId { get; set; } = string.Empty;
        public long AnnouncementVersion { get; set; }
        public byte[] RowVersion { get; set; } = Array.Empty<byte>();
        public string FailureReason { get; set; } = string.Empty;

        public WorkstationCallMutationResult ToResult() => new(
            Success, AntrianId, NoUrut, CalledServicePointId, AnnouncementVersion, RowVersion, FailureReason);
    }
}
