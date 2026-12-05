using Bilreg.Domain.AdmisiContext.JaminanFeature;
using Bilreg.Infrastructure.AdmisiContext.JaminanFeature;
using FluentAssertions;
using Xunit;

namespace Bilreg.Test.AdmisiContext.JaminanFeature;

public class PolisCoverDtoTest
{
    private static PolisCoverDto CreateDto(string statusCode) => new(
        fs_kd_polis: "POL001",
        fs_mr: "MR001",
        fs_kd_status: statusCode,
        fs_nm_pasien: "Pasien Uji",
        fd_tgl_lahir: "1990-05-10",
        fs_jns_kelamin: "L"
    );

    [Theory]
    [InlineData("P", "P", "Peserta")]
    [InlineData("p", "P", "Peserta")]
    [InlineData("S", "S", "Suami")]
    [InlineData("I", "I", "Istri")]
    [InlineData("A", "A", "Anak")]
    [InlineData("O", "O", "Orang Tua")]
    [InlineData("X", "X", "Lainnya")]
    [InlineData("", "", "Lainnya")]
    [InlineData(" ", "", "Lainnya")]
    [InlineData(null, "", "Lainnya")]
    [InlineData("C", "C", "Lainnya")]
    [InlineData("0", "0", "Lainnya")]
    public void GivenPolisCoverDtoWithStandardOrLegacyStatus_WhenToModel_ThenMapsStatusSafely(
        string? statusCode, string expectedCode, string expectedDesc)
    {
        // Arrange
        var dto = CreateDto(statusCode!);

        // Act
        var model = dto.ToModel();

        // Assert
        model.PolisId.Should().Be("POL001");
        model.Pasien.PasienId.Should().Be("MR001");
        model.Status.StatusCode.Should().Be(expectedCode);
        model.Status.StatusDesc.Should().Be(expectedDesc);
    }
}
