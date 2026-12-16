namespace Bilreg.Application.Shared.ShiftFeature;

public interface IShiftDal
{
    IEnumerable<ShiftDto> ListAktif();
    IEnumerable<ShiftDto> ListData();
    ShiftDto? GetData(string kodeShift);
}
