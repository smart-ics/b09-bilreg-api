using Bilreg.Application.AdmisiContext.JadwalPraktekFeature;
using Bilreg.Application.AdmisiContext.JaminanFeature;
using Bilreg.Domain.AdmisiContext.AntrianFeature;
using Bilreg.Domain.AdmisiContext.JadwalPraktekFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Nuna.Lib.PatternHelper;
using System.Text.RegularExpressions;

namespace Bilreg.Application.AdmisiContext.AntrianFeature;

public interface IAntrianMapWithRegResolver : INunaResolver<(AntrianMapModel, AntrianMapDetilModel), JadwalPraktekType, DateOnly, RegModel>
{
    Result<(AntrianMapModel, AntrianMapDetilModel)> Resolve(
        JadwalPraktekType jadwal,
        DateOnly tgl,
        RegModel reg,
        IReadOnlyCollection<int>? occupiedSessionNumbers);
} 

public class AntrianMapWithRegResolver :  IAntrianMapWithRegResolver
{
    private readonly IAntrianMapRepo _antrianMapRepo;
    private readonly IGetGrupJaminanJetliService _getGrupJaminanJetliService;
    private readonly IJadwalPraktekFeatureResolver _featureResolver;

    public AntrianMapWithRegResolver(IAntrianMapRepo antrianMapRepo, 
        IGetGrupJaminanJetliService getGrupJaminanJetliService,
        IJadwalPraktekFeatureResolver featureResolver)
    {
        _antrianMapRepo = antrianMapRepo;
        _getGrupJaminanJetliService = getGrupJaminanJetliService;
        _featureResolver = featureResolver;
    }

    public Result<(AntrianMapModel, AntrianMapDetilModel)> Resolve(JadwalPraktekType jadwal, DateOnly tgl, RegModel reg)
        => Resolve(jadwal, tgl, reg, occupiedSessionNumbers: null);

    public Result<(AntrianMapModel, AntrianMapDetilModel)> Resolve(
        JadwalPraktekType jadwal,
        DateOnly tgl,
        RegModel reg,
        IReadOnlyCollection<int>? occupiedSessionNumbers)
    {
        var occupied = occupiedSessionNumbers is { Count: > 0 }
            ? new HashSet<int>(occupiedSessionNumbers)
            : null;
        bool IsAvailableSlot(AntrianMapDetilModel slot)
            => slot.IsFreeSlot() && (occupied is null || !occupied.Contains(slot.NoUrut));

        var antrianMap = _antrianMapRepo.Find(jadwal, tgl)
            .Match(
                onSome: x => x,
                onNone: () => _featureResolver.UseResolver
                    ? AntrianMapModel.CreateFromEffective(
                        _featureResolver.Resolve(new JadwalPraktekResolveRequest(
                            tgl,
                            PpaType.Key(jadwal.Dokter.PpaId),
                            jadwal.JamMulai,
                            new JadwalPraktekResolveOptions(AllowSynthetic: true))),
                        tgl,
                        seedMap: false)
                    : AntrianMapModel.CreateFromJadwal(jadwal, tgl, seedMap: false)
            );

        if (!antrianMap.ListMap.Any())
        {
            var listDetilDb = _antrianMapRepo.ListDetil(jadwal, tgl)?.ToList() ?? [];
            if (listDetilDb.Count > 0)
                antrianMap.AttachDetil(listDetilDb);
        }
        
        if (!antrianMap.ListMap.Any())
            antrianMap.SeedingMap();

        // 0. IDEMPOTENCY GUARD: Jika nomor registrasi sudah memiliki slot di map ini
        var existingSlot = antrianMap.ListMap.FirstOrDefault(x => x.ReffId == reg.RegId);
        if (existingSlot is not null && (occupied is null || !occupied.Contains(existingSlot.NoUrut)))
        {
            existingSlot.SetPasien(reg.Pasien.PasienName, reg.Pasien.PasienId, reg.RegId);
            return Result<(AntrianMapModel, AntrianMapDetilModel)>.Success((antrianMap, existingSlot));
        }

        var req = new GetGrupJaminanJetliRequest(reg.TipeJaminan);
        var grupJmnResp = _getGrupJaminanJetliService.Execute(req);
        var flag = grupJmnResp.GroupJaminanId == "JKN" ? "BPJS" : "UMUM";
        
        // 1. FLAG spesifik Jaminan
        var emptyMap = antrianMap.ListMap
            .Where(x => x.Flag == flag)
            .Where(IsAvailableSlot)
            .OrderBy(x => x.NoUrut)
            .FirstOrDefault();
        
        // 2. STRICT TIME - regex HH:mm
        emptyMap ??= antrianMap.ListMap
            .Where(x => Regex.IsMatch(x.Flag, @"^\d{2}:\d{2}$")) // 08:00,09:00... 
            .Where(IsAvailableSlot) 
            .OrderBy(x => x.NoUrut)
            .FirstOrDefault();

        // 3. AUTO overflow
        emptyMap = emptyMap ??
                   antrianMap.ListMap
                       .Where(x => x.Flag == "AUTO")
                       .Where(IsAvailableSlot)
                       .OrderBy(x => x.NoUrut)
                       .FirstOrDefault();
        
        AntrianMapDetilModel newDetil;
        if (emptyMap is null)
        {
            newDetil = antrianMap.AddAuto(reg, occupied);
        }
        else
        {
            emptyMap.SetPasien(reg.Pasien.PasienName, reg.Pasien.PasienId, reg.RegId);
            newDetil = emptyMap;
        }
        return Result<(AntrianMapModel, AntrianMapDetilModel)>.Success((antrianMap, newDetil));
    }

}

public interface INunaResolver<TOut, in TIn1, in TIn2>
{
     Result<TOut> Resolve(TIn1 in1, TIn2 in2);
}

public interface INunaResolver<TOut, in TIn1, in TIn2, in TIn3>
{
    Result<TOut> Resolve(TIn1 in1, TIn2 in2, TIn3 in3);
}

public interface INunaResolver<TOut, in TIn1, in TIn2, in TIn3, in TIn4>
{
    Result<TOut> Resolve(TIn1 in1, TIn2 in2, TIn3 in3, TIn4 in4);
}
