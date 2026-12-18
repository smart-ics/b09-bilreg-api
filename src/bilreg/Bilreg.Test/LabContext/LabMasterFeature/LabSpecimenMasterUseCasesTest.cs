using Bilreg.Application.LabContext.LabMasterFeature;
using Bilreg.Domain.LabContext.LabMasterFeature;
using Bilreg.Test.Shared;
using FluentAssertions;
using Moq;
using Nuna.Lib.PatternHelper;
using Nuna.Lib.ValidationHelper;
using Xunit;

namespace Bilreg.Test.LabContext.LabMasterFeature;

public class LabSpecimenMasterUseCasesTest
{
    private static readonly DateTime FixedNow = new(2026, 12, 16, 10, 30, 0);
    private readonly Mock<ILabSpecimenMasterRepo> _repoMock = new();
    private readonly ITglJamProvider _clock = new TestTglJamProvider(FixedNow);

    [Fact]
    public async Task CreateHandler_WhenNew_CreatesAndReturnsResponse()
    {
        _repoMock.Setup(r => r.LoadEntity(It.IsAny<ILabSpecimenKey>())).Returns(MayBe<LabSpecimenMasterModel>.None);
        LabSpecimenMasterModel? saved = null;
        _repoMock.Setup(r => r.SaveChanges(It.IsAny<LabSpecimenMasterModel>()))
            .Callback<LabSpecimenMasterModel>(m => saved = m);

        var handler = new LabSpecimenMasterCreateHandler(_repoMock.Object, _clock);
        var cmd = new LabSpecimenMasterCreateCmd("SPM-SERUM", "SERUM", "Serum", "119364003", true, "admin1");

        var response = await handler.Handle(cmd, CancellationToken.None);

        response.SpecimenId.Should().Be("SPM-SERUM");
        response.SpecimenCode.Should().Be("SERUM");
        response.SpecimenName.Should().Be("Serum");
        response.SnomedCode.Should().Be("119364003");
        response.IsActive.Should().BeTrue();
        saved.Should().NotBeNull();
        saved!.AuditTrail.Created.Timestamp.Should().Be(FixedNow);
    }

