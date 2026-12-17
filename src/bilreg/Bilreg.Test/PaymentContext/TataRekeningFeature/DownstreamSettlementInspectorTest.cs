using Bilreg.Infrastructure.PaymentContext.TataRekeningFeature;
using Dapper;
using FluentAssertions;

namespace Bilreg.Test.PaymentContext.TataRekeningFeature;

public class DownstreamSettlementInspectorTest
{
    [Fact]
    public void HasApprovedAllocation_AlwaysReturnsFalse_SoInternalRoRowsDoNotBlock()
    {
        var sut = new DownstreamSettlementInspector((_, _) => 99);

        sut.HasApprovedAllocation("RG26010001").Should().BeFalse();
    }

    [Fact]
    public void HasCashierSettlement_ChecksNonRoSettlementRows()
    {
        string? capturedSql = null;
        DynamicParameters? capturedParams = null;

        var sut = new DownstreamSettlementInspector((sql, dp) =>
        {
            capturedSql = sql;
            capturedParams = dp;
            return 1;
        });

        var result = sut.HasCashierSettlement("RG26010001");

        result.Should().BeTrue();
        capturedSql.Should().Contain("ta_trs_billing2");
        capturedSql.Should().Contain("LEFT(aa.fs_kd_trs_bayar, 2) <> 'RO'");
        capturedParams!.Get<string>("@fs_kd_reg").Should().Be("RG26010001");
    }

    [Fact]
    public void HasFinanceDownstreamProcessing_WhenActiveRoReceivableProcessed_ReturnsTrue()
    {
        string? capturedSql = null;
        DynamicParameters? capturedParams = null;

        var sut = new DownstreamSettlementInspector((sql, dp) =>
        {
            capturedSql = sql;
            capturedParams = dp;
            return 1;
        });

        var result = sut.HasFinanceDownstreamProcessing("RG26010001");

        result.Should().BeTrue();
        capturedParams!.Get<string>("@fs_kd_jurnal_buat").Should().Be("RO26010001");
        capturedSql.Should().Contain("t_bp_piutang_hdr");
        capturedSql.Should().Contain("hdr.fd_tgl_void = '3000-01-01'");
        capturedSql.Should().Contain("hdr.fs_kd_bart_aktif <> ''");
        capturedSql.Should().Contain("hdr.fs_kd_angsur_aktif <> ''");
        capturedSql.Should().Contain("hdr.fd_tgl_kirim <> '3000-01-01'");
        capturedSql.Should().Contain("hdr.fd_tgl_terima <> '3000-01-01'");
        capturedSql.Should().Contain("hdr.fd_tgl_tagih <> '3000-01-01'");
        capturedSql.Should().Contain("t_bp_piutang_dtl");
        capturedSql.Should().Contain("dtl.fs_kd_piutang = hdr.fs_kd_piutang");
        capturedSql.Should().Contain("dtl.fs_kd_jurnal_lunas <> ''");
    }

    [Fact]
    public void HasFinanceDownstreamProcessing_WhenNoDownstreamProcessing_ReturnsFalse()
    {
        var sut = new DownstreamSettlementInspector((_, _) => 0);

        sut.HasFinanceDownstreamProcessing("RG26010001").Should().BeFalse();
    }
}
