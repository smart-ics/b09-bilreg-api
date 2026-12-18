using System.Data;
using System.Data.SqlClient;
using Bilreg.Application.RadContext.RadJadwalFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;

namespace Bilreg.Infrastructure.RadContext.RadJadwalFeature;

public class RadEquipmentDal : IRadEquipmentDal
{
    private const string SelectColumns = """
        EquipmentId, EquipmentName, Modality, RoomId, RoomName, IsActive,
        OperationalStatus, SupportsContrast, CrtUser, CrtDate, UpdUser, UpdDate
        """;

    private static readonly DateTime DefaultSqlDate = new(3000, 1, 1);
    private readonly DatabaseOptions _opt;

    public RadEquipmentDal(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    public RadEquipmentDto? GetData(string equipmentId)
    {
        var sql = $"""
            SELECT {SelectColumns}
            FROM BILRG_RadEquipment
            WHERE EquipmentId = @EquipmentId
            """;

        var dp = new DynamicParameters();
        dp.Add("@EquipmentId", equipmentId ?? string.Empty, DbType.AnsiString);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.QueryFirstOrDefault<RadEquipmentDto>(sql, dp);
    }

    public IEnumerable<RadEquipmentDto> ListByModality(string modality, bool activeOnly = true)
    {
        if (string.IsNullOrWhiteSpace(modality))
            return activeOnly ? ListActive() : ListAll();

        var sql = $"""
            SELECT {SelectColumns}
            FROM BILRG_RadEquipment
            WHERE Modality IN @Modalities
            """;

        var dp = new DynamicParameters();
        dp.Add("@Modalities", ExpandModalityAliases(modality));

        if (activeOnly)
            sql += " AND IsActive = 1";

        sql += " ORDER BY EquipmentId ASC";

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Query<RadEquipmentDto>(sql, dp) ?? Enumerable.Empty<RadEquipmentDto>();
    }

    public IEnumerable<RadEquipmentDto> ListActive()
    {
        var sql = $"""
            SELECT {SelectColumns}
            FROM BILRG_RadEquipment
            WHERE IsActive = 1
            ORDER BY Modality ASC, EquipmentId ASC
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Query<RadEquipmentDto>(sql) ?? Enumerable.Empty<RadEquipmentDto>();
    }

    public IEnumerable<RadEquipmentDto> ListAll()
    {
        var sql = $"""
            SELECT {SelectColumns}
            FROM BILRG_RadEquipment
            ORDER BY Modality ASC, EquipmentId ASC
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Query<RadEquipmentDto>(sql) ?? Enumerable.Empty<RadEquipmentDto>();
    }

    public void Insert(RadEquipmentDto dto)
    {
        const string sql = """
            INSERT INTO BILRG_RadEquipment (
                EquipmentId, EquipmentName, Modality, RoomId, RoomName, IsActive,
                OperationalStatus, SupportsContrast, CrtUser, CrtDate, UpdUser, UpdDate
            ) VALUES (
                @EquipmentId, @EquipmentName, @Modality, @RoomId, @RoomName, @IsActive,
                @OperationalStatus, @SupportsContrast, @CrtUser, @CrtDate, @UpdUser, @UpdDate
            )
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, BuildParams(dto));
    }

    public void Update(RadEquipmentDto dto)
    {
        const string sql = """
            UPDATE BILRG_RadEquipment
            SET EquipmentName = @EquipmentName,
                Modality = @Modality,
                RoomId = @RoomId,
                RoomName = @RoomName,
                IsActive = @IsActive,
                OperationalStatus = @OperationalStatus,
                SupportsContrast = @SupportsContrast,
                UpdUser = @UpdUser,
                UpdDate = @UpdDate
            WHERE EquipmentId = @EquipmentId
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, BuildParams(dto));
    }

    public void Delete(string equipmentId)
    {
        const string sql = """
            DELETE FROM BILRG_RadEquipment
            WHERE EquipmentId = @EquipmentId
            """;

        var dp = new DynamicParameters();
        dp.Add("@EquipmentId", equipmentId ?? string.Empty, DbType.AnsiString);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(sql, dp);
    }

    public bool IsUsedInJadwal(string equipmentId)
    {
        const string sql = """
            SELECT CASE WHEN EXISTS (
                SELECT 1
                FROM BILRG_RadJadwal
                WHERE EquipmentId = @EquipmentId
            ) THEN 1 ELSE 0 END
            """;

        var dp = new DynamicParameters();
        dp.Add("@EquipmentId", equipmentId ?? string.Empty, DbType.AnsiString);

        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.ExecuteScalar<int>(sql, dp) == 1;
    }

    private static DynamicParameters BuildParams(RadEquipmentDto dto)
    {
        var dp = new DynamicParameters();
        dp.Add("@EquipmentId", dto.EquipmentId ?? string.Empty, DbType.AnsiString);
        dp.Add("@EquipmentName", dto.EquipmentName ?? string.Empty, DbType.AnsiString);
        dp.Add("@Modality", dto.Modality ?? string.Empty, DbType.AnsiString);
        dp.Add("@RoomId", dto.RoomId ?? string.Empty, DbType.AnsiString);
        dp.Add("@RoomName", dto.RoomName ?? string.Empty, DbType.AnsiString);
        dp.Add("@IsActive", dto.IsActive, DbType.Boolean);
        dp.Add("@OperationalStatus", string.IsNullOrWhiteSpace(dto.OperationalStatus) ? "Active" : dto.OperationalStatus, DbType.AnsiString);
        dp.Add("@SupportsContrast", dto.SupportsContrast, DbType.Boolean);
        dp.Add("@CrtUser", dto.CrtUser ?? string.Empty, DbType.AnsiString);
        dp.Add("@CrtDate", dto.CrtDate ?? DefaultSqlDate, DbType.DateTime);
        dp.Add("@UpdUser", dto.UpdUser ?? string.Empty, DbType.AnsiString);
        dp.Add("@UpdDate", dto.UpdDate ?? DefaultSqlDate, DbType.DateTime);
        return dp;
    }

    internal static string[] ExpandModalityAliases(string modality)
    {
        var normalized = modality.Trim().ToUpperInvariant();
        return normalized switch
        {
            "MR" or "MRI" => ["MR", "MRI"],
            "US" or "USG" => ["US", "USG"],
            _ => [modality.Trim()]
        };
    }
}
