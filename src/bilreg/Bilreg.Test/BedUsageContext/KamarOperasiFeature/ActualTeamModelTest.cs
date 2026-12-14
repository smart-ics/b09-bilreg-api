using Bilreg.Domain.BedUsageContext.KamarOperasiFeature;
using FluentAssertions;

namespace Bilreg.Test.BedUsageContext.KamarOperasiFeature;

public class ActualTeamModelTest
{
    private static readonly DateTime Now = new(2026, 12, 14, 9, 0, 0);

    [Fact]
    public void Create_WithValidCoreTeamAndAssistants_ShouldPopulateAllFieldsAndAuditTrail()
    {
        var sut = ActualTeamModel.Create(
            operatorId: "DR-OP-01",
            anesthesiologistId: "DR-AN-01",
            nurseTeamIds: ["NS-01", "NS-02", "NS-01"],
            assistantIds: ["AST-01"],
            actorId: "USER-01",
            timestamp: Now);

        sut.OperatorId.Should().Be("DR-OP-01");
        sut.AnesthesiologistId.Should().Be("DR-AN-01");
        sut.NurseTeamIds.Should().Equal("NS-01", "NS-02");
        sut.AssistantIds.Should().Equal("AST-01");
        sut.HasCoreTeam().Should().BeTrue();
        sut.AuditTrail.Created.UserId.Should().Be("USER-01");
        sut.AuditTrail.Created.Timestamp.Should().Be(Now);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithMissingOperatorId_ShouldThrowCoreTeamIncomplete(string operatorId)
    {
        var act = () => ActualTeamModel.Create(
            operatorId,
            "DR-AN-01",
            ["NS-01"],
            null,
            "USER-01",
            Now);

        act.Should().Throw<KmoBusinessException>()
            .Which.Code.Should().Be("KMO_CORE_TEAM_INCOMPLETE");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_WithMissingAnesthesiologistId_ShouldThrowCoreTeamIncomplete(string anesthesiologistId)
    {
        var act = () => ActualTeamModel.Create(
            "DR-OP-01",
            anesthesiologistId,
            ["NS-01"],
            null,
            "USER-01",
            Now);

        act.Should().Throw<KmoBusinessException>()
            .Which.Code.Should().Be("KMO_CORE_TEAM_INCOMPLETE");
    }

    [Fact]
    public void Create_WithEmptyNurseTeamIds_ShouldThrowCoreTeamIncomplete()
    {
        var act = () => ActualTeamModel.Create(
            "DR-OP-01",
            "DR-AN-01",
            Array.Empty<string>(),
            null,
            "USER-01",
            Now);

        act.Should().Throw<KmoBusinessException>()
            .Which.Code.Should().Be("KMO_CORE_TEAM_INCOMPLETE");
    }

    [Fact]
    public void Create_WithBlankAssistantId_ShouldThrowCoreTeamIncomplete()
    {
        var act = () => ActualTeamModel.Create(
            "DR-OP-01",
            "DR-AN-01",
            ["NS-01"],
            ["AST-01", "  "],
            "USER-01",
            Now);

        act.Should().Throw<KmoBusinessException>()
            .Which.Code.Should().Be("KMO_CORE_TEAM_INCOMPLETE");
    }

    [Fact]
    public void UpdateTeam_ShouldUpdateMembersAndModifiedAuditTrail()
    {
        var sut = ActualTeamModel.Create(
            "DR-OP-01",
            "DR-AN-01",
            ["NS-01"],
            ["AST-01"],
            "USER-01",
            Now);
        var modifiedAt = Now.AddMinutes(30);

        sut.UpdateTeam(
            "DR-OP-02",
            "DR-AN-02",
            ["NS-02", "NS-03"],
            Array.Empty<string>(),
            "USER-02",
            modifiedAt);

        sut.OperatorId.Should().Be("DR-OP-02");
        sut.AnesthesiologistId.Should().Be("DR-AN-02");
        sut.NurseTeamIds.Should().Equal("NS-02", "NS-03");
        sut.AssistantIds.Should().BeEmpty();
        sut.AuditTrail.Modified.UserId.Should().Be("USER-02");
        sut.AuditTrail.Modified.Timestamp.Should().Be(modifiedAt);
    }

    [Fact]
    public void ToJson_AndFromJson_ShouldRoundTripCoreTeamAndAssistants()
    {
        var original = ActualTeamModel.Create(
            "DR-OP-01",
            "DR-AN-01",
            ["NS-01", "NS-02"],
            ["AST-01"],
            "USER-01",
            Now);

        var json = original.ToJson();
        var parsed = ActualTeamModel.FromJson(json);

        parsed.Should().NotBeNull();
        parsed!.OperatorId.Should().Be("DR-OP-01");
        parsed.AnesthesiologistId.Should().Be("DR-AN-01");
        parsed.NurseTeamIds.Should().Equal("NS-01", "NS-02");
        parsed.AssistantIds.Should().Equal("AST-01");
        parsed.HasCoreTeam().Should().BeTrue();
    }
}
