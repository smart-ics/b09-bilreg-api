using Bilreg.Application.AdmisiContext.AntrianFeature;
using Bilreg.Application.AdmisiContext.JadwalPraktekFeature;
using Bilreg.Domain.AdmisiContext.AntrianFeature;
using Bilreg.Domain.AdmisiContext.BookingFeature;
using Bilreg.Domain.AdmisiContext.JadwalPraktekFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.PasienContext.PasienFeature;
using FluentAssertions;
using Moq;
using Nuna.Lib.PatternHelper;
using Xunit;

namespace Bilreg.Test.AdmisiContext.AntrianFeature;

public class AntrianMapWithBookingResolverTest
{
    private readonly Mock<IAntrianMapRepo> _antrianMapRepo = new();
    private readonly Mock<IJadwalPraktekFeatureResolver> _featureResolver = new();
    private readonly AntrianMapWithBookingResolver _sut;

    private readonly JadwalPraktekType _jadwal;
    private readonly DateOnly _tgl;

    public AntrianMapWithBookingResolverTest()
    {
        _tgl = new DateOnly(2025, 10, 24);
        _jadwal = JadwalPraktekType.Default with
        {
            JadwalPraktekId = "JADWAL01",
            Dokter = new PpaReff("DOK01", "dr. Budi"),
            Layanan = new LayananReff("LAY01", "Poli Umum"),
            Hari = _tgl.DayOfWeek,
            JamMulai = new TimeOnly(8, 0),
            JamSelesai = new TimeOnly(12, 0),
            MaxPasien = 4,
            AntrianPattern = AntrianPatternType.Default
        };

        _featureResolver.Setup(x => x.UseResolver).Returns(false);
        _sut = new AntrianMapWithBookingResolver(_antrianMapRepo.Object, _featureResolver.Object);
    }

    [Fact]
    public void Resolve_WithoutOccupiedNumbers_AllocatesSlot1()
    {
        var antrianMap = AntrianMapModel.CreateFromJadwal(_jadwal, _tgl);
        _antrianMapRepo.Setup(x => x.Find(_jadwal, _tgl)).Returns(MayBe.From(antrianMap));
        var booking = BookingModel.CreateLocal(PersonInfoType.Default, _tgl, _jadwal, "U1", new DateTime(2025, 10, 1, 8, 0, 0));
        var pasien = PasienModel.Default;

        var result = _sut.Resolve(_jadwal, _tgl, booking, pasien);

        result.IsSuccess.Should().BeTrue();
        result.Value.Item2.NoUrut.Should().Be(1);
        result.Value.Item2.ReffId.Should().Be(booking.BookingId);
    }

    [Fact]
    public void Resolve_WhenSlot1FreeInMapButOccupiedInSession_SkipsSlot1AcrossUmumStrictTimeAutoAndOverflow()
    {
        var detils = new[]
        {
            new AntrianMapDetilModel(1, "", "", "", "UMUM", false),
            new AntrianMapDetilModel(2, "", "", "", "UMUM", false),
            new AntrianMapDetilModel(3, "", "", "", "08:00", false),
            new AntrianMapDetilModel(4, "", "", "", "AUTO", false)
        };
        var antrianMap = new AntrianMapModel(
            "MAP01", _jadwal.JadwalPraktekId, _jadwal.Dokter, _jadwal.Layanan,
            _tgl, _jadwal.JamMulai, _jadwal.JamMulai, _jadwal.AntrianPattern, 4, detils);

        _antrianMapRepo.Setup(x => x.Find(_jadwal, _tgl)).Returns(MayBe.From(antrianMap));
        var pasien = PasienModel.Default;
        var createdAt = new DateTime(2025, 10, 1, 8, 0, 0);

        // Slot 1 occupied in BILRG_AntrianEntry -> picks slot 2 (UMUM)
        var r1 = _sut.Resolve(_jadwal, _tgl, BookingModel.CreateLocal(PersonInfoType.Default, _tgl, _jadwal, "U1", createdAt), pasien, [1]);
        r1.Value.Item2.NoUrut.Should().Be(2);

        // Slot 3 (strict time) also occupied -> picks slot 4 (AUTO)
        var r2 = _sut.Resolve(_jadwal, _tgl, BookingModel.CreateLocal(PersonInfoType.Default, _tgl, _jadwal, "U1", createdAt), pasien, [1, 3]);
        r2.Value.Item2.NoUrut.Should().Be(4);

        // All 1..4 occupied/used and 5 occupied -> AddAuto picks 6
        var r3 = _sut.Resolve(_jadwal, _tgl, BookingModel.CreateLocal(PersonInfoType.Default, _tgl, _jadwal, "U1", createdAt), pasien, [1, 3, 5]);
        r3.Value.Item2.NoUrut.Should().Be(6);
    }

