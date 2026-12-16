using Ardalis.GuardClauses;
using MediatR;

namespace Bilreg.Application.Shared.ShiftFeature;

public record GetMasterShiftQuery() : IRequest<IEnumerable<ShiftDto>>;

public class GetMasterShiftHandler : IRequestHandler<GetMasterShiftQuery, IEnumerable<ShiftDto>>
{
    private readonly IShiftDal _shiftDal;

    public GetMasterShiftHandler(IShiftDal shiftDal)
    {
        _shiftDal = shiftDal;
    }

    public Task<IEnumerable<ShiftDto>> Handle(GetMasterShiftQuery request, CancellationToken cancellationToken)
    {
        Guard.Against.Null(request, nameof(request));
        var result = _shiftDal.ListAktif() ?? Enumerable.Empty<ShiftDto>();
        return Task.FromResult(result);
    }
}
