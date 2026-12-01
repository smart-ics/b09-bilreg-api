namespace Bilreg.Application.BrmContext.BrmMasterFeature;

/// <summary>
/// Hasil standar panggilan gateway integrasi BRM ke EMR25 API.
/// </summary>
public record BrmGatewayResult<T>
{
    public bool Success { get; init; }
    public int StatusCode { get; init; }
    public string? ErrorMessage { get; init; }
    public T? Data { get; init; }

    public static BrmGatewayResult<T> Ok(T data) => new()
    {
        Success = true,
        StatusCode = 200,
        Data = data
    };

    public static BrmGatewayResult<T> Fail(int statusCode, string errorMessage) => new()
    {
        Success = false,
        StatusCode = statusCode,
        ErrorMessage = errorMessage
    };
}

public record BrmSearchKeywordRequest(string Keyword);

public record BrmIcd10Dto
{
    public string IcdXId { get; init; } = string.Empty;
    public string DtdId { get; init; } = string.Empty;
    public string KeteranganIcd { get; init; } = string.Empty;
    public string KeteranganDtd { get; init; } = string.Empty;
    public int IcdTypeId { get; init; }
    public int IcdType { get; init; }
    public string IcdTypeName { get; init; } = string.Empty;
}

public record BrmIcd9CmDto
{
    public string Icd9CmId { get; init; } = string.Empty;
    public string Icd9CmName { get; init; } = string.Empty;
    public string Icd9CmNote { get; init; } = string.Empty;
}

public record BrmKeadaanKeluarDkDto
{
    public string KeadaanKeluarDkId { get; init; } = string.Empty;
    public string KeadaanKeluarDkName { get; init; } = string.Empty;
}

public record BrmCaraKeluarDkDto
{
    public string CaraKeluarDkId { get; init; } = string.Empty;
    public string CaraKeluarDkName { get; init; } = string.Empty;
}

public record BrmTempatLahirDkDto
{
    public string TempatLahirDkId { get; init; } = string.Empty;
    public string TempatLahirDkName { get; init; } = string.Empty;
}

public record BrmSebabMatiDto
{
    public string SebabMatiId { get; init; } = string.Empty;
    public string SebabMatiName { get; init; } = string.Empty;
}

public record BrmAlasanPulangPaksaDto
{
    public string AlasanPulangPaksaId { get; init; } = string.Empty;
    public string AlasanPulangPaksaName { get; init; } = string.Empty;
}

public record BrmCaraLahirDkDto
{
    public string CaraLahirDkId { get; init; } = string.Empty;
    public string CaraLahirDkName { get; init; } = string.Empty;
}

public record BrmPembantuPersalinanDkDto
{
    public string PembantuPersalinanDkId { get; init; } = string.Empty;
    public string PembantuPersalinanDkName { get; init; } = string.Empty;
}

public record BrmSebabAbortusDkDto
{
    public string SebabAbortusDkId { get; init; } = string.Empty;
    public string SebabAbortusDkName { get; init; } = string.Empty;
}

public record BrmKeadaanLahirDkDto
{
    public string KeadaanLahirDkId { get; init; } = string.Empty;
    public string KeadaanLahirDkName { get; init; } = string.Empty;
}

public record BrmJenisLahirKembarDkDto
{
    public string JenisLahirKembarDkId { get; init; } = string.Empty;
    public string JenisLahirKembarDkName { get; init; } = string.Empty;
}

public record BrmPeriodeBayiMatiDkDto
{
    public string PeriodeBayiMatiDkId { get; init; } = string.Empty;
    public string PeriodeBayiMatiDkName { get; init; } = string.Empty;
}

public record BrmInfectiousDto
{
    public string InfectiousId { get; init; } = string.Empty;
    public string InfectiousName { get; init; } = string.Empty;
    public string ColorCode { get; init; } = string.Empty;
}

public record BrmIcdDetailSiteDto
{
    public string DetailSiteId { get; init; } = string.Empty;
    public string OptionId { get; init; } = string.Empty;
    public int DetailSiteNo { get; init; }
    public string Description { get; init; } = string.Empty;
}

public record BrmIcdDetailNeoplasmaDto
{
    public string NeoplasmaId { get; init; } = string.Empty;
    public string NeoplasmaName { get; init; } = string.Empty;
    public string NeoplasmaGroup { get; init; } = string.Empty;
}

public record BrmJenisLayananNonInapDto
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
}

public record BrmLayananDkRanapDto
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
}

public record BrmSnomedBodySiteDto
{
    public string SnomedCtId { get; init; } = string.Empty;
    public string SnomedCtName { get; init; } = string.Empty;
    public string SnomedCtProcCatId { get; init; } = string.Empty;
}

public record BrmSnomedProcedureCategoryDto
{
    public string SnomedCtProcCatId { get; init; } = string.Empty;
    public string SnomedCtProcCatName { get; init; } = string.Empty;
}

public record BrmEocTypeDto
{
    public string EocTypeId { get; init; } = string.Empty;
    public string EocTypeName { get; init; } = string.Empty;
}
