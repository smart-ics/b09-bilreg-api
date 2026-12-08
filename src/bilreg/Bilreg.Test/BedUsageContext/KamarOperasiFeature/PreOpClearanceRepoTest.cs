using Bilreg.Domain.BedUsageContext.KamarOperasiFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using Bilreg.Infrastructure.BedUsageContext.KamarOperasiFeature;
using FluentAssertions;
using Moq;

namespace Bilreg.Test.BedUsageContext.KamarOperasiFeature;

public class PreOpClearanceRepoTest
{
    private readonly Mock<IPreOpClearanceDal> _clearanceDalMock;
    private readonly Mock<IPreOpClearanceChecklistDal> _checklistDalMock;
    private readonly PreOpClearanceRepo _sut;

    public PreOpClearanceRepoTest()
    {
        _clearanceDalMock = new Mock<IPreOpClearanceDal>();
        _checklistDalMock = new Mock<IPreOpClearanceChecklistDal>();
        _sut = new PreOpClearanceRepo(_clearanceDalMock.Object, _checklistDalMock.Object);
    }

    [Fact]
    public void GivenNewClearance_WhenSaveChanges_ThenInsertHeaderAndRewriteChecklist()
    {
        // Arrange
        var model = CreateSampleModel(withChecklist: true);
        _clearanceDalMock.Setup(x => x.GetData(model.ClearanceId))
            .Returns((PreOpClearanceDto?)null);

        // Act
        _sut.SaveChanges(model);

        // Assert
        _clearanceDalMock.Verify(x => x.Insert(It.Is<PreOpClearanceDto>(d =>
            d.ClearanceId == model.ClearanceId &&
            d.ScheduleOpId == model.ScheduleOpId &&
            d.OrderOpId == model.OrderOpId &&
            d.NoUrut == model.NoUrut &&
            d.ClearanceStatus == (int)model.ClearanceStatus)), Times.Once);
        _clearanceDalMock.Verify(x => x.Update(It.IsAny<PreOpClearanceDto>()), Times.Never);

        _checklistDalMock.Verify(x => x.Delete(model.ClearanceId), Times.Once);
        _checklistDalMock.Verify(x => x.Insert(It.Is<IEnumerable<PreOpClearanceChecklistDto>>(items =>
            items.Count() == 2 &&
            items.ElementAt(0).ClearanceId == model.ClearanceId &&
            items.ElementAt(0).NoUrut == 1 &&
            items.ElementAt(0).ChecklistKey == PreOpChecklistItemType.PatientIdentity &&
            items.ElementAt(0).Status == (int)ChecklistItemStatusEnum.Verified &&
            items.ElementAt(1).NoUrut == 2 &&
            items.ElementAt(1).ChecklistKey == PreOpChecklistItemType.InformedConsent &&
            items.ElementAt(1).Status == (int)ChecklistItemStatusEnum.Cleared)), Times.Once);
    }

    [Fact]
    public void GivenNewClearanceWithoutChecklist_WhenSaveChanges_ThenDeleteChecklistAndSkipChecklistInsert()
    {
        // Arrange
        var model = CreateSampleModel(withChecklist: false);
        _clearanceDalMock.Setup(x => x.GetData(model.ClearanceId))
            .Returns((PreOpClearanceDto?)null);

        // Act
        _sut.SaveChanges(model);

        // Assert
        _clearanceDalMock.Verify(x => x.Insert(It.IsAny<PreOpClearanceDto>()), Times.Once);
        _checklistDalMock.Verify(x => x.Delete(model.ClearanceId), Times.Once);
        _checklistDalMock.Verify(x => x.Insert(It.IsAny<IEnumerable<PreOpClearanceChecklistDto>>()), Times.Never);
    }

