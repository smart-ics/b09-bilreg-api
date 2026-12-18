using System.Data.SqlClient;
using Bilreg.Application.ApotekContext.QueueFeature;
using Bilreg.Domain.ApotekContext.QueueFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using Microsoft.Extensions.Options;

namespace Bilreg.Infrastructure.ApotekContext.QueueFeature;

public record ServicePointWorkstationDto(
    string ServicePointId,
    string WorkstationId,
    int SortOrder,
    string CrtUser,
    DateTime CrtDate);

public interface IServicePointWorkstationDal
{
    IEnumerable<ServicePointWorkstationDto> ListByWorkstation(string workstationId);
    IEnumerable<ServicePointWorkstationDto> ListByServicePoint(string servicePointId);
    void ReplaceByWorkstation(string workstationId, IEnumerable<ServicePointWorkstationDto> items);
}

public class ServicePointWorkstationDal : IServicePointWorkstationDal
{
    private readonly DatabaseOptions _opt;

    public ServicePointWorkstationDal(IOptions<DatabaseOptions> opt)
    {
        _opt = opt.Value;
    }

    public IEnumerable<ServicePointWorkstationDto> ListByWorkstation(string workstationId)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Query<ServicePointWorkstationDto>(
            """
            SELECT ServicePointId, WorkstationId, SortOrder, CrtUser, CrtDate
            FROM BILRG_AptServicePointWorkstation
            WHERE WorkstationId = @workstationId
            ORDER BY SortOrder ASC, ServicePointId ASC
            """,
            new { workstationId });
    }

    public IEnumerable<ServicePointWorkstationDto> ListByServicePoint(string servicePointId)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        return conn.Query<ServicePointWorkstationDto>(
            """
            SELECT ServicePointId, WorkstationId, SortOrder, CrtUser, CrtDate
            FROM BILRG_AptServicePointWorkstation
            WHERE ServicePointId = @servicePointId
            ORDER BY SortOrder ASC, WorkstationId ASC
            """,
            new { servicePointId });
    }

    public void ReplaceByWorkstation(string workstationId, IEnumerable<ServicePointWorkstationDto> items)
    {
        using var conn = new SqlConnection(ConnStringHelper.Get(_opt));
        conn.Open();
        using var tx = conn.BeginTransaction();
        try
        {
            conn.Execute(
                "DELETE FROM BILRG_AptServicePointWorkstation WHERE WorkstationId = @workstationId",
                new { workstationId },
                tx);

            foreach (var item in items)
            {
                conn.Execute(
                    """
                    INSERT INTO BILRG_AptServicePointWorkstation (
                        ServicePointId, WorkstationId, SortOrder, CrtUser, CrtDate)
                    VALUES (@ServicePointId, @WorkstationId, @SortOrder, @CrtUser, @CrtDate)
                    """,
                    item,
                    tx);
            }

            tx.Commit();
        }
        catch
        {
            tx.Rollback();
            throw;
        }
    }
}

public class ServicePointWorkstationRepo : IServicePointWorkstationRepo
{
    private readonly IServicePointWorkstationDal _dal;

    public ServicePointWorkstationRepo(IServicePointWorkstationDal dal)
    {
        _dal = dal;
    }

    public IReadOnlyList<ServicePointWorkstationModel> ListByWorkstation(string workstationId)
        => _dal.ListByWorkstation(workstationId)
            .Select(ToModel)
            .ToList();

    public IReadOnlyList<ServicePointWorkstationModel> ListByServicePoint(string servicePointId)
        => _dal.ListByServicePoint(servicePointId)
            .Select(ToModel)
            .ToList();

    public void ReplaceByWorkstation(string workstationId, IReadOnlyList<ServicePointWorkstationModel> items)
    {
        var dtos = items.Select(x => new ServicePointWorkstationDto(
            x.ServicePointId,
            x.WorkstationId,
            x.SortOrder,
            x.CrtUser,
            x.CrtDate));
        _dal.ReplaceByWorkstation(workstationId, dtos);
    }

    private static ServicePointWorkstationModel ToModel(ServicePointWorkstationDto dto)
        => ServicePointWorkstationModel.Rehydrate(
            dto.ServicePointId,
            dto.WorkstationId,
            dto.SortOrder,
            dto.CrtUser,
            dto.CrtDate);
}
