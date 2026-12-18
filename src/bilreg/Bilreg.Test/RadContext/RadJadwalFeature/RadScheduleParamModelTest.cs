using Bilreg.Domain.RadContext.RadJadwalFeature;
using FluentAssertions;
using Xunit;

namespace Bilreg.Test.RadContext.RadJadwalFeature;

public class RadScheduleParamModelTest
{
    [Fact]
    public void Create_WithValidInput_NormalizesFieldsAndGeneratesId()
    {
        var now = new DateTime(2026, 12, 18, 9, 0, 0);

        var model = RadScheduleParamModel.Create(
            modality: " ct ",
            tarifId: " TRF001 ",
            tarifName: " CT Scan Kepala ",
            durationMinutes: 30,
            turnaroundBufferMinutes: 15,
            preparationNotes: " Puasa 4 jam ",
            labRequirements: " Ureum, Kreatinin ",
            isActive: true,
            userId: "USR01",
            createdAt: now);

        model.ScheduleParamId.Should().StartWith(RadScheduleParamModel.IdPrefix);
        model.Modality.Should().Be("CT");
        model.TarifId.Should().Be("TRF001");
        model.TarifName.Should().Be("CT Scan Kepala");
        model.DurationMinutes.Should().Be(30);
        model.TurnaroundBufferMinutes.Should().Be(15);
        model.PreparationNotes.Should().Be("Puasa 4 jam");
        model.LabRequirements.Should().Be("Ureum, Kreatinin");
        model.IsActive.Should().BeTrue();
        model.AuditTrail.Created.UserId.Should().Be("USR01");
        model.AuditTrail.Created.Timestamp.Should().Be(now);
    }

    [Fact]
    public void Create_WithEmptyTarifId_ClearsTarifName()
    {
        var model = RadScheduleParamModel.Create(
            modality: "mri",
            tarifId: "",
            tarifName: "Ignored Name",
            durationMinutes: 45,
            turnaroundBufferMinutes: 10,
            preparationNotes: null,
            labRequirements: null,
            isActive: true,
            userId: "USR01",
            createdAt: DateTime.Now);

        model.Modality.Should().Be("MRI");
        model.TarifId.Should().BeEmpty();
        model.TarifName.Should().BeEmpty();
        model.PreparationNotes.Should().BeEmpty();
        model.LabRequirements.Should().BeEmpty();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Create_WithNonPositiveDuration_ThrowsArgumentException(int duration)
    {
        var act = () => RadScheduleParamModel.Create(
            modality: "CT",
            tarifId: "",
            tarifName: "",
            durationMinutes: duration,
            turnaroundBufferMinutes: 10,
            preparationNotes: "",
            labRequirements: "",
            isActive: true,
            userId: "USR01");

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Create_WithNegativeBuffer_ThrowsArgumentException()
    {
        var act = () => RadScheduleParamModel.Create(
            modality: "CT",
            tarifId: "",
            tarifName: "",
            durationMinutes: 20,
            turnaroundBufferMinutes: -1,
            preparationNotes: "",
            labRequirements: "",
            isActive: true,
            userId: "USR01");

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Update_UpdatesFieldsAndModifiedAuditTrail()
    {
        var createdAt = new DateTime(2026, 12, 18, 8, 0, 0);
        var updatedAt = new DateTime(2026, 12, 18, 10, 30, 0);

        var original = RadScheduleParamModel.Create(
            modality: "CT",
            tarifId: "",
            tarifName: "",
            durationMinutes: 20,
            turnaroundBufferMinutes: 10,
            preparationNotes: "Awal",
            labRequirements: "",
            isActive: true,
            userId: "USR01",
            createdAt: createdAt);

        var updated = original.Update(
            modality: "CT",
            tarifId: "TRF002",
            tarifName: "CT Abdomen",
            durationMinutes: 40,
            turnaroundBufferMinutes: 15,
            preparationNotes: "Puasa 6 jam",
            labRequirements: "eGFR",
            isActive: false,
            userId: "USR02",
            updatedAt: updatedAt);

        updated.ScheduleParamId.Should().Be(original.ScheduleParamId);
        updated.TarifId.Should().Be("TRF002");
        updated.TarifName.Should().Be("CT Abdomen");
        updated.DurationMinutes.Should().Be(40);
        updated.TurnaroundBufferMinutes.Should().Be(15);
        updated.PreparationNotes.Should().Be("Puasa 6 jam");
        updated.LabRequirements.Should().Be("eGFR");
        updated.IsActive.Should().BeFalse();
        updated.AuditTrail.Created.UserId.Should().Be("USR01");
        updated.AuditTrail.Modified.UserId.Should().Be("USR02");
        updated.AuditTrail.Modified.Timestamp.Should().Be(updatedAt);
    }
}