    [Fact]
    public void GivenExistingClearance_WhenSaveChanges_ThenUpdateHeaderAndRewriteChecklist()
    {
        // Arrange
        var model = CreateSampleModel(withChecklist: true);
        var existingDto = PreOpClearanceDto.FromModel(model);
        _clearanceDalMock.Setup(x => x.GetData(model.ClearanceId))
            .Returns(existingDto);

        // Act
        _sut.SaveChanges(model);

        // Assert
        _clearanceDalMock.Verify(x => x.Update(It.Is<PreOpClearanceDto>(d =>
            d.ClearanceId == model.ClearanceId &&
            d.ClearanceStatus == (int)model.ClearanceStatus)), Times.Once);
        _clearanceDalMock.Verify(x => x.Insert(It.IsAny<PreOpClearanceDto>()), Times.Never);

        _checklistDalMock.Verify(x => x.Delete(model.ClearanceId), Times.Once);
        _checklistDalMock.Verify(x => x.Insert(It.Is<IEnumerable<PreOpClearanceChecklistDto>>(items =>
            items.Count() == 2)), Times.Once);
    }

    [Fact]
    public void GivenExistingClearance_WhenGetLatestByScheduleOpId_ThenReturnHydratedModel()
    {
        // Arrange
        var model = CreateSampleModel(withChecklist: true);
        var dto = PreOpClearanceDto.FromModel(model);
        var checklistDtos = new List<PreOpClearanceChecklistDto>
        {
            new(model.ClearanceId, 1, PreOpChecklistItemType.PatientIdentity, (int)ChecklistItemStatusEnum.Verified, "OK"),
            new(model.ClearanceId, 2, PreOpChecklistItemType.InformedConsent, (int)ChecklistItemStatusEnum.Cleared, "Signed")
        };

        _clearanceDalMock.Setup(x => x.GetLatestByScheduleOpId(model.ScheduleOpId))
            .Returns(dto);
        _checklistDalMock.Setup(x => x.ListData(model.ClearanceId))
            .Returns(checklistDtos);

        // Act
        var actual = _sut.GetLatestByScheduleOpId(model.ScheduleOpId);

        // Assert
        actual.HasValue.Should().BeTrue();
        actual.Value.ClearanceId.Should().Be(model.ClearanceId);
        actual.Value.ScheduleOpId.Should().Be(model.ScheduleOpId);
        actual.Value.NoUrut.Should().Be(1);
        actual.Value.ClearanceStatus.Should().Be(PreOpClearanceStatusEnum.Cleared);
        actual.Value.ChecklistItems.Should().HaveCount(2);
        actual.Value.ChecklistItems.First().ChecklistKey.Should().Be(PreOpChecklistItemType.PatientIdentity);
    }

