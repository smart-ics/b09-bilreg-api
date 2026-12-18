using Bilreg.Application.LabContext.LabComponentMasterFeature;
using Bilreg.Domain.LabContext.LabComponentMasterFeature;
using Bilreg.Domain.LabContext.LabResultFeature;
using FluentAssertions;
using Moq;
using Nuna.Lib.PatternHelper;
using Xunit;

namespace Bilreg.Test.LabContext.LabComponentMasterFeature;

public class LabComponentMasterUseCasesTest
{
    private readonly Mock<ILabComponentMasterRepo> _repoMock = new();

    [Fact]
    public async Task CreateHandler_WhenNewWithLoincScaleAndOptions_SavesAndReturnsResponse()
    {
        _repoMock.Setup(r => r.AllocateNextComponentId()).Returns("MLC00AA");
        _repoMock.Setup(r => r.LoadEntity(It.IsAny<ILabComponentMasterKey>())).Returns(MayBe<LabComponentMasterModel>.None);
        _repoMock.Setup(r => r.LoadByComponentCode("TEST_NOM")).Returns(MayBe<LabComponentMasterModel>.None);

        LabComponentMasterModel? saved = null;
        _repoMock.Setup(r => r.SaveChanges(It.IsAny<LabComponentMasterModel>()))
            .Callback<LabComponentMasterModel>(m => saved = m);

        var handler = new LabComponentMasterCreateHandler(_repoMock.Object);
        var cmd = new LabComponentMasterCreateCmd(
            null,
            "882-1",
            "TEST_NOM",
            "Test Nominal",
            "Tes Nominal",
            LabResultTypeEnum.Option,
            string.Empty,
            false,
            true,
            "Nominal",
            [new LabComponentOptionInput(1, "A", "Golongan A", "LA19710-5", "http://loinc.org")]);

        var response = await handler.Handle(cmd, CancellationToken.None);

        response.ComponentId.Should().Be("MLC00AA");
        response.LoincScale.Should().Be("Nominal");
        response.Options.Should().HaveCount(1);
        response.Options![0].TerminologyCode.Should().Be("LA19710-5");
        saved.Should().NotBeNull();
        saved!.LoincScale.Should().Be(LoincScaleEnum.Nominal);
    }

    [Fact]
    public async Task UpdateHandler_WhenExists_UpdatesLoincScaleAndOptions()
    {
        var existing = LabComponentMasterModel.Create(
            "MLC0069", "5196-1", "HBSAG", "HBsAg",
            LabResultTypeEnum.Option, "", true, true, "HBsAg", LoincScaleEnum.Ordinal, []);

        _repoMock.Setup(r => r.LoadEntity(It.IsAny<ILabComponentMasterKey>())).Returns(MayBe.From(existing));
        _repoMock.Setup(r => r.LoadByComponentCode("HBSAG")).Returns(MayBe.From(existing));

        var handler = new LabComponentMasterUpdateHandler(_repoMock.Object);
        var cmd = new LabComponentMasterUpdateCmd(
            "MLC0069",
            "5196-1",
            "HBSAG",
            "HBsAg",
            "HBsAg",
            LabResultTypeEnum.Option,
            string.Empty,
            true,
            true,
            "Ordinal",
            [new LabComponentOptionInput(1, "Positive", "Positif", "10828004", "http://snomed.info/sct")]);

        var response = await handler.Handle(cmd, CancellationToken.None);

        response.LoincScale.Should().Be("Ordinal");
        response.Options.Should().HaveCount(1);
        response.Options![0].TerminologySystem.Should().Be("http://snomed.info/sct");
        _repoMock.Verify(r => r.SaveChanges(It.IsAny<LabComponentMasterModel>()), Times.Once);
    }

    [Fact]
    public async Task GetHandler_ReturnsLoincScaleAndOptions()
    {
        var model = LabComponentMasterModel.Create(
            "MLC0022", "882-1", "ABO", "ABO Blood Group",
            LabResultTypeEnum.Option, "", true, true, "Golongan Darah ABO",
            LoincScaleEnum.Nominal,
            [new LabComponentOptionModel(1, "A", "Golongan A", "LA19710-5", "http://loinc.org")]);

        _repoMock.Setup(r => r.LoadEntity(It.IsAny<ILabComponentMasterKey>())).Returns(MayBe.From(model));

        var handler = new LabComponentMasterGetHandler(_repoMock.Object);
        var response = await handler.Handle(new LabComponentMasterGetQuery("MLC0022"), CancellationToken.None);

        response.LoincScale.Should().Be("Nominal");
        response.Options.Should().HaveCount(1);
    }

