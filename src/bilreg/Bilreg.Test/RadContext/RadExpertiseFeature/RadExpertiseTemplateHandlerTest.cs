using Bilreg.Application.RadContext.RadExpertiseFeature;
using Bilreg.Domain.RadContext.RadExpertiseFeature;
using Bilreg.Domain.Shared.Helpers;
using Bilreg.Test.Shared;
using FluentAssertions;
using Moq;
using Nuna.Lib.PatternHelper;
using Xunit;

namespace Bilreg.Test.RadContext.RadExpertiseFeature;

public class RadExpertiseTemplateHandlerTest
{
    private readonly Mock<IRadExpertiseTemplateDal> _dalMock = new();
    private readonly Mock<ISequencer> _sequencerMock = new();
    private readonly DateTime _now = new(2026, 12, 18, 9, 30, 0);

    public RadExpertiseTemplateHandlerTest()
    {
        _sequencerMock
            .Setup(s => s.GetNextNoUrut(RadExpertiseTemplateModel.TemplateNoPrefix))
            .Returns(1);
    }

    [Fact]
    public async Task Create_ValidRequest_InsertsAndReturnsDto()
    {
        var sut = new RadExpertiseTemplateCreateHandler(
            _dalMock.Object,
            _sequencerMock.Object,
            new TestTglJamProvider(_now));

        var cmd = new RadExpertiseTemplateCreateCmd(
            TemplateName: "CT Thorax Normal",
            Modality: "CT",
            TarifId: "TRF001",
            TarifName: "CT Scan Thorax",
            FindingsTemplate: "Parenkim paru normal.",
            ImpressionTemplate: "CT Thorax normal.",
            RecommendationTemplate: "Tidak ada.",
            UserId: "RAD01");

        var result = await sut.Handle(cmd, CancellationToken.None);

        result.TemplateId.Should().Be("RET0000001");
        result.TemplateName.Should().Be("CT Thorax Normal");
        result.Modality.Should().Be("CT");
        result.TarifId.Should().Be("TRF001");
        result.IsActive.Should().BeTrue();
        result.CrtUser.Should().Be("RAD01");
        result.CrtDate.Should().Be(_now);
        result.UpdUser.Should().Be("RAD01");
        result.UpdDate.Should().Be(_now);

        _dalMock.Verify(d => d.Insert(It.Is<RadExpertiseTemplateDto>(
            x => x.TemplateId == "RET0000001" && x.TemplateName == "CT Thorax Normal")), Times.Once);
    }

    [Theory]
    [InlineData("", "CT")]
    [InlineData("Template Valid", "")]
    [InlineData("Template Valid", "INVALID_MOD")]
    public async Task Create_MissingOrInvalidRequiredFields_ThrowsArgumentException(
        string templateName,
        string modality)
    {
        var sut = new RadExpertiseTemplateCreateHandler(
            _dalMock.Object,
            _sequencerMock.Object,
            new TestTglJamProvider(_now));

        var cmd = new RadExpertiseTemplateCreateCmd(
            TemplateName: templateName,
            Modality: modality);

        var act = () => sut.Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<ArgumentException>();
        _dalMock.Verify(d => d.Insert(It.IsAny<RadExpertiseTemplateDto>()), Times.Never);
    }

    [Fact]
    public async Task Update_ExistingTemplate_UpdatesAndReturnsDto()
    {
        var createdTime = _now.AddDays(-1);
        var existing = new RadExpertiseTemplateDto(
            TemplateId: "RET0000001",
            TemplateName: "Old Name",
            Modality: "CT",
            TarifId: "",
            TarifName: "",
            FindingsTemplate: "Old findings",
            ImpressionTemplate: "Old impression",
            RecommendationTemplate: "",
            IsActive: true,
            CrtUser: "RAD01",
            CrtDate: createdTime,
            UpdUser: "RAD01",
            UpdDate: createdTime);

        _dalMock.Setup(d => d.GetData("RET0000001")).Returns(existing);

        var sut = new RadExpertiseTemplateUpdateHandler(
            _dalMock.Object,
            new TestTglJamProvider(_now));

        var cmd = new RadExpertiseTemplateUpdateCmd(
            TemplateId: "RET0000001",
            TemplateName: "New Name",
            Modality: "MRI",
            TarifId: "TRF002",
            TarifName: "MRI Brain",
            FindingsTemplate: "New findings",
            ImpressionTemplate: "New impression",
            RecommendationTemplate: "Follow up",
            IsActive: false,
            UserId: "RAD02");

        var result = await sut.Handle(cmd, CancellationToken.None);

        result.TemplateId.Should().Be("RET0000001");
        result.TemplateName.Should().Be("New Name");
        result.Modality.Should().Be("MR");
        result.TarifId.Should().Be("TRF002");
        result.IsActive.Should().BeFalse();
        result.CrtUser.Should().Be("RAD01");
        result.CrtDate.Should().Be(createdTime);
        result.UpdUser.Should().Be("RAD02");
        result.UpdDate.Should().Be(_now);

        _dalMock.Verify(d => d.Update(It.Is<RadExpertiseTemplateDto>(
            x => x.TemplateId == "RET0000001" && x.TemplateName == "New Name" && !x.IsActive)), Times.Once);
    }

