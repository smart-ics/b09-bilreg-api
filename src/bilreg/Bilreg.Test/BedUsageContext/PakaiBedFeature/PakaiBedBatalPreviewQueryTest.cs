using Bilreg.Application.BedUsageContext.BedOperationalFeature;
using Bilreg.Application.BedUsageContext.PakaiBedFeature;
using Bilreg.Application.BedUsageContext.PakaiBedFeature.UseCases;
using Bilreg.Application.BedUsageContext.WardFeature;
using Bilreg.Domain.AdmisiContext.LayananFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.BedUsageContext.BedOperationalFeature;
using Bilreg.Domain.BedUsageContext.PakaiBedFeature;
using Bilreg.Domain.BedUsageContext.RoomRateFeature;
using Bilreg.Domain.BedUsageContext.WardFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using FluentAssertions;
using Moq;
using Nuna.Lib.PatternHelper;
using Xunit;

namespace Bilreg.Test.BedUsageContext.PakaiBedFeature;

public class PakaiBedBatalPreviewQueryTest
{
    private readonly Mock<IPakaiBedRepo> _pakaiBedRepoMock = new();
    private readonly Mock<IBedRepo> _bedRepoMock = new();
    private readonly Mock<IBangsalRepo> _bangsalRepoMock = new();
    private readonly Mock<IBedOperationalRepo> _bedOperationalRepoMock = new();
    private readonly PakaiBedBatalPreviewQueryHandler _sut;

    public PakaiBedBatalPreviewQueryTest()
    {
        _sut = new PakaiBedBatalPreviewQueryHandler(
            _pakaiBedRepoMock.Object,
            _bedRepoMock.Object,
            _bangsalRepoMock.Object,
            _bedOperationalRepoMock.Object);
    }

    private static PakaiBedModel CreatePakaiBed(
        string pakaiBedId,
        string regId,
        string pasienName,
        string bedId,
        string bedName,
        string layananId,
        string layananName,
        DateTime masuk,
        DateTime? keluar = null,
        bool isVoided = false)
    {
        var masukAudit = new AuditInfoType("usr_in", masuk);
        var keluarAudit = keluar.HasValue
            ? new AuditInfoType("usr_out", keluar.Value)
            : AuditInfoType.Default;
        var voidAudit = isVoided
            ? new AuditInfoType("usr_void", masuk.AddHours(1))
            : AuditInfoType.Default;

        return new PakaiBedModel(
            pakaiBedId,
            new PeriodePakaiBedType(masukAudit, keluarAudit),
            new RegReff(regId, "MR001", pasienName),
            new LayananReff(layananId, layananName),
            new BedReff(bedId, bedName, true),
            new TipeKamarReff("TK01", "VIP", true),
            new KelasReff("KL01", "Kelas 1"),
            500000m,
            new AuditTrailType(masukAudit, AuditInfoType.Default, voidAudit));
    }

    private void SetupBedAndBangsal(string bedId, string bedName, string bangsalId, string bangsalName)
    {
        var bangsalReff = new BangsalReff(bangsalId, bangsalName);
        var bed = new BedType(bedId, bedName, new KamarReff("KMR01", "Kamar 1"), bangsalReff, true);
        _bedRepoMock.Setup(x => x.LoadEntity(It.Is<IBedKey>(k => k.BedId == bedId)))
            .Returns(MayBe.From(bed));

        var bangsal = new BangsalType(bangsalId, bangsalName, RoomCatType.Default, new LayananReff("LAY01", bangsalName));
        _bangsalRepoMock.Setup(x => x.LoadEntity(It.Is<IBangsalKey>(k => k.BangsalId == bangsalId)))
            .Returns(MayBe.From(bangsal));
    }

    [Fact]
    public async Task Handle_WhenNoPreviousBed_ReturnsHasPreviousBedFalseAndCanCancelTrue()
    {
        var current = CreatePakaiBed(
            "PKB002", "REG001", "Budi", "BED02", "Bed 02", "LAY02", "Mawar",
            new DateTime(2026, 12, 8, 10, 0, 0));
        var voidedPrev = CreatePakaiBed(
            "PKB001", "REG001", "Budi", "BED01", "Bed 01", "LAY01", "Melati",
            new DateTime(2026, 12, 7, 8, 0, 0),
            new DateTime(2026, 12, 8, 9, 0, 0),
            isVoided: true);

        _pakaiBedRepoMock.Setup(x => x.LoadEntity(It.Is<IPakaiBed>(k => k.PakaiBedId == "PKB002")))
            .Returns(MayBe.From(current));
        _pakaiBedRepoMock.Setup(x => x.ListData(It.Is<IRegKey>(r => r.RegId == "REG001")))
            .Returns([voidedPrev, current]);

        var result = await _sut.Handle(new PakaiBedBatalPreviewQuery("PKB002"), CancellationToken.None);

        result.HasPreviousBed.Should().BeFalse();
        result.PreviousBed.Should().BeNull();
        result.CanCancel.Should().BeTrue();
        result.BlockReason.Should().BeNull();
    }