    [Fact]
    public void Resolve_WhenHeaderNotFoundAndListDetilHasFoSlots1To4_AllocatesSlot5AndPreservesFoSlots()
    {
        _antrianMapRepo.Setup(x => x.Find(_jadwal, _tgl)).Returns(MayBe<AntrianMapModel>.None);
        var foDetils = new[]
        {
            new AntrianMapDetilModel(1, "Pasien FO 1", "P101", "BO0163332A", "AUTO", true),
            new AntrianMapDetilModel(2, "Pasien FO 2", "P102", "BO0163336A", "AUTO", true),
            new AntrianMapDetilModel(3, "Pasien FO 3", "P103", "BO0163338A", "AUTO", true),
            new AntrianMapDetilModel(4, "Pasien FO 4", "P104", "BO0163356A", "AUTO", true),
        };
        _antrianMapRepo.Setup(x => x.ListDetil(_jadwal, _tgl)).Returns(foDetils);

        var booking = BookingModel.CreateLocal(PersonInfoType.Default, _tgl, _jadwal, "U1", new DateTime(2025, 10, 1, 8, 0, 0));
        var pasien = PasienModel.Default;

        var result = _sut.Resolve(_jadwal, _tgl, booking, pasien);

        result.IsSuccess.Should().BeTrue();
        var (map, allocatedSlot) = result.Value;
        allocatedSlot.NoUrut.Should().Be(5);
        allocatedSlot.ReffId.Should().Be(booking.BookingId);
        map.ListMap.Should().HaveCount(5);
        map.ListMap.First(x => x.NoUrut == 1).ReffId.Should().Be("BO0163332A");
        map.ListMap.First(x => x.NoUrut == 2).ReffId.Should().Be("BO0163336A");
        map.ListMap.First(x => x.NoUrut == 3).ReffId.Should().Be("BO0163338A");
        map.ListMap.First(x => x.NoUrut == 4).ReffId.Should().Be("BO0163356A");
        _antrianMapRepo.Verify(x => x.ListDetil(_jadwal, _tgl), Times.Once);
    }

    [Fact]
    public void Resolve_WhenHeaderNotFoundAndListDetilEmpty_SeedsMapAndAllocatesSlot1()
    {
        _antrianMapRepo.Setup(x => x.Find(_jadwal, _tgl)).Returns(MayBe<AntrianMapModel>.None);
        _antrianMapRepo.Setup(x => x.ListDetil(_jadwal, _tgl)).Returns([]);

        var booking = BookingModel.CreateLocal(PersonInfoType.Default, _tgl, _jadwal, "U1", new DateTime(2025, 10, 1, 8, 0, 0));
        var pasien = PasienModel.Default;

        var result = _sut.Resolve(_jadwal, _tgl, booking, pasien);

        result.IsSuccess.Should().BeTrue();
        var (map, allocatedSlot) = result.Value;
        allocatedSlot.NoUrut.Should().Be(1);
        allocatedSlot.ReffId.Should().Be(booking.BookingId);
        map.ListMap.Should().HaveCount(_jadwal.MaxPasien);
        _antrianMapRepo.Verify(x => x.ListDetil(_jadwal, _tgl), Times.Once);
    }