    [Fact]
    public async Task CreateHandler_WhenAlreadyExists_ThrowsInvalidOperationException()
    {
        var existing = LabSpecimenMasterModel.Create("SPM-SERUM", "SERUM", "Serum", "119364003", true, "admin1");
        _repoMock.Setup(r => r.LoadEntity(It.IsAny<ILabSpecimenKey>())).Returns(MayBe.From(existing));

        var handler = new LabSpecimenMasterCreateHandler(_repoMock.Object, _clock);
        var cmd = new LabSpecimenMasterCreateCmd("SPM-SERUM", "SERUM", "Serum", "119364003", true, "admin1");

        var act = () => handler.Handle(cmd, CancellationToken.None);
        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task UpdateHandler_WhenExists_UpdatesAndReturnsResponse()
    {
        var existing = LabSpecimenMasterModel.Create("SPM-SERUM", "SERUM", "Serum", "119364003", true, "admin1");
        _repoMock.Setup(r => r.LoadEntity(It.IsAny<ILabSpecimenKey>())).Returns(MayBe.From(existing));
        LabSpecimenMasterModel? saved = null;
        _repoMock.Setup(r => r.SaveChanges(It.IsAny<LabSpecimenMasterModel>()))
            .Callback<LabSpecimenMasterModel>(m => saved = m);

        var handler = new LabSpecimenMasterUpdateHandler(_repoMock.Object, _clock);
        var cmd = new LabSpecimenMasterUpdateCmd("SPM-SERUM", "SERUM_2", "Serum V2", "119364003", false, "admin2");

        var response = await handler.Handle(cmd, CancellationToken.None);

        response.SpecimenCode.Should().Be("SERUM_2");
        response.SpecimenName.Should().Be("Serum V2");
        response.IsActive.Should().BeFalse();
        saved!.AuditTrail.Modified.UserId.Should().Be("admin2");
        saved.AuditTrail.Modified.Timestamp.Should().Be(FixedNow);
    }

    [Fact]
    public async Task UpdateHandler_WhenNotFound_ThrowsKeyNotFoundException()
    {
        _repoMock.Setup(r => r.LoadEntity(It.IsAny<ILabSpecimenKey>())).Returns(MayBe<LabSpecimenMasterModel>.None);

        var handler = new LabSpecimenMasterUpdateHandler(_repoMock.Object, _clock);
        var cmd = new LabSpecimenMasterUpdateCmd("SPM-MISSING", "X", "Missing", "", true, "admin1");

        var act = () => handler.Handle(cmd, CancellationToken.None);
        await act.Should().ThrowAsync<KeyNotFoundException>();
    }

    [Fact]
    public async Task GetHandler_WhenExists_ReturnsResponse()
    {
        var existing = LabSpecimenMasterModel.Create("SPM-URINE", "URINE", "Urine", "122575003", true, "admin1");
        _repoMock.Setup(r => r.LoadEntity(It.IsAny<ILabSpecimenKey>())).Returns(MayBe.From(existing));

        var handler = new LabSpecimenMasterGetHandler(_repoMock.Object);
        var response = await handler.Handle(new LabSpecimenMasterGetQuery("SPM-URINE"), CancellationToken.None);

        response.SpecimenId.Should().Be("SPM-URINE");
        response.SnomedCode.Should().Be("122575003");
    }

    [Fact]
    public async Task GetHandler_WhenNotFound_ThrowsKeyNotFoundException()
    {
        _repoMock.Setup(r => r.LoadEntity(It.IsAny<ILabSpecimenKey>())).Returns(MayBe<LabSpecimenMasterModel>.None);

        var handler = new LabSpecimenMasterGetHandler(_repoMock.Object);
        var act = () => handler.Handle(new LabSpecimenMasterGetQuery("SPM-MISSING"), CancellationToken.None);

        await act.Should().ThrowAsync<KeyNotFoundException>();
    }

    [Fact]
    public async Task ListHandler_ReturnsAllSpecimens()
    {
        var list = new List<LabSpecimenMasterModel>
        {
            LabSpecimenMasterModel.Create("SPM-SERUM", "SERUM", "Serum", "119364003", true, "u1", FixedNow),
            LabSpecimenMasterModel.Create("SPM-URINE", "URINE", "Urine", "122575003", true, "u1", FixedNow)
        };
        _repoMock.Setup(r => r.ListData()).Returns(list);

        var handler = new LabSpecimenMasterListHandler(_repoMock.Object);
        var result = (await handler.Handle(new LabSpecimenMasterListQuery(), CancellationToken.None)).ToList();

        result.Should().HaveCount(2);
        result[0].SnomedCode.Should().Be("119364003");
        result[1].SnomedCode.Should().Be("122575003");
    }

    [Fact]
    public async Task DeleteHandler_WhenUnused_DeletesSpecimen()
    {
        var existing = LabSpecimenMasterModel.Create("SPM-URINE", "URINE", "Urine", "122575003", true, "u1", FixedNow);
        _repoMock.Setup(r => r.LoadEntity(It.IsAny<ILabSpecimenKey>())).Returns(MayBe.From(existing));
        _repoMock.Setup(r => r.IsUsed(It.IsAny<ILabSpecimenKey>())).Returns(false);

        var handler = new LabSpecimenMasterDeleteHandler(_repoMock.Object);
        await handler.Handle(new LabSpecimenMasterDeleteCmd("SPM-URINE"), CancellationToken.None);

        _repoMock.Verify(r => r.Delete(It.Is<ILabSpecimenKey>(k => k.SpecimenId == "SPM-URINE")), Times.Once);
    }

    [Fact]
    public async Task DeleteHandler_WhenUsed_ThrowsInvalidOperationException()
    {
        var existing = LabSpecimenMasterModel.Create("SPM-URINE", "URINE", "Urine", "122575003", true, "u1", FixedNow);
        _repoMock.Setup(r => r.LoadEntity(It.IsAny<ILabSpecimenKey>())).Returns(MayBe.From(existing));
        _repoMock.Setup(r => r.IsUsed(It.IsAny<ILabSpecimenKey>())).Returns(true);

        var handler = new LabSpecimenMasterDeleteHandler(_repoMock.Object);
        var act = () => handler.Handle(new LabSpecimenMasterDeleteCmd("SPM-URINE"), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        _repoMock.Verify(r => r.Delete(It.IsAny<ILabSpecimenKey>()), Times.Never);
    }
}
