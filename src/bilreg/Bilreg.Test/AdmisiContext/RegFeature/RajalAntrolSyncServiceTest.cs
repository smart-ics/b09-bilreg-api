using Bilreg.Application.AdmisiContext.JaminanFeature;
using Bilreg.Application.AdmisiContext.RegFeature;
using Bilreg.Domain.AdmisiContext.JaminanFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.AdmisiContext.RujukanFeature;
using Bilreg.Domain.BedUsageContext.WardFeature;
using Bilreg.Domain.ChargeContext.TarifFeature;
using Bilreg.Domain.PasienContext.DemografiFeature;
using Bilreg.Domain.PasienContext.PasienFeature;
using Bilreg.Domain.PasienContext.StatusSosialFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace Bilreg.Test.AdmisiContext.RegFeature;

public class RajalAntrolSyncServiceTest
{
    private readonly Mock<IAntrolJetliService> _antrolService = new();
    private readonly Mock<IGetGrupJaminanJetliService> _grupJaminanService = new();
    private readonly Mock<ILogger<RajalAntrolSyncService>> _logger = new();
    private readonly RajalAntrolSyncService _sut;

    public RajalAntrolSyncServiceTest()
    {
        _sut = new RajalAntrolSyncService(
            _antrolService.Object,
            _grupJaminanService.Object,
            _logger.Object);
    }