    [Fact]
    public void Resolve_AfterSlotVoided_DoesNotReuseVoidedSlot_AndPicksNextFreeSlot()
    {
        var antrianMap = AntrianMapModel.CreateFromJadwal(_jadwal, _tgl);
        _antrianMapRepo.Setup(x => x.Find(_jadwal, _tgl)).Returns(MayBe.From(antrianMap));
        var pasien = PasienModel.Default;
        var createdAt = new DateTime(2025, 10, 1, 8, 0, 0);

        var booking1 = BookingModel.CreateLocal(PersonInfoType.Default, _tgl, _jadwal, "U1", createdAt);
        var firstResult = _sut.Resolve(_jadwal, _tgl, booking1, pasien);
        firstResult.IsSuccess.Should().BeTrue();
        firstResult.Value.Item2.NoUrut.Should().Be(1);

        antrianMap.VoidSlot(1);

        var booking2 = BookingModel.CreateLocal(PersonInfoType.Default, _tgl, _jadwal, "U1", createdAt.AddMinutes(1));
        var secondResult = _sut.Resolve(_jadwal, _tgl, booking2, pasien);

        secondResult.IsSuccess.Should().BeTrue();
        secondResult.Value.Item2.NoUrut.Should().Be(2);
        secondResult.Value.Item2.ReffId.Should().Be(booking2.BookingId);

        var voidedSlot = antrianMap.ListMap.First(x => x.NoUrut == 1);
        voidedSlot.ReffId.Should().Be("-");
        voidedSlot.IsTerpakai.Should().BeTrue();
        voidedSlot.IsFreeSlot().Should().BeFalse();
    }

    [Fact]
    public void Resolve_WhenAllSlotsUsedOrVoided_AllocatesOverflowViaAddAutoWithoutReusingVoidedSlot()
    {
        var detils = new[]
        {
            new AntrianMapDetilModel(1, "", "", "", "AUTO", false),
            new AntrianMapDetilModel(2, "", "", "", "AUTO", false)
        };
        var antrianMap = new AntrianMapModel(
            "MAP01", _jadwal.JadwalPraktekId, _jadwal.Dokter, _jadwal.Layanan,
            _tgl, _jadwal.JamMulai, _jadwal.JamMulai, _jadwal.AntrianPattern, 2, detils);

        _antrianMapRepo.Setup(x => x.Find(_jadwal, _tgl)).Returns(MayBe.From(antrianMap));
        var pasien = PasienModel.Default;
        var createdAt = new DateTime(2025, 10, 1, 8, 0, 0);

        var booking1 = BookingModel.CreateLocal(PersonInfoType.Default, _tgl, _jadwal, "U1", createdAt);
        var booking2 = BookingModel.CreateLocal(PersonInfoType.Default, _tgl, _jadwal, "U1", createdAt.AddMinutes(1));
        var booking3 = BookingModel.CreateLocal(PersonInfoType.Default, _tgl, _jadwal, "U1", createdAt.AddMinutes(2));

        _sut.Resolve(_jadwal, _tgl, booking1, pasien).Value.Item2.NoUrut.Should().Be(1);
        _sut.Resolve(_jadwal, _tgl, booking2, pasien).Value.Item2.NoUrut.Should().Be(2);
        antrianMap.VoidSlot(1);

        var thirdResult = _sut.Resolve(_jadwal, _tgl, booking3, pasien);

        thirdResult.IsSuccess.Should().BeTrue();
        thirdResult.Value.Item2.NoUrut.Should().Be(3);
        thirdResult.Value.Item2.ReffId.Should().Be(booking3.BookingId);

        var voidedSlot = antrianMap.ListMap.First(x => x.NoUrut == 1);
        voidedSlot.ReffId.Should().Be("-");
        voidedSlot.IsTerpakai.Should().BeTrue();
        voidedSlot.IsFreeSlot().Should().BeFalse();
    }
}
