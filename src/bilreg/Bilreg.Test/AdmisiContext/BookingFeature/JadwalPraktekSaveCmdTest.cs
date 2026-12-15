using Bilreg.Application.AdmisiContext.JadwalPraktekFeature;
using Bilreg.Application.AdmisiContext.JadwalPraktekFeature.UseCases;
using Bilreg.Application.AdmisiContext.LayananFeature;
using Bilreg.Application.AdmisiContext.PpaFeature;
using Bilreg.Domain.AdmisiContext.AntrianFeature;
using Bilreg.Domain.AdmisiContext.BookingFeature;
using Bilreg.Domain.AdmisiContext.JadwalPraktekFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.Shared.Param;
using FluentAssertions;
using Moq;
using Nuna.Lib.PatternHelper;
using Xunit;

namespace Bilreg.Test.AdmisiContext.BookingFeature;

public class JadwalPraktekSaveCmdTest
{
    private readonly Mock<IJadwalPraktekRepo> _jadwalRepo = new();
    private readonly Mock<IJadwalPraktekFactory> _jadwalFactory = new();
    private readonly Mock<IPpaRepo> _ppaRepo = new();
    private readonly Mock<ILayananRepo> _layananRepo = new();
    private readonly Mock<IRuangRepo> _ruangRepo = new();
    private readonly Mock<IJadwalPraktekSendToHfisService> _hfisService = new();
    private readonly Mock<IGetKodeRsService> _getKodeRsService = new();

    private readonly JadwalPraktekSaveHandler _sut;

    public JadwalPraktekSaveCmdTest()
    {
        _getKodeRsService.Setup(x => x.Execute()).Returns("RS001");
        _sut = new JadwalPraktekSaveHandler(
            _jadwalRepo.Object,
            _jadwalFactory.Object,
            _ppaRepo.Object,
            _layananRepo.Object,
            _ruangRepo.Object,
            _hfisService.Object,
            _getKodeRsService.Object);
    }

    private static PpaType CreateDokter() =>
        new("DR001", "Dr. Test", "Dr. Test", SmfType.Default,
            GroupSpesialisType.Default, [], [], []);

    private static LayananType CreateLayanan() =>
        LayananType.Default with { LayananId = "LY001", LayananName = "Poli Umum" };

    private static RuangType CreateRuang() =>
        new("R001", "Ruang 1", "A");

    private void SetupMasterData(PpaType dokter, LayananType layanan, RuangType ruang)
    {
        _ppaRepo.Setup(r => r.LoadEntity(It.Is<IPpaKey>(k => k.PpaId == dokter.PpaId)))
            .Returns(MayBe.From(dokter));
        _layananRepo.Setup(r => r.LoadEntity(It.Is<ILayananKey>(k => k.LayananId == layanan.LayananId)))
            .Returns(MayBe.From(layanan));
        _ruangRepo.Setup(r => r.LoadEntity(It.IsAny<IRuangKey>()))
            .Returns(MayBe.From(ruang));
    }