    [Fact]
    public async Task SyncWalkInRegisteredAsync_WhenNonRajal_DoesNotCallAntrol()
    {
        var ctx = CreateWalkInContext(jenisReg: JenisRegEnum.Darurat);

        await _sut.SyncWalkInRegisteredAsync(ctx);

        _antrolService.Verify(x => x.GetStatusAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        _antrolService.Verify(x => x.AddAsync(It.IsAny<AntrolAddRequest>(), It.IsAny<CancellationToken>()), Times.Never);
        _antrolService.Verify(x => x.SendTaskAsync(It.IsAny<AntrolTaskRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SyncWalkInRegisteredAsync_WhenStatusIsSentTrue_SkipsAddAndSendsTask3()
    {
        var ctx = CreateWalkInContext();
        _grupJaminanService
            .Setup(x => x.Execute(It.IsAny<GetGrupJaminanJetliRequest>()))
            .Returns(new GetGrupJaminanJetliResponse(ctx.TipeJaminan.ToReff(), "UMUM", "Umum"));
        _antrolService
            .Setup(x => x.GetStatusAsync("RG0001", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AntrolStatusResponse("RG0001", true, true, "AN001", "", DateTime.Now));
        _antrolService
            .Setup(x => x.SendTaskAsync(It.IsAny<AntrolTaskRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        await _sut.SyncWalkInRegisteredAsync(ctx);

        _antrolService.Verify(x => x.AddAsync(It.IsAny<AntrolAddRequest>(), It.IsAny<CancellationToken>()), Times.Never);
        _antrolService.Verify(x => x.SendTaskAsync(
            It.Is<AntrolTaskRequest>(r => r.GenerateId == "RG0001" && r.TaskId == 3 && r.Waktu == ctx.OccurredAt),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SyncWalkInRegisteredAsync_WhenStatusIsSentFalseAndAddSucceeds_CallsAddThenTask3()
    {
        var regDate = new DateOnly(2026, 12, 9);
        var ctx = CreateWalkInContext(
            regDate: regDate,
            tglMedRec: new DateTime(2026, 12, 9, 8, 0, 0),
            jenisKunjungan: 3,
            noRujukanBpjs: "  0123R001  ",
            noKartuBpjs: "0001234567890");

        _grupJaminanService
            .Setup(x => x.Execute(It.IsAny<GetGrupJaminanJetliRequest>()))
            .Returns(new GetGrupJaminanJetliResponse(ctx.TipeJaminan.ToReff(), "JKN", "JKN BPJS"));
        _antrolService
            .Setup(x => x.GetStatusAsync("RG0001", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AntrolStatusResponse("RG0001", false, false, "", "", null));
        _antrolService
            .Setup(x => x.AddAsync(It.IsAny<AntrolAddRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _antrolService
            .Setup(x => x.SendTaskAsync(It.IsAny<AntrolTaskRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        await _sut.SyncWalkInRegisteredAsync(ctx);

        _antrolService.Verify(x => x.AddAsync(
            It.Is<AntrolAddRequest>(r =>
                r.DokterId == "DR001" &&
                r.TglPeriksa == "2026-12-09" &&
                r.JamMulai == "08:30" &&
                r.NoAntrian == "A-001" &&
                r.GenerateId == "RG0001" &&
                r.PasienId == "PS0001" &&
                r.JenisPasien == 1 &&
                r.JenisKunjungan == 3 &&
                r.IsPasienBaru &&
                r.NoRujukanBpjs == "0123R001" &&
                r.NoKartuBpjs == "0001234567890"),
            It.IsAny<CancellationToken>()), Times.Once);
        _antrolService.Verify(x => x.SendTaskAsync(
            It.Is<AntrolTaskRequest>(r => r.GenerateId == "RG0001" && r.TaskId == 3),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SyncWalkInRegisteredAsync_WhenAddFails_DoesNotSendTask3()
    {
        var ctx = CreateWalkInContext();
        _grupJaminanService
            .Setup(x => x.Execute(It.IsAny<GetGrupJaminanJetliRequest>()))
            .Returns(new GetGrupJaminanJetliResponse(ctx.TipeJaminan.ToReff(), "UMUM", "Umum"));
        _antrolService
            .Setup(x => x.GetStatusAsync("RG0001", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AntrolStatusResponse("RG0001", false, false, "", "", null));
        _antrolService
            .Setup(x => x.AddAsync(It.IsAny<AntrolAddRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        await _sut.SyncWalkInRegisteredAsync(ctx);

        _antrolService.Verify(x => x.SendTaskAsync(It.IsAny<AntrolTaskRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SyncWalkInRegisteredAsync_WhenNonBpjs_ForcesZeroAndEmptyBpjsFields()
    {
        var ctx = CreateWalkInContext(
            regDate: new DateOnly(2026, 12, 9),
            tglMedRec: new DateTime(2025, 1, 1),
            jenisKunjungan: 3,
            noRujukanBpjs: "RUJ123",
            noKartuBpjs: "KRT123");

        _grupJaminanService
            .Setup(x => x.Execute(It.IsAny<GetGrupJaminanJetliRequest>()))
            .Returns(new GetGrupJaminanJetliResponse(ctx.TipeJaminan.ToReff(), "UMUM", "Umum"));
        _antrolService
            .Setup(x => x.GetStatusAsync("RG0001", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AntrolStatusResponse("RG0001", false, false, "", "", null));
        _antrolService
            .Setup(x => x.AddAsync(It.IsAny<AntrolAddRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        await _sut.SyncWalkInRegisteredAsync(ctx);

        _antrolService.Verify(x => x.AddAsync(
            It.Is<AntrolAddRequest>(r =>
                r.JenisPasien == 0 &&
                r.JenisKunjungan == 0 &&
                !r.IsPasienBaru &&
                r.NoRujukanBpjs == "" &&
                r.NoKartuBpjs == ""),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SyncWalkInRegisteredAsync_WhenBpjsWithoutOptionalFields_UsesFallbacksAndPolisNoPolis()
    {
        var ctx = CreateWalkInContext(
            jenisKunjungan: 99,
            noRujukanBpjs: null,
            noKartuBpjs: "-",
            pesertaJaminanId: "",
            polisNoPolis: "000999888777");

        _grupJaminanService
            .Setup(x => x.Execute(It.IsAny<GetGrupJaminanJetliRequest>()))
            .Returns(new GetGrupJaminanJetliResponse(ctx.TipeJaminan.ToReff(), "JKN", "JKN BPJS"));
        _antrolService
            .Setup(x => x.GetStatusAsync("RG0001", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AntrolStatusResponse("RG0001", false, false, "", "", null));
        _antrolService
            .Setup(x => x.AddAsync(It.IsAny<AntrolAddRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        await _sut.SyncWalkInRegisteredAsync(ctx);

        _antrolService.Verify(x => x.AddAsync(
            It.Is<AntrolAddRequest>(r =>
                r.JenisPasien == 1 &&
                r.JenisKunjungan == 1 &&
                r.NoRujukanBpjs == "" &&
                r.NoKartuBpjs == "000999888777"),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SyncWalkInRegisteredAsync_WhenAntrolThrows_DoesNotThrowAndLogsError()
    {
        var ctx = CreateWalkInContext();
        _grupJaminanService
            .Setup(x => x.Execute(It.IsAny<GetGrupJaminanJetliRequest>()))
            .Returns(new GetGrupJaminanJetliResponse(ctx.TipeJaminan.ToReff(), "JKN", "JKN BPJS"));
        _antrolService
            .Setup(x => x.GetStatusAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("Network timeout"));

        var act = async () => await _sut.SyncWalkInRegisteredAsync(ctx);

        await act.Should().NotThrowAsync();
        _logger.Verify(x => x.Log(
            LogLevel.Error,
            It.IsAny<EventId>(),
            It.IsAny<It.IsAnyType>(),
            It.IsAny<Exception>(),
            It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);
    }

    [Fact]
    public async Task SyncRajalVoidedAsync_WhenNonRajal_DoesNotCallBatalPasien()
    {
        var ctx = new RajalAntrolVoidContext(JenisRegEnum.Darurat, "RG0001", "-", "Batal");

        await _sut.SyncRajalVoidedAsync(ctx);

        _antrolService.Verify(x => x.BatalPasienAsync(It.IsAny<AntrolBatalPasienRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SyncRajalVoidedAsync_WhenWalkInWithDashBookingId_UsesRegIdAndFallbackReason()
    {
        var ctx = new RajalAntrolVoidContext(JenisRegEnum.RegJalan, "RG0001", "-", "   ");
        _antrolService
            .Setup(x => x.BatalPasienAsync(It.IsAny<AntrolBatalPasienRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        await _sut.SyncRajalVoidedAsync(ctx);

        _antrolService.Verify(x => x.BatalPasienAsync(
            It.Is<AntrolBatalPasienRequest>(r => r.GenerateId == "RG0001" && r.Keterangan == "Pembatalan registrasi"),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SyncRajalVoidedAsync_WhenBookingExists_UsesBookingIdAndTrimmedReason()
    {
        var ctx = new RajalAntrolVoidContext(JenisRegEnum.RegJalan, "RG0001", "BK0099", "  Salah pilih poli  ");
        _antrolService
            .Setup(x => x.BatalPasienAsync(It.IsAny<AntrolBatalPasienRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        await _sut.SyncRajalVoidedAsync(ctx);

        _antrolService.Verify(x => x.BatalPasienAsync(
            It.Is<AntrolBatalPasienRequest>(r => r.GenerateId == "BK0099" && r.Keterangan == "Salah pilih poli"),
            It.IsAny<CancellationToken>()), Times.Once);
        _antrolService.Verify(x => x.SendTaskAsync(
            It.IsAny<AntrolTaskRequest>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SyncRajalVoidedAsync_WhenBatalPasienReturnsFalse_FallbacksToTask99()
    {
        var ctx = new RajalAntrolVoidContext(JenisRegEnum.RegJalan, "RG0001", "-", "Batal");
        _antrolService
            .Setup(x => x.BatalPasienAsync(It.IsAny<AntrolBatalPasienRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        _antrolService
            .Setup(x => x.SendTaskAsync(It.IsAny<AntrolTaskRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        await _sut.SyncRajalVoidedAsync(ctx);

        _antrolService.Verify(x => x.BatalPasienAsync(
            It.Is<AntrolBatalPasienRequest>(r => r.GenerateId == "RG0001"),
            It.IsAny<CancellationToken>()), Times.Once);
        _antrolService.Verify(x => x.SendTaskAsync(
            It.Is<AntrolTaskRequest>(r => r.GenerateId == "RG0001" && r.TaskId == 99 && r.Waktu == null),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SyncRajalVoidedAsync_WhenBatalPasienReturnsFalseAndTask99Throws_DoesNotThrowAndLogsError()
    {
        var ctx = new RajalAntrolVoidContext(JenisRegEnum.RegJalan, "RG0001", "BK0099", "Batal");
        _antrolService
            .Setup(x => x.BatalPasienAsync(It.IsAny<AntrolBatalPasienRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        _antrolService
            .Setup(x => x.SendTaskAsync(It.IsAny<AntrolTaskRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("Task 99 error"));

        var act = async () => await _sut.SyncRajalVoidedAsync(ctx);

        await act.Should().NotThrowAsync();
        _antrolService.Verify(x => x.SendTaskAsync(
            It.Is<AntrolTaskRequest>(r => r.GenerateId == "BK0099" && r.TaskId == 99),
            It.IsAny<CancellationToken>()), Times.Once);
        _logger.Verify(x => x.Log(
            LogLevel.Error,
            It.IsAny<EventId>(),
            It.IsAny<It.IsAnyType>(),
            It.IsAny<Exception>(),
            It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);
    }

    [Fact]
    public async Task SyncRajalVoidedAsync_WhenBatalPasienThrows_DoesNotThrowAndLogsError()
    {
        var ctx = new RajalAntrolVoidContext(JenisRegEnum.RegJalan, "RG0001", "-", "Batal");
        _antrolService
            .Setup(x => x.BatalPasienAsync(It.IsAny<AntrolBatalPasienRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new TimeoutException("Timed out"));

        var act = async () => await _sut.SyncRajalVoidedAsync(ctx);

        await act.Should().NotThrowAsync();
        _logger.Verify(x => x.Log(
            LogLevel.Error,
            It.IsAny<EventId>(),
            It.IsAny<It.IsAnyType>(),
            It.IsAny<Exception>(),
            It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);
    }

    [Fact]
    public async Task NullRajalAntrolSyncService_CompletesWithoutThrowing()
    {
        var nullSvc = new NullRajalAntrolSyncService();
        var walkInCtx = CreateWalkInContext();
        var voidCtx = new RajalAntrolVoidContext(JenisRegEnum.RegJalan, "RG0001", "-", "Batal");

        await nullSvc.SyncWalkInRegisteredAsync(walkInCtx);
        await nullSvc.SyncRajalVoidedAsync(voidCtx);
    }

    private static RajalAntrolWalkInContext CreateWalkInContext(
        JenisRegEnum jenisReg = JenisRegEnum.RegJalan,
        DateOnly? regDate = null,
        DateTime? tglMedRec = null,
        int? jenisKunjungan = null,
        string? noRujukanBpjs = null,
        string? noKartuBpjs = null,
        string? pesertaJaminanId = null,
        string polisNoPolis = "-")
    {
        var effectiveRegDate = regDate ?? new DateOnly(2026, 12, 9);
        var effectiveTglMedRec = tglMedRec ?? new DateTime(2026, 12, 9, 8, 0, 0);

        var pasien = new PasienModel(
            "PS0001",
            PasienModel.Default.Person,
            "Pasien",
            "Jakarta",
            GolDarahType.Default,
            "Ibu",
            KtpType.Default,
            KelurahanType.Default,
            IdentitasType.Default,
            [],
            PasienKeluargaType.Default,
            AgamaType.Default,
            SukuType.Default,
            StatusKawinDkType.Default,
            PendidikanDkType.Default,
            PekerjaanDkType.Default,
            effectiveTglMedRec,
            true);

        var tipeJaminan = new TipeJaminanType(
            "TJ01",
            "BPJS",
            true,
            JaminanType.Default.ToReff(),
            CaraBayarDkType.Default);

        var polis = new PolisModel(
            "PL01",
            polisNoPolis,
            "Pasien",
            tipeJaminan.ToReff(),
            KelasType.Default.ToReff(),
            new DateOnly(2030, 1, 1),
            true,
            []);

        var dokter = new PpaType(
            "DR001",
            "dr. Contoh",
            "dr. C",
            SmfType.Default,
            GroupSpesialisType.Default,
            [],
            [],
            []);

        var reg = new RegModel(
            "RG0001",
            effectiveRegDate,
            AuditInfoType.Default,
            AuditInfoType.Default,
            AuditInfoType.Default,
            AuditInfoType.Default,
            jenisReg,
            pasien.ToReff(),
            tipeJaminan.ToReff(),
            polis.ToReff(),
            KelasType.Default.ToReff(),
            CaraMasukDkType.Default,
            RujukanType.Default.ToReff(),
            dokter.ToReff(),
            LayananType.Default.ToReff(),
            KarcisType.Default.ToReff(),
            RegEligibilityType.Default,
            []);

        return new RajalAntrolWalkInContext(
            Reg: reg,
            Pasien: pasien,
            TipeJaminan: tipeJaminan,
            Polis: polis,
            Dokter: dokter,
            JamMulai: new TimeOnly(8, 30),
            NoAntrian: "A-001",
            OccurredAt: new DateTime(2026, 12, 9, 8, 35, 0),
            PesertaJaminanId: pesertaJaminanId,
            JenisKunjungan: jenisKunjungan,
            NoRujukanBpjs: noRujukanBpjs,
            NoKartuBpjs: noKartuBpjs);
    }
}
