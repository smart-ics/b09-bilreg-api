using Ardalis.GuardClauses;
using Bilreg.Domain.AccountingContext.UnitFeature;
using Nuna.Lib.AutoNumberHelper;

namespace Bilreg.Domain.AdmisiContext.LayananFeature;

public record LayananType : ILayananKey
{
    #region CREATION
    public LayananType(string layananId, string layananName, bool isAKtif,
        InstalasiReff instalasi, LayananDkReff layananDk, 
        TipeLayananDkType tipeLayananDk, InstalasiDkType instalasiDk, 
        UnitReff unitPcc, PoliBpjsReff layananBpjs)
    {
        LayananId = layananId;
        LayananName = layananName;
        IsAktif = isAKtif;
        Instalasi = instalasi;
        LayananDk = layananDk;
        TipeLayananDk = tipeLayananDk;
        InstalasiDk = instalasiDk;
        UnitPcc = unitPcc;
        PoliBpjs = layananBpjs;
    }
    public static LayananType Default => new("-", "-", true,
        InstalasiType.Default.ToReff(), LayananDkType.Default.ToReff(), 
        TipeLayananDkType.Default, InstalasiDkType.Default,
        UnitType.Default.ToReff(), new PoliBpjsReff("-", "-"));

    public static LayananType Create(string layananName, InstalasiType instalasi, LayananDkReff layananDk,
        TipeLayananDkType tipeLayananDk, UnitReff unitPcc, PoliBpjsReff layananBpjs)
    {
        var id = NunaId.New("LYN");
        var result = new LayananType(id, layananName, true, instalasi.ToReff(), 
            layananDk, tipeLayananDk, instalasi.InstalasiDk, unitPcc, layananBpjs);
        return  result;
    }
    public static ILayananKey Key(string id) => Default with { LayananId = id };
    #endregion
    
    #region PROPERTIES
    public string LayananId { get; init; }
    public string LayananName { get; init; }
    public bool IsAktif { get; init; }
    
    public InstalasiReff Instalasi { get; init; }
    public LayananDkReff LayananDk { get; init; }
    public TipeLayananDkType TipeLayananDk { get; init; }
    public InstalasiDkType InstalasiDk { get; init; }
    public UnitReff UnitPcc { get; init; }
    public PoliBpjsReff PoliBpjs { get; init;  }
    public string DokterId { get; init; } = string.Empty;
    public string DokterName { get; init; } = string.Empty;
    
    #endregion
    
    public LayananReff ToReff() => new(LayananId, LayananName);
}

public interface ILayananKey
{
    string LayananId {get;}
}

public record LayananReff(string LayananId, string LayananName) : ILayananKey
{
    public static LayananReff Default => new("-", "-");
}

public record PoliBpjsReff(string PoliBpjsId, string PoliBpjsName);