    [Fact]
    public async Task ListHandler_ReturnsLoincScale()
    {
        var model = LabComponentMasterModel.Create(
            "MLC0001", "718-7", "HB", "Hemoglobin",
            LabResultTypeEnum.Numeric, "g/dL", true, true, "Hemoglobin",
            LoincScaleEnum.Quantitative);

        _repoMock.Setup(r => r.ListData(It.IsAny<LabComponentMasterListFilter>())).Returns([model]);

        var handler = new LabComponentMasterListHandler(_repoMock.Object);
        var response = (await handler.Handle(new LabComponentMasterListQuery(), CancellationToken.None)).ToList();

        response.Should().HaveCount(1);
        response[0].LoincScale.Should().Be("Quantitative");
    }

    [Fact]
    public async Task CreateHandler_WithReferenceRanges_SavesAndReturnsRules()
    {
        _repoMock.Setup(r => r.AllocateNextComponentId()).Returns("MLC00AC");
        _repoMock.Setup(r => r.LoadEntity(It.IsAny<ILabComponentMasterKey>())).Returns(MayBe<LabComponentMasterModel>.None);
        _repoMock.Setup(r => r.LoadByComponentCode("HB_RULE")).Returns(MayBe<LabComponentMasterModel>.None);

        LabComponentMasterModel? saved = null;
        _repoMock.Setup(r => r.SaveChanges(It.IsAny<LabComponentMasterModel>()))
            .Callback<LabComponentMasterModel>(m => saved = m);

        var handler = new LabComponentMasterCreateHandler(_repoMock.Object);
        var cmd = new LabComponentMasterCreateCmd(
            null,
            "718-7",
            "HB_RULE",
            "Hemoglobin",
            "Hemoglobin",
            LabResultTypeEnum.Numeric,
            "g/dL",
            false,
            true,
            "Quantitative",
            null,
            [
                new LabReferenceRangeRuleInput(1, "L", LabAgeUnitEnum.Year, 15m, null, 13.0m, 17.0m, 7.0m, 20.0m),
                new LabReferenceRangeRuleInput(2, "Female", LabAgeUnitEnum.Year, 15m, null, 12.0m, 15.0m, 7.0m, 20.0m)
            ]);

        var response = await handler.Handle(cmd, CancellationToken.None);

        response.ReferenceRanges.Should().HaveCount(2);
        response.ReferenceRanges![0].Gender.Should().Be("Male");
        response.ReferenceRanges[0].ReferenceRangeText.Should().Be("13.0 - 17.0");
        response.ReferenceRanges[1].Gender.Should().Be("Female");
        saved.Should().NotBeNull();
        saved!.ReferenceRanges.Should().HaveCount(2);
    }

    [Fact]
    public async Task UpdateHandler_WithReferenceRanges_UpdatesAndReturnsRules()
    {
        var existing = LabComponentMasterModel.Create(
            "MLC0001", "718-7", "HB", "Hemoglobin",
            LabResultTypeEnum.Numeric, "g/dL", true, true, "Hemoglobin", LoincScaleEnum.Quantitative);

        _repoMock.Setup(r => r.LoadEntity(It.IsAny<ILabComponentMasterKey>())).Returns(MayBe.From(existing));
        _repoMock.Setup(r => r.LoadByComponentCode("HB")).Returns(MayBe.From(existing));

        var handler = new LabComponentMasterUpdateHandler(_repoMock.Object);
        var cmd = new LabComponentMasterUpdateCmd(
            "MLC0001",
            "718-7",
            "HB",
            "Hemoglobin",
            "Hemoglobin",
            LabResultTypeEnum.Numeric,
            "g/dL",
            true,
            true,
            "Quantitative",
            null,
            [new LabReferenceRangeRuleInput(1, "Any", LabAgeUnitEnum.Day, 0m, 7m, 14.5m, 22.5m, 10.0m, 25.0m)]);

        var response = await handler.Handle(cmd, CancellationToken.None);

        response.ReferenceRanges.Should().HaveCount(1);
        response.ReferenceRanges![0].AgeUnit.Should().Be((int)LabAgeUnitEnum.Day);
        response.ReferenceRanges[0].CritLow.Should().Be(10.0m);
        _repoMock.Verify(r => r.SaveChanges(It.Is<LabComponentMasterModel>(m => m.ReferenceRanges.Count == 1)), Times.Once);
    }

