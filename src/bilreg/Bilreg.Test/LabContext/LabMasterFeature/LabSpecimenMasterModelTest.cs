using Bilreg.Domain.LabContext.LabMasterFeature;
using FluentAssertions;
using Xunit;

namespace Bilreg.Test.LabContext.LabMasterFeature;

public class LabSpecimenMasterModelTest
{
    [Fact]
    public void Create_WithValidData_SetsPropertiesAndAuditTrail()
    {
        var now = new DateTime(2026, 12, 16, 10, 0, 0);
        var model = LabSpecimenMasterModel.Create(
            "SPM-SERUM",
            "SERUM",
            "Serum",
            "119364003",
            true,
            "admin1",
            now);

        model.SpecimenId.Should().Be("SPM-SERUM");
        model.SpecimenCode.Should().Be("SERUM");
        model.SpecimenName.Should().Be("Serum");
        model.SnomedCode.Should().Be("119364003");
        model.IsActive.Should().BeTrue();
        model.AuditTrail.Created.UserId.Should().Be("admin1");
        model.AuditTrail.Created.Timestamp.Should().Be(now);
    }

    [Fact]
    public void Update_WithValidData_UpdatesPropertiesAndModifiedAudit()
    {
        var created = new DateTime(2026, 12, 16, 10, 0, 0);
        var updated = new DateTime(2026, 12, 16, 11, 0, 0);
        var model = LabSpecimenMasterModel.Create("SPM-SERUM", "SERUM", "Serum", "119364003", true, "admin1", created);

        var result = model.Update("SERUM_NEW", "Serum Updated", "119364003", false, "admin2", updated);

        result.SpecimenId.Should().Be("SPM-SERUM");
        result.SpecimenCode.Should().Be("SERUM_NEW");
        result.SpecimenName.Should().Be("Serum Updated");
        result.SnomedCode.Should().Be("119364003");
        result.IsActive.Should().BeFalse();
        result.AuditTrail.Created.UserId.Should().Be("admin1");
        result.AuditTrail.Modified.UserId.Should().Be("admin2");
        result.AuditTrail.Modified.Timestamp.Should().Be(updated);
    }

    [Theory]
    [InlineData("", "SERUM", "Serum", "admin1")]
    [InlineData("SPM-1", "", "Serum", "admin1")]
    [InlineData("SPM-1", "SERUM", "", "admin1")]
    [InlineData("SPM-1", "SERUM", "Serum", "")]
    public void Create_WithMissingRequiredFields_ThrowsArgumentException(
        string id, string code, string name, string userId)
    {
        var act = () => LabSpecimenMasterModel.Create(id, code, name, "119364003", true, userId);
        act.Should().Throw<ArgumentException>();
    }
}
