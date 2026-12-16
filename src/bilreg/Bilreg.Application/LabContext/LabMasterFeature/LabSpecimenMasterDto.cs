using Bilreg.Domain.LabContext.LabMasterFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;

namespace Bilreg.Application.LabContext.LabMasterFeature;

public record LabSpecimenMasterDto(
    string SpecimenId,
    string SpecimenCode,
    string SpecimenName,
    string SnomedCode,
    bool IsActive,
    string CrtUser,
    DateTime CrtDate,
    string UpdUser,
    DateTime UpdDate,
    string VodUser,
    DateTime VodDate)
{
    public static LabSpecimenMasterDto FromModel(LabSpecimenMasterModel model) =>
        new(
            SpecimenId: model.SpecimenId,
            SpecimenCode: model.SpecimenCode,
            SpecimenName: model.SpecimenName,
            SnomedCode: model.SnomedCode,
            IsActive: model.IsActive,
            CrtUser: model.AuditTrail.Created.UserId,
            CrtDate: model.AuditTrail.Created.Timestamp,
            UpdUser: model.AuditTrail.Modified.UserId,
            UpdDate: model.AuditTrail.Modified.Timestamp,
            VodUser: model.AuditTrail.Voided.UserId,
            VodDate: model.AuditTrail.Voided.Timestamp);

    public LabSpecimenMasterModel ToModel()
    {
        var auditTrail = new AuditTrailType(
            new AuditInfoType(CrtUser, CrtDate),
            new AuditInfoType(UpdUser, UpdDate),
            new AuditInfoType(VodUser, VodDate));

        return new LabSpecimenMasterModel(
            specimenId: SpecimenId,
            specimenCode: SpecimenCode,
            specimenName: SpecimenName,
            snomedCode: SnomedCode,
            isActive: IsActive,
            auditTrail: auditTrail);
    }
}
