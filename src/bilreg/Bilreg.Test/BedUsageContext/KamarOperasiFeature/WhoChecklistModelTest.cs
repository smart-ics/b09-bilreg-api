using Bilreg.Domain.BedUsageContext.KamarOperasiFeature;
using FluentAssertions;

namespace Bilreg.Test.BedUsageContext.KamarOperasiFeature;

public class WhoChecklistModelTest
{
    [Fact]
    public void Create_WithAllCompletedFlags_ShouldSetPropertiesAndBeComplete()
    {
        var completedAt = new DateTime(2026, 12, 14, 10, 30, 0);

        var sut = new WhoChecklistModel(
            statusTimeOut: true,
            statusSignOut: true,
            kelengkapanKassa: true,
            pengambilanSpesimen: "SPEC-001",
            completedAt: completedAt);

        sut.StatusTimeOut.Should().BeTrue();
        sut.StatusSignOut.Should().BeTrue();
        sut.KelengkapanKassa.Should().BeTrue();
        sut.PengambilanSpesimen.Should().Be("SPEC-001");
        sut.CompletedAt.Should().Be(completedAt);
        sut.IsComplete.Should().BeTrue();
    }

    [Fact]
    public void Create_SignOutBeforeTimeOut_ShouldThrowSafetyChecklistIncomplete()
    {
        var act = () => new WhoChecklistModel(
            statusTimeOut: false,
            statusSignOut: true,
            kelengkapanKassa: false);

        act.Should().Throw<KmoBusinessException>()
            .Which.Code.Should().Be("KMO_SAFETY_CHECKLIST_INCOMPLETE");
    }

    [Fact]
    public void Create_WithCompletedAtWhenIncomplete_ShouldThrowSafetyChecklistIncomplete()
    {
        var act = () => new WhoChecklistModel(
            statusTimeOut: true,
            statusSignOut: false,
            kelengkapanKassa: true,
            completedAt: new DateTime(2026, 12, 14, 10, 30, 0));

        act.Should().Throw<KmoBusinessException>()
            .Which.Code.Should().Be("KMO_SAFETY_CHECKLIST_INCOMPLETE");
    }

    [Fact]
    public void Create_WithSentinelCompletedAt_ShouldThrowInvalidTimestamp()
    {
        var act = () => new WhoChecklistModel(
            statusTimeOut: true,
            statusSignOut: true,
            kelengkapanKassa: true,
            completedAt: new DateTime(3000, 1, 1));

        act.Should().Throw<KmoBusinessException>()
            .Which.Code.Should().Be("KMO_INVALID_TIMESTAMP");
    }

    [Fact]
    public void Complete_WhenChecklistComplete_ShouldSetCompletedAt()
    {
        var sut = new WhoChecklistModel(true, true, true, "SPEC-002");
        var completedAt = new DateTime(2026, 12, 14, 11, 0, 0);

        sut.Complete(completedAt);

        sut.CompletedAt.Should().Be(completedAt);
    }

    [Fact]
    public void ValidateForRoomOut_WhenKassaIncomplete_ShouldThrowSafetyChecklistIncomplete()
    {
        var sut = new WhoChecklistModel(true, true, false);

        var act = () => sut.ValidateForRoomOut();

        act.Should().Throw<KmoBusinessException>()
            .Which.Code.Should().Be("KMO_SAFETY_CHECKLIST_INCOMPLETE");
    }

    [Fact]
    public void ToJson_AndFromJson_ShouldRoundTripAllFields()
    {
        var completedAt = new DateTime(2026, 12, 14, 12, 0, 0);
        var original = new WhoChecklistModel(true, true, true, "  SPEC-003  ", completedAt);

        var json = original.ToJson();
        var parsed = WhoChecklistModel.FromJson(json);

        parsed.Should().NotBeNull();
        parsed!.StatusTimeOut.Should().BeTrue();
        parsed.StatusSignOut.Should().BeTrue();
        parsed.KelengkapanKassa.Should().BeTrue();
        parsed.PengambilanSpesimen.Should().Be("SPEC-003");
        parsed.CompletedAt.Should().Be(completedAt);
        parsed.IsComplete.Should().BeTrue();
    }
}