    [Fact]
    public async Task Handle_WhenPreviousBedAvailable_ReturnsCanCancelTrueWithPreviousBedInfo()
    {
        var prevOlder = CreatePakaiBed(
            "PKB000", "REG001", "Budi", "BED00", "Bed 00", "LAY00", "IGD",
            new DateTime(2026, 12, 6, 8, 0, 0),
            new DateTime(2026, 12, 7, 8, 0, 0));
        var prevLatest = CreatePakaiBed(
            "PKB001", "REG001", "Budi", "BED01", "Bed 01", "LAY01", "Melati",
            new DateTime(2026, 12, 7, 8, 0, 0),
            new DateTime(2026, 12, 8, 9, 30, 0));
        var current = CreatePakaiBed(
            "PKB002", "REG001", "Budi", "BED02", "Bed 02", "LAY02", "Mawar",
            new DateTime(2026, 12, 8, 10, 0, 0));

        _pakaiBedRepoMock.Setup(x => x.LoadEntity(It.Is<IPakaiBed>(k => k.PakaiBedId == "PKB002")))
            .Returns(MayBe.From(current));
        _pakaiBedRepoMock.Setup(x => x.ListData(It.Is<IRegKey>(r => r.RegId == "REG001")))
            .Returns([prevOlder, prevLatest, current]);

        SetupBedAndBangsal("BED01", "Bed 01-A", "BGS01", "Bangsal Melati");
        _pakaiBedRepoMock.Setup(x => x.GetActiveOccupant(It.Is<IBedKey>(b => b.BedId == "BED01")))
            .Returns(MayBe<PakaiBedModel>.None);

        var bedOpReady = BedOperationalModel.Create("BED01", "BGS01", "KMR01", OccupancyPolicyReff.Default)
            .VerifyReady("Clean", "EV01", "hk1", "spv1", DateTime.UtcNow, DateTime.UtcNow, "FACT-1", "REQ-1");
        _bedOperationalRepoMock.Setup(x => x.LoadEntity(It.Is<IBedOperationalKey>(k => k.BedId == "BED01")))
            .Returns(MayBe.From(bedOpReady));

        var result = await _sut.Handle(new PakaiBedBatalPreviewQuery("PKB002"), CancellationToken.None);

        result.HasPreviousBed.Should().BeTrue();
        result.CanCancel.Should().BeTrue();
        result.BlockReason.Should().BeNull();
        result.PreviousBed.Should().NotBeNull();
        result.PreviousBed!.PakaiBedId.Should().Be("PKB001");
        result.PreviousBed.BedId.Should().Be("BED01");
        result.PreviousBed.BedCode.Should().Be("Bed 01-A");
        result.PreviousBed.BangsalId.Should().Be("BGS01");
        result.PreviousBed.BangsalName.Should().Be("Bangsal Melati");
        result.PreviousBed.Status.Should().Be("Available");
        result.PreviousBed.OccupiedByRegId.Should().BeNull();
        result.PreviousBed.OccupiedByPatientName.Should().BeNull();
    }

    [Fact]
    public async Task Handle_WhenPreviousBedOccupiedByAnotherPatient_ReturnsCanCancelFalseWithOccupantInfo()
    {
        var prev = CreatePakaiBed(
            "PKB001", "REG001", "Budi", "BED01", "Bed 01", "LAY01", "Melati",
            new DateTime(2026, 12, 7, 8, 0, 0),
            new DateTime(2026, 12, 8, 9, 30, 0));
        var current = CreatePakaiBed(
            "PKB002", "REG001", "Budi", "BED02", "Bed 02", "LAY02", "Mawar",
            new DateTime(2026, 12, 8, 10, 0, 0));
        var otherOccupant = CreatePakaiBed(
            "PKB099", "REG099", "Siti Aminah", "BED01", "Bed 01", "LAY01", "Melati",
            new DateTime(2026, 12, 8, 10, 15, 0));

        _pakaiBedRepoMock.Setup(x => x.LoadEntity(It.Is<IPakaiBed>(k => k.PakaiBedId == "PKB002")))
            .Returns(MayBe.From(current));
        _pakaiBedRepoMock.Setup(x => x.ListData(It.Is<IRegKey>(r => r.RegId == "REG001")))
            .Returns([prev, current]);

        SetupBedAndBangsal("BED01", "Bed 01-A", "BGS01", "Bangsal Melati");
        _pakaiBedRepoMock.Setup(x => x.GetActiveOccupant(It.Is<IBedKey>(b => b.BedId == "BED01")))
            .Returns(MayBe.From(otherOccupant));

        var result = await _sut.Handle(new PakaiBedBatalPreviewQuery("PKB002"), CancellationToken.None);

        result.HasPreviousBed.Should().BeTrue();
        result.CanCancel.Should().BeFalse();
        result.BlockReason.Should().Contain("Siti Aminah");
        result.PreviousBed.Should().NotBeNull();
        result.PreviousBed!.Status.Should().Be("Occupied");
        result.PreviousBed.OccupiedByRegId.Should().Be("REG099");
        result.PreviousBed.OccupiedByPatientName.Should().Be("Siti Aminah");
    }

