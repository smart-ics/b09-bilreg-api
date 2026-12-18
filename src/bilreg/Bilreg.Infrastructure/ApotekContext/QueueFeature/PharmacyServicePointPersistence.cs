using System.Data.SqlClient;
using Bilreg.Application.ApotekContext.QueueFeature;
using Bilreg.Domain.ApotekContext.QueueFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;
using Nuna.Lib.DataAccessHelper;
using Nuna.Lib.PatternHelper;

namespace Bilreg.Infrastructure.ApotekContext.QueueFeature;

public record PharmacyServicePointDto(
    string ServicePointId,
    string LayananId,
    string DisplayName,
    string QueuePrefix,
    int ServiceStage,
    int IntakeScope,
    bool Active,
    string CrtUser,
    DateTime CrtDate,
    string UpdUser,
    DateTime UpdDate,
    string VodUser,
    DateTime VodDate);

public interface IPharmacyServicePointDal :
    IInsert<PharmacyServicePointDto>,
    IUpdate<PharmacyServicePointDto>,
    IDelete<IPharmacyServicePointKey>,
    IGetData<PharmacyServicePointDto, IPharmacyServicePointKey>
{
    PharmacyServicePointDto? Get(string servicePointId);
    IEnumerable<PharmacyServicePointDto> ListData(string layananId, bool activeOnly);
    IEnumerable<PharmacyServicePointDto> ListAll(bool activeOnly);
    bool IsInUse(string servicePointId);
}

public class PharmacyServicePointDal : IPharmacyServicePointDal
{
    private readonly DatabaseOptions _opt;

    public PharmacyServicePointDal(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    public void Insert(PharmacyServicePointDto model)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute("""
            INSERT INTO BILRG_AptServicePoint (
                ServicePointId, LayananId, DisplayName, QueuePrefix, ServiceStage, IntakeScope, Active,
                CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate)
            VALUES (
                @ServicePointId, @LayananId, @DisplayName, @QueuePrefix, @ServiceStage, @IntakeScope, @Active,
                @CrtUser, @CrtDate, @UpdUser, @UpdDate, @VodUser, @VodDate)
            """, model);
    }

    public void Update(PharmacyServicePointDto model)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute("""
            UPDATE BILRG_AptServicePoint
            SET LayananId = @LayananId,
                DisplayName = @DisplayName,
                QueuePrefix = @QueuePrefix,
                ServiceStage = @ServiceStage,
                IntakeScope = @IntakeScope,
                Active = @Active,
                UpdUser = @UpdUser,
                UpdDate = @UpdDate,
                VodUser = @VodUser,
                VodDate = @VodDate
            WHERE ServicePointId = @ServicePointId
            """, model);
    }

    public void Delete(IPharmacyServicePointKey key)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Execute(
            "DELETE FROM BILRG_AptServicePoint WHERE ServicePointId = @ServicePointId",
            new { key.ServicePointId });
    }

    public PharmacyServicePointDto GetData(IPharmacyServicePointKey key)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.QueryFirstOrDefault<PharmacyServicePointDto>(
            """
            SELECT ServicePointId, LayananId, DisplayName, QueuePrefix, ServiceStage, IntakeScope, Active,
                   CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate
            FROM BILRG_AptServicePoint
            WHERE ServicePointId = @ServicePointId AND VodDate = '3000-01-01'
            """,
            new { key.ServicePointId })!;
    }

    public PharmacyServicePointDto? Get(string servicePointId)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.QueryFirstOrDefault<PharmacyServicePointDto>(
            """
            SELECT ServicePointId, LayananId, DisplayName, QueuePrefix, ServiceStage, IntakeScope, Active,
                   CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate
            FROM BILRG_AptServicePoint
            WHERE ServicePointId = @servicePointId AND VodDate = '3000-01-01'
            """,
            new { servicePointId });
    }

    public IEnumerable<PharmacyServicePointDto> ListData(string layananId, bool activeOnly)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        var sql = activeOnly
            ? """
              SELECT ServicePointId, LayananId, DisplayName, QueuePrefix, ServiceStage, IntakeScope, Active,
                     CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate
              FROM BILRG_AptServicePoint
              WHERE LayananId = @layananId AND Active = 1 AND VodDate = '3000-01-01'
              ORDER BY ServiceStage, ServicePointId
              """
            : """
              SELECT ServicePointId, LayananId, DisplayName, QueuePrefix, ServiceStage, IntakeScope, Active,
                     CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate
              FROM BILRG_AptServicePoint
              WHERE LayananId = @layananId AND VodDate = '3000-01-01'
              ORDER BY ServiceStage, ServicePointId
              """;
        return conn.Query<PharmacyServicePointDto>(sql, new { layananId });
    }

    public IEnumerable<PharmacyServicePointDto> ListAll(bool activeOnly)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        var sql = activeOnly
            ? """
              SELECT ServicePointId, LayananId, DisplayName, QueuePrefix, ServiceStage, IntakeScope, Active,
                     CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate
              FROM BILRG_AptServicePoint
              WHERE Active = 1 AND VodDate = '3000-01-01'
              ORDER BY LayananId, ServiceStage, ServicePointId
              """
            : """
              SELECT ServicePointId, LayananId, DisplayName, QueuePrefix, ServiceStage, IntakeScope, Active,
                     CrtUser, CrtDate, UpdUser, UpdDate, VodUser, VodDate
              FROM BILRG_AptServicePoint
              WHERE VodDate = '3000-01-01'
              ORDER BY LayananId, ServiceStage, ServicePointId
              """;
        return conn.Query<PharmacyServicePointDto>(sql);
    }

    public bool IsInUse(string servicePointId)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        var count = conn.ExecuteScalar<int>(
            """
            SELECT CASE
                WHEN EXISTS (SELECT 1 FROM BILRG_AptServicePointWorkstation WHERE ServicePointId = @servicePointId) THEN 1
                WHEN EXISTS (SELECT 1 FROM BILRG_AptQueueEntry WHERE ServicePointId = @servicePointId) THEN 1
                ELSE 0
            END
            """,
            new { servicePointId });
        return count == 1;
    }
}

