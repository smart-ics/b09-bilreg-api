using Bilreg.Domain.ApotekContext.TelaahResepFeature;
using Nuna.Lib.DataAccessHelper;
using Nuna.Lib.PatternHelper;

namespace Bilreg.Application.ApotekContext.TelaahResepFeature;

public interface ITelaahResepRepo :
    ISaveChange<TelaahResepModel>,
    ILoadEntity<TelaahResepModel, ITelaahResepKey>
{
    MayBe<TelaahResepModel> LoadByResep(string resepId);
    MayBe<TelaahResepModel> LoadByResepKerja(string resepKerjaId);

    IReadOnlyDictionary<string, TelaahResepModel> LoadByReseps(IEnumerable<string> resepIds)
    {
        var map = new Dictionary<string, TelaahResepModel>(StringComparer.OrdinalIgnoreCase);
        foreach (var id in resepIds.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var opt = LoadByResep(id);
            if (opt.HasValue)
                map[id] = opt.Value;
        }
        return map;
    }
}