    [Fact]
    public async Task Handle_WhenPreviousBedCleaning_ReturnsCanCancelFalseWithStatusCleaning()
    {
        var prev = CreatePakaiBed(
            "PKB001", "REG001", "Budi", "BED01", "Bed 01", "LAY01", "Melati",
            new DateTime(2026, 12, 7, 8, 0, 0),
            new DateTime(2026, 12, 8, 9, 30, 0));
        var current = CreatePakaiBed(
            "PKB002", "REG001", "Budi", "BED02", "Bed 02", "LAY02", "Mawar",
            new DateTime(2026, 12, 8, 10, 0, 0));

        _pakaiBedRepoMock.Setup(x => x.LoadEntity(It.Is<IPakaiBed>(k => k.PakaiBedId == "PKB002")))
            .Returns(MayBe.From(current));
        _pakaiBedRepoMock.Setup(x => x.ListData(It.Is<IRegKey>(r => r.RegId == "REG001")))
            .Returns([prev, current]);

        SetupBedAndBangsal("BED01", "Bed 01-A", "BGS01", "Bangsal Melati");
        _pakaiBedRepoMock.Setup(x => x.GetActiveOccupant(It.Is<IBedKey>(b => b.BedId == "BED01")))
            .Returns(MayBe<PakaiBedModel>.None);

        var bedOpCleaning = BedOperationalModel.Create("BED01", "BGS01", "KMR01", OccupancyPolicyReff.Default)
            .SetCleaningRequired("Cleaning after transfer", "nurse1", DateTime.UtcNow, DateTime.UtcNow, "FACT-CLN", "REQ-CLN");
        _bedOperationalRepoMock.Setup(x => x.LoadEntity(It.Is<IBedOperationalKey>(k => k.BedId == "BED01")))
            .Returns(MayBe.From(bedOpCleaning));

        var result = await _sut.Handle(new PakaiBedBatalPreviewQuery("PKB002"), CancellationToken.None);

        result.HasPreviousBed.Should().BeTrue();
        result.CanCancel.Should().BeFalse();
        result.BlockReason.Should().Contain("Cleaning");
        result.PreviousBed!.Status.Should().Be("Cleaning");
    }

    [Fact]
    public async Task Handle_WhenPreviousBedMaintenance_ReturnsCanCancelFalseWithStatusMaintenance()
    {
        var prev = CreatePakaiBed(
            "PKB001", "REG001", "Budi", "BED01", "Bed 01", "LAY01", "Melati",
            new DateTime(2026, 12, 7, 8, 0, 0),
            new DateTime(2026, 12, 8, 9, 30, 0));
        var current = CreatePakaiBed(
            "PKB002", "REG001", "Budi", "BED02", "Bed 02", "LAY02", "Mawar",
            new DateTime(2026, 12, 8, 10, 0, 0));

        _pakaiBedRepoMock.Setup(x => x.LoadEntity(It.Is<IPakaiBed>(k => k.PakaiBedId == "PKB002")))
            .Returns(MayBe.From(current));
        _pakaiBedRepoMock.Setup(x => x.ListData(It.Is<IRegKey>(r => r.RegId == "REG001")))
            .Returns([prev, current]);

        SetupBedAndBangsal("BED01", "Bed 01-A", "BGS01", "Bangsal Melati");
        _pakaiBedRepoMock.Setup(x => x.GetActiveOccupant(It.Is<IBedKey>(b => b.BedId == "BED01")))
            .Returns(MayBe<PakaiBedModel>.None);

        var bedOpMaintenance = BedOperationalModel.Create("BED01", "BGS01", "KMR01", OccupancyPolicyReff.Default)
            .RecordReadiness(
                BedReadinessStatusEnum.OutOfService,
                BedRestrictionTypeEnum.Maintenance,
                "Perbaikan matras",
                string.Empty,
                "tech1",
                DateTime.UtcNow,
                DateTime.UtcNow,
                "FACT-MNT",
                "REQ-MNT");
        _bedOperationalRepoMock.Setup(x => x.LoadEntity(It.Is<IBedOperationalKey>(k => k.BedId == "BED01")))
            .Returns(MayBe.From(bedOpMaintenance));

        var result = await _sut.Handle(new PakaiBedBatalPreviewQuery("PKB002"), CancellationToken.None);

        result.HasPreviousBed.Should().BeTrue();
        result.CanCancel.Should().BeFalse();
        result.BlockReason.Should().Contain("maintenance");
        result.PreviousBed!.Status.Should().Be("Maintenance");
    }
}