public class PharmacyServicePointRepo : IPharmacyServicePointRepo
{
    private readonly IPharmacyServicePointDal _dal;

    public PharmacyServicePointRepo(IPharmacyServicePointDal dal)
    {
        _dal = dal;
    }

    public void SaveChanges(PharmacyServicePointModel model)
    {
        var existing = _dal.GetData(model);
        var now = DateTime.Now;

        if (existing is null)
        {
            var dto = new PharmacyServicePointDto(
                model.ServicePointId,
                model.LayananId,
                model.DisplayName,
                model.QueuePrefix,
                (int)model.ServiceStage,
                (int)model.IntakeScope,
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
                DisplayName = model.DisplayName,
                QueuePrefix = model.QueuePrefix,
                ServiceStage = (int)model.ServiceStage,
                IntakeScope = (int)model.IntakeScope,
                Active = model.Active,
                UpdUser = "SYSTEM",
                UpdDate = now
            };
            _dal.Update(dto);
        }
    }

    public void DeleteEntity(IPharmacyServicePointKey key)
        => _dal.Delete(key);

    public MayBe<PharmacyServicePointModel> LoadEntity(IPharmacyServicePointKey key)
    {
        var dto = _dal.GetData(key);
        return dto is null ? MayBe<PharmacyServicePointModel>.None : MayBe.From(ToModel(dto));
    }

    public IReadOnlyList<PharmacyServicePointModel> ListData(string layananId, bool activeOnly = false)
        => _dal.ListData(layananId, activeOnly).Select(ToModel).ToList();

    public IReadOnlyList<PharmacyServicePointModel> ListAll(bool activeOnly = false)
        => _dal.ListAll(activeOnly).Select(ToModel).ToList();

    public bool IsInUse(string servicePointId)
        => _dal.IsInUse(servicePointId);

    private static PharmacyServicePointModel ToModel(PharmacyServicePointDto dto)
        => PharmacyServicePointModel.Rehydrate(
            dto.ServicePointId,
            dto.LayananId,
            dto.DisplayName,
            dto.QueuePrefix,
            (ServiceStageEnum)dto.ServiceStage,
            (IntakeScopeEnum)dto.IntakeScope,
            dto.Active);
}
