using Bilreg.Infrastructure.InventoryContext.OpnameFeature.Services;
using FluentAssertions;
using Xunit;

namespace Bilreg.Test.InventoryContext.OpnameFeature;

public class OpnameItemInfoProviderTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void GetHpp_WhenBrgIdIsNullOrWhitespace_ReturnsZero(string? brgId)
    {
        // Arrange
        var provider = new OpnameItemInfoProvider(
            (b, _) => 5000m,
            (b, _) => "TAB");

        // Act
        var result = provider.GetHpp(brgId!);

        // Assert
        result.Should().Be(0m);
    }

    [Fact]
    public void GetHpp_WhenBrgIdIsValid_ReturnsExecutedHpp()
    {
        // Arrange
        const string brgId = "BRG-001";
        const decimal expectedHpp = 12500.50m;
        string? capturedBrgId = null;

        var provider = new OpnameItemInfoProvider(
            (b, _) =>
            {
                capturedBrgId = b;
                return expectedHpp;
            },
            (b, _) => "TAB");

        // Act
        var result = provider.GetHpp(brgId);

        // Assert
        result.Should().Be(expectedHpp);
        capturedBrgId.Should().Be(brgId);
    }

    [Fact]
    public void GetHpp_WhenExecutorReturnsNull_ReturnsZero()
    {
        // Arrange
        var provider = new OpnameItemInfoProvider(
            (b, _) => null,
            (b, _) => "TAB");

        // Act
        var result = provider.GetHpp("BRG-UNKNOWN");

        // Assert
        result.Should().Be(0m);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void GetBaseSatuan_WhenBrgIdIsNullOrWhitespace_ReturnsEmptyString(string? brgId)
    {
        // Arrange
        var provider = new OpnameItemInfoProvider(
            (b, _) => 5000m,
            (b, _) => "TAB");

        // Act
        var result = provider.GetBaseSatuan(brgId!);

        // Assert
        result.Should().BeEmpty();
    }

    [Fact]
    public void GetBaseSatuan_WhenBrgIdIsValid_ReturnsExecutedSatuan()
    {
        // Arrange
        const string brgId = "BRG-002";
        const string expectedSatuan = "BOT";
        string? capturedBrgId = null;

        var provider = new OpnameItemInfoProvider(
            (b, _) => 1000m,
            (b, _) =>
            {
                capturedBrgId = b;
                return expectedSatuan;
            });

        // Act
        var result = provider.GetBaseSatuan(brgId);

        // Assert
        result.Should().Be(expectedSatuan);
        capturedBrgId.Should().Be(brgId);
    }

    [Fact]
    public void GetBaseSatuan_WhenExecutorReturnsNull_ReturnsEmptyString()
    {
        // Arrange
        var provider = new OpnameItemInfoProvider(
            (b, _) => 1000m,
            (b, _) => null);

        // Act
        var result = provider.GetBaseSatuan("BRG-UNKNOWN");

        // Assert
        result.Should().BeEmpty();
    }

    [Fact]
    public void GetHpp_WhenTbStokHasPositiveHpp_QueriesTbStokOnlyWithoutFallback()
    {
        // Arrange
        var executedSqls = new List<string>();
        var provider = new OpnameItemInfoProvider((sql, _) =>
        {
            executedSqls.Add(sql);
            return sql.Contains("FROM tb_stok", StringComparison.OrdinalIgnoreCase)
                ? 15000m
                : 9000m;
        });

        // Act
        var result = provider.GetHpp("BRG-001");

        // Assert
        result.Should().Be(15000m);
        executedSqls.Should().HaveCount(1);
        executedSqls[0].Should().Contain("FROM tb_stok");
        executedSqls[0].Should().Contain("WHERE fs_kd_barang = @BrgId AND fn_hpp > 0");
        executedSqls[0].Should().Contain("ORDER BY fd_tgl_mutasi DESC, fs_jam_mutasi DESC");
        executedSqls.Should().NotContain(s => s.Contains("BILRG_Stok", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void GetHpp_WhenTbStokHasNoPositiveHpp_FallsBackToTbBukuWithoutBilrgStokBatch()
    {
        // Arrange
        var executedSqls = new List<string>();
        var provider = new OpnameItemInfoProvider((sql, _) =>
        {
            executedSqls.Add(sql);
            return sql.Contains("FROM tb_buku", StringComparison.OrdinalIgnoreCase)
                ? 11250m
                : null;
        });

        // Act
        var result = provider.GetHpp("BRG-002");

        // Assert
        result.Should().Be(11250m);
        executedSqls.Should().HaveCount(2);
        executedSqls[0].Should().Contain("FROM tb_stok");
        executedSqls[1].Should().Contain("FROM tb_buku");
        executedSqls[1].Should().Contain("WHERE fs_kd_barang = @BrgId AND fn_hpp > 0");
        executedSqls[1].Should().Contain("ORDER BY fd_tgl_jam_mutasi DESC, fs_kd_trs DESC");
        executedSqls.Should().NotContain(s => s.Contains("BILRG_Stok", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void GetHpp_WhenNeitherTbStokNorTbBukuHasPositiveHpp_ReturnsZero()
    {
        // Arrange
        var executedSqls = new List<string>();
        var provider = new OpnameItemInfoProvider((sql, _) =>
        {
            executedSqls.Add(sql);
            return null;
        });

        // Act
        var result = provider.GetHpp("BRG-UNKNOWN");

        // Assert
        result.Should().Be(0m);
        executedSqls.Should().HaveCount(2);
        executedSqls[0].Should().Contain("FROM tb_stok");
        executedSqls[1].Should().Contain("FROM tb_buku");
    }

    [Fact]
    public void GetHpp_TrimsBrgIdBeforeQueryingLegacyTables()
    {
        // Arrange
        string? capturedBrgId = null;
        var provider = new OpnameItemInfoProvider((_, param) =>
        {
            capturedBrgId = param?.GetType().GetProperty("BrgId")?.GetValue(param) as string;
            return 8500m;
        });

        // Act
        var result = provider.GetHpp("  BRG-003  ");

        // Assert
        result.Should().Be(8500m);
        capturedBrgId.Should().Be("BRG-003");
    }

    [Fact]
    public void LegacySqlQueries_ShouldNotReferenceBilrgStokTables()
    {
        OpnameItemInfoProvider.SqlTbStokHpp.Should().NotContain("BILRG_Stok");
        OpnameItemInfoProvider.SqlTbBukuHpp.Should().NotContain("BILRG_Stok");
    }
}