    [Fact]
    public async Task Update_NotFound_ThrowsKeyNotFoundException()
    {
        _dalMock.Setup(d => d.GetData("RET9999999")).Returns((RadExpertiseTemplateDto?)null);

        var sut = new RadExpertiseTemplateUpdateHandler(
            _dalMock.Object,
            new TestTglJamProvider(_now));

        var cmd = new RadExpertiseTemplateUpdateCmd(
            TemplateId: "RET9999999",
            TemplateName: "Name",
            Modality: "CT");

        var act = () => sut.Handle(cmd, CancellationToken.None);

        await act.Should().ThrowAsync<KeyNotFoundException>();
        _dalMock.Verify(d => d.Update(It.IsAny<RadExpertiseTemplateDto>()), Times.Never);
    }

    [Fact]
    public async Task Delete_ExistingTemplate_DeletesRecord()
    {
        var existing = new RadExpertiseTemplateDto(
            TemplateId: "RET0000001",
            TemplateName: "CT Kepala",
            Modality: "CT",
            TarifId: "",
            TarifName: "",
            FindingsTemplate: "",
            ImpressionTemplate: "",
            RecommendationTemplate: "",
            IsActive: true,
            CrtUser: "RAD01",
            CrtDate: _now,
            UpdUser: "RAD01",
            UpdDate: _now);

        _dalMock.Setup(d => d.GetData("RET0000001")).Returns(existing);

        var sut = new RadExpertiseTemplateDeleteHandler(_dalMock.Object);
        await sut.Handle(new RadExpertiseTemplateDeleteCmd("RET0000001"), CancellationToken.None);

        _dalMock.Verify(d => d.Delete("RET0000001"), Times.Once);
    }

    [Fact]
    public async Task Delete_NotFound_ThrowsKeyNotFoundException()
    {
        _dalMock.Setup(d => d.GetData("RET9999999")).Returns((RadExpertiseTemplateDto?)null);

        var sut = new RadExpertiseTemplateDeleteHandler(_dalMock.Object);
        var act = () => sut.Handle(new RadExpertiseTemplateDeleteCmd("RET9999999"), CancellationToken.None);

        await act.Should().ThrowAsync<KeyNotFoundException>();
        _dalMock.Verify(d => d.Delete(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task List_ForwardsFiltersToDal()
    {
        var expected = new[]
        {
            new RadExpertiseTemplateDto(
                "RET0000001", "Template A", "CT", "TRF001", "CT Scan",
                "F", "I", "R", true, "RAD01", _now, "RAD01", _now)
        };

        _dalMock
            .Setup(d => d.ListData("CT", "TRF001", false, null, true))
            .Returns(expected);

        var sut = new RadExpertiseTemplateListHandler(_dalMock.Object);
        var result = await sut.Handle(
            new RadExpertiseTemplateListQuery(" CT ", " TRF001 ", false),
            CancellationToken.None);

        result.Should().BeEquivalentTo(expected);
        _dalMock.Verify(d => d.ListData("CT", "TRF001", false, null, true), Times.Once);
    }

    [Fact]
    public async Task List_WithOwnerUserId_ForwardsTrimmedOwnerAndIncludeGlobal()
    {
        var expected = new[]
        {
            new RadExpertiseTemplateDto(
                "RET0000002", "Template Personal", "US", "", "",
                "F", "", "", true, "dr.yani", _now, "dr.yani", _now, "dr.yani")
        };

        _dalMock
            .Setup(d => d.ListData("US", null, true, "dr.yani", false))
            .Returns(expected);

        var sut = new RadExpertiseTemplateListHandler(_dalMock.Object);
        var result = await sut.Handle(
            new RadExpertiseTemplateListQuery("US", null, true, " dr.yani ", false),
            CancellationToken.None);

        result.Should().BeEquivalentTo(expected);
        _dalMock.Verify(d => d.ListData("US", null, true, "dr.yani", false), Times.Once);
    }

    [Fact]
    public async Task Get_ReturnsDtoFromDal()
    {
        var expected = new RadExpertiseTemplateDto(
            "RET0000001", "Template A", "CT", "", "",
            "F", "I", "R", true, "RAD01", _now, "RAD01", _now);

        _dalMock.Setup(d => d.GetData("RET0000001")).Returns(expected);

        var sut = new RadExpertiseTemplateGetHandler(_dalMock.Object);
        var result = await sut.Handle(new RadExpertiseTemplateGetQuery("RET0000001"), CancellationToken.None);

        result.Should().Be(expected);
    }
}