    [Fact]
    public async Task GetHandler_ReturnsOrderedReferenceRanges()
    {
        var model = LabComponentMasterModel.Create(
            "MLC0001", "718-7", "HB", "Hemoglobin",
            LabResultTypeEnum.Numeric, "g/dL", true, true, "Hemoglobin",
            LoincScaleEnum.Quantitative,
            [],
            [
                new LabReferenceRangeRuleModel(2, LabReferenceGenderEnum.Female, LabAgeUnitEnum.Year, 15m, null, 12m, 15m),
                new LabReferenceRangeRuleModel(1, LabReferenceGenderEnum.Male, LabAgeUnitEnum.Year, 15m, null, 13m, 17m)
            ]);

        _repoMock.Setup(r => r.LoadEntity(It.IsAny<ILabComponentMasterKey>())).Returns(MayBe.From(model));

        var handler = new LabComponentMasterGetHandler(_repoMock.Object);
        var response = await handler.Handle(new LabComponentMasterGetQuery("MLC0001"), CancellationToken.None);

        response.ReferenceRanges.Should().HaveCount(2);
        response.ReferenceRanges![0].RuleNo.Should().Be(1);
        response.ReferenceRanges[1].RuleNo.Should().Be(2);
    }

    [Fact]
    public async Task DeleteHandler_WhenUnusedAndNotSystem_DeletesComponent()
    {
        var model = LabComponentMasterModel.Create(
            "MLC0099", "718-7", "CUSTOM", "Custom Test",
            LabResultTypeEnum.Numeric, "g/dL", false, true);
        _repoMock.Setup(r => r.LoadEntity(It.IsAny<ILabComponentMasterKey>())).Returns(MayBe.From(model));
        _repoMock.Setup(r => r.IsUsed(It.IsAny<ILabComponentMasterKey>())).Returns(false);

        var handler = new LabComponentMasterDeleteHandler(_repoMock.Object);
        await handler.Handle(new LabComponentMasterDeleteCmd("MLC0099"), CancellationToken.None);

        _repoMock.Verify(r => r.Delete(It.Is<ILabComponentMasterKey>(k => k.ComponentId == "MLC0099")), Times.Once);
    }

    [Fact]
    public async Task DeleteHandler_WhenSystemComponent_ThrowsInvalidOperationException()
    {
        var model = LabComponentMasterModel.Create(
            "MLC0001", "718-7", "HB", "Hemoglobin",
            LabResultTypeEnum.Numeric, "g/dL", true, true);
        _repoMock.Setup(r => r.LoadEntity(It.IsAny<ILabComponentMasterKey>())).Returns(MayBe.From(model));

        var handler = new LabComponentMasterDeleteHandler(_repoMock.Object);
        var act = () => handler.Handle(new LabComponentMasterDeleteCmd("MLC0001"), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        _repoMock.Verify(r => r.Delete(It.IsAny<ILabComponentMasterKey>()), Times.Never);
    }

    [Fact]
    public async Task DeleteHandler_WhenUsed_ThrowsInvalidOperationException()
    {
        var model = LabComponentMasterModel.Create(
            "MLC0099", "718-7", "CUSTOM", "Custom Test",
            LabResultTypeEnum.Numeric, "g/dL", false, true);
        _repoMock.Setup(r => r.LoadEntity(It.IsAny<ILabComponentMasterKey>())).Returns(MayBe.From(model));
        _repoMock.Setup(r => r.IsUsed(It.IsAny<ILabComponentMasterKey>())).Returns(true);

        var handler = new LabComponentMasterDeleteHandler(_repoMock.Object);
        var act = () => handler.Handle(new LabComponentMasterDeleteCmd("MLC0099"), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        _repoMock.Verify(r => r.Delete(It.IsAny<ILabComponentMasterKey>()), Times.Never);
    }
}