    [Fact]
    public async Task UT01_CreateNewJadwal_SetsJadwalCodeAndSendsJamMulaiToHfis()
    {
        var dokter = CreateDokter();
        var layanan = CreateLayanan();
        var ruang = CreateRuang();
        SetupMasterData(dokter, layanan, ruang);

        _jadwalRepo.Setup(r => r.ListData(It.IsAny<IPpaKey>())).Returns([]);
        _jadwalRepo.Setup(r => r.LoadEntity(It.IsAny<IJadwalPraktekKey>()))
            .Returns(MayBe<JadwalPraktekType>.None);

        var createdFromFactory = new JadwalPraktekType(
            "JADW010",
            dokter.ToReff(),
            layanan.ToReff(),
            LayananDkType.Default.ToReff(),
            GroupSpesialisType.Default,
            ruang,
            DayOfWeek.Monday,
            new TimeOnly(8, 30),
            new TimeOnly(11, 0),
            20,
            AntrianPatternType.Default);

        _jadwalFactory.Setup(f => f.Create(
                dokter, layanan, ruang, DayOfWeek.Monday,
                new TimeOnly(8, 30), new TimeOnly(11, 0), 20,
                It.IsAny<AntrianPatternType>()))
            .Returns(createdFromFactory);

        JadwalPraktekType? saved = null;
        _jadwalRepo.Setup(r => r.SaveChanges(It.IsAny<JadwalPraktekType>()))
            .Callback<JadwalPraktekType>(m => saved = m);

        JadwalPraktekSendHfisPayload? hfisPayload = null;
        _hfisService.Setup(s => s.Execute(It.IsAny<JadwalPraktekSendHfisPayload>()))
            .Callback<JadwalPraktekSendHfisPayload>(p => hfisPayload = p);

        var cmd = new JadwalPraktekSaveCmd(
            "-", "DR001", "LY001", "R001", (int)DayOfWeek.Monday,
            "08:30", "11:00", 20,
            new JadwalPraktekSaveAntrianPatternCmd("DEFAULT", 20, 0, []));

        var response = await _sut.Handle(cmd, CancellationToken.None);

        response.JadwalPraktekId.Should().Be("JADW010");
        saved.Should().NotBeNull();
        saved!.JadwalCode.Should().Be("JADW010_08:30");
        saved.JamMulai.Should().Be(new TimeOnly(8, 30));
        hfisPayload.Should().NotBeNull();
        hfisPayload!.ListJadwalPraktek.Should().ContainSingle(x => x.JamMulai == "08:30" && x.JamSelesai == "11:00");
    }

    [Fact]
    public async Task UT02_UpdateJadwal_PreservesExistingJadwalCodeWhenJamMulaiChanges()
    {
        var dokter = CreateDokter();
        var layanan = CreateLayanan();
        var ruang = CreateRuang();
        SetupMasterData(dokter, layanan, ruang);

        var existing = new JadwalPraktekType(
            "JADW001",
            dokter.ToReff(),
            layanan.ToReff(),
            LayananDkType.Default.ToReff(),
            GroupSpesialisType.Default,
            ruang,
            DayOfWeek.Monday,
            new TimeOnly(8, 0),
            new TimeOnly(10, 0),
            20,
            AntrianPatternType.Default,
            "JADW001_08:00");

        _jadwalRepo.Setup(r => r.ListData(It.IsAny<IPpaKey>())).Returns([existing]);
        _jadwalRepo.Setup(r => r.LoadEntity(It.Is<IJadwalPraktekKey>(k => k.JadwalPraktekId == "JADW001")))
            .Returns(MayBe.From(existing));

        JadwalPraktekType? saved = null;
        _jadwalRepo.Setup(r => r.SaveChanges(It.IsAny<JadwalPraktekType>()))
            .Callback<JadwalPraktekType>(m => saved = m);

        JadwalPraktekSendHfisPayload? hfisPayload = null;
        _hfisService.Setup(s => s.Execute(It.IsAny<JadwalPraktekSendHfisPayload>()))
            .Callback<JadwalPraktekSendHfisPayload>(p => hfisPayload = p);

        var cmd = new JadwalPraktekSaveCmd(
            "JADW001", "DR001", "LY001", "R001", (int)DayOfWeek.Monday,
            "08:45", "11:30", 25,
            new JadwalPraktekSaveAntrianPatternCmd("DEFAULT", 25, 0, []));

        var response = await _sut.Handle(cmd, CancellationToken.None);

        response.JadwalPraktekId.Should().Be("JADW001");
        saved.Should().NotBeNull();
        saved!.JadwalCode.Should().Be("JADW001_08:00");
        saved.JamMulai.Should().Be(new TimeOnly(8, 45));
        hfisPayload.Should().NotBeNull();
        hfisPayload!.ListJadwalPraktek.Should().ContainSingle(x => x.JamMulai == "08:45" && x.JamSelesai == "11:30");
    }
}