    [Fact]
    public void GivenNoClearance_WhenGetLatestByScheduleOpId_ThenReturnNone()
    {
        // Arrange
        const string scheduleOpId = "SCH-NONE";
        _clearanceDalMock.Setup(x => x.GetLatestByScheduleOpId(scheduleOpId))
            .Returns((PreOpClearanceDto?)null);

        // Act
        var actual = _sut.GetLatestByScheduleOpId(scheduleOpId);

        // Assert
        actual.HasValue.Should().BeFalse();
        _checklistDalMock.Verify(x => x.ListData(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public void GivenScheduleOpId_WhenCountByScheduleOpId_ThenReturnCountFromDal()
    {
        // Arrange
        const string scheduleOpId = "SCH-001";
        _clearanceDalMock.Setup(x => x.CountByScheduleOpId(scheduleOpId))
            .Returns(3);

        // Act
        var actual = _sut.CountByScheduleOpId(scheduleOpId);

        // Assert
        actual.Should().Be(3);
        _clearanceDalMock.Verify(x => x.CountByScheduleOpId(scheduleOpId), Times.Once);
    }

    [Fact]
    public void GivenHybridOverrideModel_WhenSaveChanges_ThenPersistAll4HybridOverrideColumns()
    {
        // Arrange
        var model = CreateHybridOverrideModel();
        _clearanceDalMock.Setup(x => x.GetData(model.ClearanceId))
            .Returns((PreOpClearanceDto?)null);

        // Act
        _sut.SaveChanges(model);

        // Assert
        _clearanceDalMock.Verify(x => x.Insert(It.Is<PreOpClearanceDto>(d =>
            d.ClearanceId == model.ClearanceId &&
            d.ClearanceStatus == (int)PreOpClearanceStatusEnum.EmergencyOverridden &&
            d.DokterOverrideId == "DOK-OVR-01" &&
            d.OverrideRecordedByUserId == "USR-REC-01" &&
            d.AlasanOverride == "Perdarahan masif intra-abdomen butuh CITO segera" &&
            d.StatusSignOffOverrideEmr == (int)PreOpOverrideEmrSignOffStatusEnum.VerifiedByDoctor &&
            d.EmrClinicalReason == "Disahkan DPJP setelah tindakan CITO selesai" &&
            d.EmrSignOffAt == new DateTime(2026, 11, 24, 11, 30, 0))), Times.Once);
    }

    [Fact]
    public void GivenActiveClearance_WhenLoadEntity_ThenReturnHydratedModelWithHybridColumns()
    {
        // Arrange
        var model = CreateHybridOverrideModel();
        var dto = PreOpClearanceDto.FromModel(model);
        var checklistDtos = new List<PreOpClearanceChecklistDto>
        {
            new(model.ClearanceId, 1, PreOpChecklistItemType.PatientIdentity, (int)ChecklistItemStatusEnum.Verified, "OK")
        };

        _clearanceDalMock.Setup(x => x.GetData(model.ClearanceId)).Returns(dto);
        _checklistDalMock.Setup(x => x.ListData(model.ClearanceId)).Returns(checklistDtos);

        // Act
        var actual = _sut.LoadEntity(model.ClearanceId);

        // Assert
        actual.HasValue.Should().BeTrue();
        actual.Value.ClearanceId.Should().Be(model.ClearanceId);
        actual.Value.OverrideRecordedByUserId.Should().Be("USR-REC-01");
        actual.Value.StatusSignOffOverrideEmr.Should().Be(PreOpOverrideEmrSignOffStatusEnum.VerifiedByDoctor);
        actual.Value.EmrClinicalReason.Should().Be("Disahkan DPJP setelah tindakan CITO selesai");
        actual.Value.EmrSignOffAt.Should().Be(new DateTime(2026, 11, 24, 11, 30, 0));
        actual.Value.ChecklistItems.Should().HaveCount(1);
    }

    [Fact]
    public void GivenNotFoundClearance_WhenLoadEntity_ThenReturnNone()
    {
        // Arrange
        _clearanceDalMock.Setup(x => x.GetData("CLR-NONE")).Returns((PreOpClearanceDto?)null);

        // Act
        var actual = _sut.LoadEntity("CLR-NONE");

        // Assert
        actual.HasValue.Should().BeFalse();
        _checklistDalMock.Verify(x => x.ListData(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public void GivenVoidedClearance_WhenLoadEntity_ThenReturnNone()
    {
        // Arrange
        var model = CreateSampleModel(withChecklist: false);
        var voidedDto = PreOpClearanceDto.FromModel(model) with
        {
            VodUser = "USR-VOID",
            VodDate = new DateTime(2026, 11, 24, 12, 0, 0)
        };
        _clearanceDalMock.Setup(x => x.GetData(model.ClearanceId)).Returns(voidedDto);

        // Act
        var actual = _sut.LoadEntity(model.ClearanceId);

        // Assert
        actual.HasValue.Should().BeFalse();
        _checklistDalMock.Verify(x => x.ListData(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public void GivenExistingClearance_WhenGetLatestByOrderOpId_ThenReturnHydratedModel()
    {
        // Arrange
        var model = CreateHybridOverrideModel();
        var dto = PreOpClearanceDto.FromModel(model);
        var checklistDtos = new List<PreOpClearanceChecklistDto>
        {
            new(model.ClearanceId, 1, PreOpChecklistItemType.PatientIdentity, (int)ChecklistItemStatusEnum.Verified, "OK")
        };

        _clearanceDalMock.Setup(x => x.GetLatestByOrderOpId(model.OrderOpId)).Returns(dto);
        _checklistDalMock.Setup(x => x.ListData(model.ClearanceId)).Returns(checklistDtos);

        // Act
        var actual = _sut.GetLatestByOrderOpId(model.OrderOpId);

        // Assert
        actual.HasValue.Should().BeTrue();
        actual.Value.OrderOpId.Should().Be(model.OrderOpId);
        actual.Value.OverrideRecordedByUserId.Should().Be("USR-REC-01");
        actual.Value.StatusSignOffOverrideEmr.Should().Be(PreOpOverrideEmrSignOffStatusEnum.VerifiedByDoctor);
        actual.Value.ChecklistItems.Should().HaveCount(1);
    }

    [Fact]
    public void GivenNoClearance_WhenGetLatestByOrderOpId_ThenReturnNone()
    {
        // Arrange
        _clearanceDalMock.Setup(x => x.GetLatestByOrderOpId("ORD-NONE")).Returns((PreOpClearanceDto?)null);

        // Act
        var actual = _sut.GetLatestByOrderOpId("ORD-NONE");

        // Assert
        actual.HasValue.Should().BeFalse();
        _checklistDalMock.Verify(x => x.ListData(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public void GivenMultipleAttempts_WhenListByScheduleOpId_ThenReturnOrderedHydratedModels()
    {
        // Arrange
        var model1 = CreateSampleModel(withChecklist: true, clearanceId: "CLR-001", noUrut: 1);
        var model2 = CreateHybridOverrideModel(clearanceId: "CLR-002", noUrut: 2);
        var dto1 = PreOpClearanceDto.FromModel(model1);
        var dto2 = PreOpClearanceDto.FromModel(model2);

        _clearanceDalMock.Setup(x => x.ListByScheduleOpId("SCH-001")).Returns([dto1, dto2]);
        _checklistDalMock.Setup(x => x.ListData("CLR-001")).Returns([
            new("CLR-001", 1, PreOpChecklistItemType.PatientIdentity, (int)ChecklistItemStatusEnum.Verified, "OK")
        ]);
        _checklistDalMock.Setup(x => x.ListData("CLR-002")).Returns([]);

        // Act
        var actual = _sut.ListByScheduleOpId("SCH-001").ToList();

        // Assert
        actual.Should().HaveCount(2);
        actual[0].ClearanceId.Should().Be("CLR-001");
        actual[0].NoUrut.Should().Be(1);
        actual[0].ChecklistItems.Should().HaveCount(1);
        actual[1].ClearanceId.Should().Be("CLR-002");
        actual[1].NoUrut.Should().Be(2);
        actual[1].ChecklistItems.Should().BeEmpty();
    }

    [Fact]
    public void GivenPendingSignOffs_WhenListPendingEmrSignOffWithoutFilter_ThenReturnAllPending()
    {
        // Arrange
        var model = CreateHybridOverrideModel(
            statusSignOff: PreOpOverrideEmrSignOffStatusEnum.PendingEmrSignOff,
            emrClinicalReason: "",
            emrSignOffAt: new DateTime(3000, 1, 1));
        var dto = PreOpClearanceDto.FromModel(model);

        _clearanceDalMock.Setup(x => x.ListPendingEmrSignOff(null)).Returns([dto]);
        _checklistDalMock.Setup(x => x.ListData(model.ClearanceId)).Returns([]);

        // Act
        var actual = _sut.ListPendingEmrSignOff().ToList();

        // Assert
        actual.Should().HaveCount(1);
        actual[0].StatusSignOffOverrideEmr.Should().Be(PreOpOverrideEmrSignOffStatusEnum.PendingEmrSignOff);
        _clearanceDalMock.Verify(x => x.ListPendingEmrSignOff(null), Times.Once);
    }

    [Fact]
    public void GivenPendingSignOffs_WhenListPendingEmrSignOffWithDokterFilter_ThenPassFilterToDal()
    {
        // Arrange
        const string dokterId = "DOK-OVR-01";
        var model = CreateHybridOverrideModel(
            statusSignOff: PreOpOverrideEmrSignOffStatusEnum.PendingEmrSignOff,
            emrClinicalReason: "",
            emrSignOffAt: new DateTime(3000, 1, 1));
        var dto = PreOpClearanceDto.FromModel(model);

        _clearanceDalMock.Setup(x => x.ListPendingEmrSignOff(dokterId)).Returns([dto]);
        _checklistDalMock.Setup(x => x.ListData(model.ClearanceId)).Returns([]);

        // Act
        var actual = _sut.ListPendingEmrSignOff(dokterId).ToList();

        // Assert
        actual.Should().HaveCount(1);
        actual[0].DokterOverrideId.Should().Be(dokterId);
        _clearanceDalMock.Verify(x => x.ListPendingEmrSignOff(dokterId), Times.Once);
    }

    private static PreOpClearanceModel CreateSampleModel(
        bool withChecklist,
        string clearanceId = "CLR-001",
        int noUrut = 1)
    {
        var items = withChecklist
            ? new List<PreOpChecklistItemType>
            {
                new(PreOpChecklistItemType.PatientIdentity, ChecklistItemStatusEnum.Verified, "OK"),
                new(PreOpChecklistItemType.InformedConsent, ChecklistItemStatusEnum.Cleared, "Signed")
            }
            : new List<PreOpChecklistItemType>();

        return new PreOpClearanceModel(
            clearanceId: clearanceId,
            scheduleOpId: "SCH-001",
            orderOpId: "ORD-001",
            regId: "REG-001",
            noUrut: noUrut,
            clearanceStatus: PreOpClearanceStatusEnum.Cleared,
            checklistItems: items,
            verifikatorPpaId: "PPA-VER-01",
            dokterPjId: "PPA-DOK-01",
            completedAt: new DateTime(2026, 11, 24, 9, 0, 0),
            dokterOverrideId: "",
            alasanOverride: "",
            alasanNotCleared: "",
            auditTrail: AuditTrailType.Create("USR-01", new DateTime(2026, 11, 24, 8, 30, 0))
        );
    }

    private static PreOpClearanceModel CreateHybridOverrideModel(
        string clearanceId = "CLR-OVR-01",
        int noUrut = 1,
        PreOpOverrideEmrSignOffStatusEnum statusSignOff = PreOpOverrideEmrSignOffStatusEnum.VerifiedByDoctor,
        string emrClinicalReason = "Disahkan DPJP setelah tindakan CITO selesai",
        DateTime? emrSignOffAt = null)
    {
        return new PreOpClearanceModel(
            clearanceId: clearanceId,
            scheduleOpId: "SCH-001",
            orderOpId: "ORD-001",
            regId: "REG-001",
            noUrut: noUrut,
            clearanceStatus: PreOpClearanceStatusEnum.EmergencyOverridden,
            checklistItems: [],
            verifikatorPpaId: "PPA-VER-01",
            dokterPjId: "PPA-DOK-01",
            completedAt: new DateTime(2026, 11, 24, 9, 0, 0),
            dokterOverrideId: "DOK-OVR-01",
            overrideRecordedByUserId: "USR-REC-01",
            alasanOverride: "Perdarahan masif intra-abdomen butuh CITO segera",
            statusSignOffOverrideEmr: statusSignOff,
            emrClinicalReason: emrClinicalReason,
            emrSignOffAt: emrSignOffAt ?? new DateTime(2026, 11, 24, 11, 30, 0),
            alasanNotCleared: "",
            auditTrail: AuditTrailType.Create("USR-01", new DateTime(2026, 11, 24, 8, 30, 0))
        );
    }
}
