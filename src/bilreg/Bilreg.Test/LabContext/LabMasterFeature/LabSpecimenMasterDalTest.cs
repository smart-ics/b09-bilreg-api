using System.Data.SqlClient;
using Bilreg.Application.LabContext.LabMasterFeature;
using Bilreg.Domain.LabContext.LabMasterFeature;
using Bilreg.Infrastructure.LabContext.LabMasterFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using FluentAssertions;
using Nuna.Lib.TransactionHelper;
using Xunit;

namespace Bilreg.Test.LabContext.LabMasterFeature;

public class LabSpecimenMasterDalTest
{
    private readonly LabSpecimenMasterDal _sut = new(ConnStringHelper.GetTestEnv());

    private static LabSpecimenMasterDto FakerDto(string id = "SPM-TST", string name = "Test Specimen")
        => new(
            SpecimenId: id,
            SpecimenCode: "TST",
            SpecimenName: name,
            SnomedCode: "119364003",
            IsActive: true,
            CrtUser: "U1",
            CrtDate: new DateTime(2026, 12, 16, 9, 0, 0),
            UpdUser: "",
            UpdDate: new DateTime(3000, 1, 1),
            VodUser: "",
            VodDate: new DateTime(3000, 1, 1));

    private static bool IsTableAvailable()
    {
        try
        {
            using var conn = new SqlConnection(ConnStringHelper.Get(ConnStringHelper.GetTestEnv().Value));
            conn.Open();
            var count = conn.ExecuteScalar<int>("SELECT COUNT(*) FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'BILRG_LabSpecimenMaster'");
            return count > 0;
        }
        catch
        {
            return false;
        }
    }

    [Fact]
    public void FromModel_And_ToModel_RoundTripsAllFieldsAccurately()
    {
        var model = LabSpecimenMasterModel.Create("SPM-SERUM", "SERUM", "Serum", "119364003", true, "user1", new DateTime(2026, 12, 16, 10, 0, 0));

        var dto = LabSpecimenMasterDto.FromModel(model);
        var restored = dto.ToModel();

        dto.SpecimenId.Should().Be("SPM-SERUM");
        dto.SpecimenCode.Should().Be("SERUM");
        dto.SpecimenName.Should().Be("Serum");
        dto.SnomedCode.Should().Be("119364003");
        dto.IsActive.Should().BeTrue();
        dto.CrtUser.Should().Be("user1");

        restored.SpecimenId.Should().Be(model.SpecimenId);
        restored.SpecimenCode.Should().Be(model.SpecimenCode);
        restored.SpecimenName.Should().Be(model.SpecimenName);
        restored.SnomedCode.Should().Be(model.SnomedCode);
        restored.IsActive.Should().Be(model.IsActive);
        restored.AuditTrail.Created.UserId.Should().Be("user1");
        restored.AuditTrail.IsVoided.Should().BeFalse();
    }

    [Fact]
    public void DatabaseCrud_WhenTableAvailable_ExecutesSuccessfully()
    {
        if (!IsTableAvailable())
            return;

        using var trans = TransHelper.NewScope();

        var key = "SPM-T99";
        var dto = FakerDto(key, "Test Specimen 99");

        _sut.Insert(dto);

        var loaded = _sut.GetData(LabSpecimenMasterModel.Key(key));
        loaded.Should().NotBeNull();
        loaded!.SpecimenName.Should().Be("Test Specimen 99");
        loaded.SnomedCode.Should().Be("119364003");

        var updatedDto = loaded with { SpecimenName = "Updated Specimen 99", SnomedCode = "122575003", UpdUser = "U2", UpdDate = DateTime.Now };
        _sut.Update(updatedDto);

        var loadedUpdated = _sut.GetData(LabSpecimenMasterModel.Key(key));
        loadedUpdated!.SpecimenName.Should().Be("Updated Specimen 99");
        loadedUpdated.SnomedCode.Should().Be("122575003");

        var list = _sut.ListData("Updated Specimen 99", true);
        list.Should().Contain(x => x.SpecimenId == key);

        _sut.Delete(LabSpecimenMasterModel.Key(key));
        var afterDelete = _sut.GetData(LabSpecimenMasterModel.Key(key));
        afterDelete.Should().BeNull();
    }
}
