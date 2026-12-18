using System.Data.SqlClient;
using Bilreg.Application.ApotekContext.QueueFeature;
using Bilreg.Domain.ApotekContext.QueueFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;
using Nuna.Lib.PatternHelper;

namespace Bilreg.Infrastructure.ApotekContext.QueueFeature;

public record PharmacyWorkstationDto(
    string WorkstationId,
    string LayananId,
    int WorkstationType,
    string DisplayName,
    bool Active,
    string CrtUser,
    DateTime CrtDate,
    string UpdUser,
    DateTime UpdDate,
    string VodUser,
    DateTime VodDate);

public interface IPharmacyWorkstationDal :
    IInsert<PharmacyWorkstationDto>,
    IUpdate<PharmacyWorkstationDto>,
    IDelete<IPharmacyWorkstationKey>,
    IGetData<PharmacyWorkstationDto, IPharmacyWorkstationKey>
{
    IEnumerable<PharmacyWorkstationDto> ListData(string? layananId, int? workstationType, bool activeOnly);
    bool HasActiveCall(string workstationId);
}

public class PharmacyWorkstationDal : IPharmacyWorkstationDal
{
    private readonly DatabaseOptions _opt;

    public PharmacyWorkstationDal(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    public void Insert(PharmacyWorkstationDto model)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute("""
            INSERT INTO BILRG_AptWorkstation (
                WorkstationId, LayananId, WorkstationType, DisplayName, Active,
                CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate)
            VALUES (
                @WorkstationId, @LayananId, @WorkstationType, @DisplayName, @Active,
                @CrtUser, @CrtDate, @UpdUser, @UpdDate, @VodUser, @VodDate)
            """, model);
    }

    public void Update(PharmacyWorkstationDto model)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute("""
            UPDATE BILRG_AptWorkstation
            SET LayananId = @LayananId,
                WorkstationType = @WorkstationType,
                DisplayName = @DisplayName,
                Active = @Active,
                UpdUser = @UpdUser,
                UpdDate = @UpdDate,
                VodUser = @VodUser,
                VodDate = @VodDate
            WHERE WorkstationId = @WorkstationId
            """, model);
    }

    public void Delete(IPharmacyWorkstationKey key)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(
            "DELETE FROM BILRG_AptWorkstation WHERE WorkstationId = @WorkstationId",
            new { key.WorkstationId });
    }

    public PharmacyWorkstationDto GetData(IPharmacyWorkstationKey key)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.QueryFirstOrDefault<PharmacyWorkstationDto>(
            """
            SELECT WorkstationId, LayananId, WorkstationType, DisplayName, Active,
                   CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate
            FROM BILRG_AptWorkstation
            WHERE WorkstationId = @WorkstationId AND VodDate = '3000-01-01'
            """,
            new { key.WorkstationId })!;
    }

    public IEnumerable<PharmacyWorkstationDto> ListData(string? layananId, int? workstationType, bool activeOnly)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Query<PharmacyWorkstationDto>(
            """
            SELECT WorkstationId, LayananId, WorkstationType, DisplayName, Active,
                   CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate
            FROM BILRG_AptWorkstation
            WHERE VodDate = '3000-01-01'
              AND (@layananId IS NULL OR LayananId = @layananId)
              AND (@workstationType IS NULL OR WorkstationType = @workstationType)
              AND (@activeOnly = 0 OR Active = 1)
            ORDER BY LayananId, WorkstationType, WorkstationId
            """,
            new
            {
                layananId = string.IsNullOrWhiteSpace(layananId) ? null : layananId.Trim(),
                workstationType,
                activeOnly = activeOnly ? 1 : 0
            });
    }

    public bool HasActiveCall(string workstationId)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        var count = conn.ExecuteScalar<int>(
            """
            SELECT CASE
                WHEN EXISTS (
                    SELECT 1 FROM BILRG_AptWorkstationCall
                    WHERE WorkstationId = @workstationId AND IsActive = 1
                ) THEN 1
                ELSE 0
            END
            """,
            new { workstationId });
        return count == 1;
    }
}

public class PharmacyWorkstationRepo : IPharmacyWorkstationRepo
{
    private readonly IPharmacyWorkstationDal _dal;

    public PharmacyWorkstationRepo(IPharmacyWorkstationDal dal)
    {
        _dal = dal;
    }

    public void SaveChanges(PharmacyWorkstationModel model)
    {
        var existing = _dal.GetData(model);
        var now = DateTime.Now;

        if (existing is null)
        {
            var dto = new PharmacyWorkstationDto(
                model.WorkstationId,
                model.LayananId,
                (int)model.WorkstationType,
                model.DisplayName,
                model.Active,
                CrtUser: "SYSTEM",
                CrtDate: now,
                UpdUser: "SYSTEM",
                UpdDate: now,
                VodUser: "",
                VodDate: new DateTime(3000, 1, 1));
            _dal.Insert(dto);
        }
        else
        {
            var dto = existing with
            {
                LayananId = model.LayananId,
                WorkstationType = (int)model.WorkstationType,
                DisplayName = model.DisplayName,
                Active = model.Active,
                UpdUser = "SYSTEM",
                UpdDate = now
            };
            _dal.Update(dto);
        }
    }

    public void DeleteEntity(IPharmacyWorkstationKey key)
        => _dal.Delete(key);

    public MayBe<PharmacyWorkstationModel> LoadEntity(IPharmacyWorkstationKey key)
    {
        var dto = _dal.GetData(key);
        return dto is null ? MayBe<PharmacyWorkstationModel>.None : MayBe.From(ToModel(dto));
    }

    public IReadOnlyList<PharmacyWorkstationModel> ListData(
        string? layananId = null,
        WorkstationTypeEnum? workstationType = null,
        bool activeOnly = false)
        => _dal.ListData(layananId, workstationType.HasValue ? (int)workstationType.Value : null, activeOnly)
            .Select(ToModel)
            .ToList();

    public bool HasActiveCall(string workstationId)
        => _dal.HasActiveCall(workstationId);

    private static PharmacyWorkstationModel ToModel(PharmacyWorkstationDto dto)
        => PharmacyWorkstationModel.Rehydrate(
            dto.WorkstationId,
            dto.LayananId,
            (WorkstationTypeEnum)dto.WorkstationType,
            dto.DisplayName,
            dto.Active);
}
