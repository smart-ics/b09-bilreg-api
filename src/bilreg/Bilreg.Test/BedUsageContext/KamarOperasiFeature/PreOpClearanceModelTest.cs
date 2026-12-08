using Bilreg.Domain.BedUsageContext.KamarOperasiFeature;
using FluentAssertions;

namespace Bilreg.Test.BedUsageContext.KamarOperasiFeature;

public class PreOpClearanceModelTest
{
    private static readonly DateTime CreatedAt = new(2026, 11, 25, 8, 0, 0);
    private static readonly DateTime UpdatedAt = new(2026, 11, 25, 9, 0, 0);
    private static readonly DateTime VerifiedAt = new(2026, 11, 25, 11, 30, 0);
    private static readonly DateTime SentinelDate = new(3000, 1, 1);

    private static PreOpClearanceModel CreateModel()
        => PreOpClearanceModel.Create("SCHEDULE-1", "ORDER-1", "REG-1", 1,
            "PPA-VERIFIER", "PPA-DOKTER", "user-1", CreatedAt);

    private static PreOpChecklistItemType Item(
        string key = PreOpChecklistItemType.PatientIdentity,
        ChecklistItemStatusEnum status = ChecklistItemStatusEnum.Verified)
        => new(key, status, "verified");

    private static List<PreOpChecklistItemType> AllFiveMandatoryItems(
        ChecklistItemStatusEnum status = ChecklistItemStatusEnum.Verified)
        => PreOpChecklistItemType.MandatoryKeys
            .Select(key => Item(key, status))
            .ToList();

    [Fact]
    public void Create_sets_pending_state_and_audit()
    {
        var model = CreateModel();

        model.ClearanceId.Should().NotBeNullOrWhiteSpace();
        model.ClearanceId.Should().HaveLength(26);
        model.ScheduleOpId.Should().Be("SCHEDULE-1");
        model.OrderOpId.Should().Be("ORDER-1");
        model.RegId.Should().Be("REG-1");
        model.NoUrut.Should().Be(1);
        model.ClearanceStatus.Should().Be(PreOpClearanceStatusEnum.PendingClearance);
        model.CompletedAt.Should().Be(SentinelDate);
        model.ChecklistItems.Should().BeEmpty();
        model.OverrideRecordedByUserId.Should().BeEmpty();
        model.StatusSignOffOverrideEmr.Should().Be(PreOpOverrideEmrSignOffStatusEnum.NotApplicable);
        model.EmrClinicalReason.Should().BeEmpty();
        model.EmrSignOffAt.Should().Be(SentinelDate);
        model.AuditTrail.Created.UserId.Should().Be("user-1");
        model.AuditTrail.Created.Timestamp.Should().Be(CreatedAt);
    }

    [Fact]
    public void Create_rejects_invalid_no_urut()
    {
        var act = () => PreOpClearanceModel.Create("S", "O", "R", 0, "V", "D", "u", CreatedAt);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void UpdateActors_updates_non_empty_actors_when_pending()
    {
        var model = CreateModel();

        model.UpdateActors("PPA-VERIFIER-2", "  ", "user-2", UpdatedAt);

        model.VerifikatorPpaId.Should().Be("PPA-VERIFIER-2");
        model.DokterPjId.Should().Be("PPA-DOKTER");
        model.AuditTrail.Modified.UserId.Should().Be("user-2");
        model.AuditTrail.Modified.Timestamp.Should().Be(UpdatedAt);
    }

    [Fact]
    public void UpdateActors_rejects_final_state()
    {
        var model = CreateModel();
        model.UpdateChecklist(AllFiveMandatoryItems(), "user-1", CreatedAt);
        model.Approve("user-1", UpdatedAt);

        var act = () => model.UpdateActors("PPA-2", "DOK-2", "user-2", UpdatedAt);

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void UpdateChecklist_updates_items_when_pending()
    {
        var model = CreateModel();

        model.UpdateChecklist([Item(), new(PreOpChecklistItemType.BloodLogistics, ChecklistItemStatusEnum.Cleared)],
            "user-2", UpdatedAt);

        model.ChecklistItems.Should().HaveCount(2);
        model.AuditTrail.Modified.UserId.Should().Be("user-2");
        model.AuditTrail.Modified.Timestamp.Should().Be(UpdatedAt);
    }

    [Theory]
    [InlineData(PreOpClearanceStatusEnum.Cleared)]
    [InlineData(PreOpClearanceStatusEnum.NotCleared)]
    [InlineData(PreOpClearanceStatusEnum.EmergencyOverridden)]
    public void UpdateChecklist_rejects_final_state(PreOpClearanceStatusEnum status)
    {
        var model = CreateModel();
        model.UpdateChecklist(AllFiveMandatoryItems(), "user-1", CreatedAt);
        if (status == PreOpClearanceStatusEnum.Cleared)
            model.Approve("user-1", UpdatedAt);
        else if (status == PreOpClearanceStatusEnum.NotCleared)
            model.Reject("Tidak layak", "user-1", UpdatedAt);
        else
            model.EmergencyOverride("DOK-1", "Kondisi darurat membutuhkan tindakan segera", "user-1",
                UpdatedAt, UrgencyLevelEnum.Cito, true);

        var act = () => model.UpdateChecklist([Item()], "user-2", UpdatedAt);

        act.Should().Throw<InvalidOperationException>();
    }

    [Theory]
    [InlineData(ChecklistItemStatusEnum.Verified)]
    [InlineData(ChecklistItemStatusEnum.Cleared)]
    public void Approve_accepts_complete_five_mandatory_checklist(ChecklistItemStatusEnum status)
    {
        var model = CreateModel();
        model.UpdateChecklist(AllFiveMandatoryItems(status), "user-1", CreatedAt);

        model.Approve("user-2", UpdatedAt);

        model.ClearanceStatus.Should().Be(PreOpClearanceStatusEnum.Cleared);
        model.CompletedAt.Should().Be(UpdatedAt);
        model.StatusSignOffOverrideEmr.Should().Be(PreOpOverrideEmrSignOffStatusEnum.NotApplicable);
        model.AuditTrail.Modified.UserId.Should().Be("user-2");
    }

    [Fact]
    public void Approve_matches_mandatory_keys_case_insensitively()
    {
        var model = CreateModel();
        var items = PreOpChecklistItemType.MandatoryKeys
            .Select(key => Item(key.ToLowerInvariant(), ChecklistItemStatusEnum.Verified))
            .ToList();
        model.UpdateChecklist(items, "user-1", CreatedAt);

        model.Approve("user-2", UpdatedAt);

        model.ClearanceStatus.Should().Be(PreOpClearanceStatusEnum.Cleared);
    }

    [Fact]
    public void Approve_rejects_empty_checklist()
    {
        var act = () => CreateModel().Approve("user-1", UpdatedAt);

        act.Should().Throw<PreOpChecklistIncompleteException>();
    }

    [Fact]
    public void Approve_rejects_incomplete_checklist_missing_blood_logistics()
    {
        var model = CreateModel();
        var fourItems = PreOpChecklistItemType.MandatoryKeys
            .Where(key => key != PreOpChecklistItemType.BloodLogistics)
            .Select(key => Item(key, ChecklistItemStatusEnum.Verified))
            .ToList();
        model.UpdateChecklist(fourItems, "user-1", CreatedAt);

        var act = () => model.Approve("user-1", UpdatedAt);

        act.Should().Throw<PreOpChecklistIncompleteException>();
    }

    [Theory]
    [InlineData(ChecklistItemStatusEnum.Pending)]
    [InlineData(ChecklistItemStatusEnum.Failed)]
    public void Approve_rejects_pending_or_failed_item(ChecklistItemStatusEnum status)
    {
        var model = CreateModel();
        var items = AllFiveMandatoryItems(ChecklistItemStatusEnum.Verified);
        items[0] = Item(PreOpChecklistItemType.PatientIdentity, status);
        model.UpdateChecklist(items, "user-1", CreatedAt);

        var act = () => model.Approve("user-1", UpdatedAt);

        act.Should().Throw<PreOpChecklistIncompleteException>();
    }

    [Fact]
    public void Reject_requires_reason_and_sets_not_cleared()
    {
        var model = CreateModel();
        var act = () => model.Reject("  ", "user-1", UpdatedAt);
        act.Should().Throw<ArgumentException>();

        model.Reject("Hasil pemeriksaan belum memenuhi syarat", "user-1", UpdatedAt);
        model.ClearanceStatus.Should().Be(PreOpClearanceStatusEnum.NotCleared);
        model.AlasanNotCleared.Should().Be("Hasil pemeriksaan belum memenuhi syarat");
        model.CompletedAt.Should().Be(UpdatedAt);
    }

    [Fact]
    public void EmergencyOverride_accepts_cito_authorized_doctor_and_reason()
    {
        var model = CreateModel();

        model.EmergencyOverride("DOK-1", "Pasien dalam kondisi gawat darurat", "perawat-ok-1", UpdatedAt,
            UrgencyLevelEnum.Cito, true);

        model.ClearanceStatus.Should().Be(PreOpClearanceStatusEnum.EmergencyOverridden);
        model.DokterOverrideId.Should().Be("DOK-1");
        model.OverrideRecordedByUserId.Should().Be("perawat-ok-1");
        model.AlasanOverride.Should().Be("Pasien dalam kondisi gawat darurat");
        model.StatusSignOffOverrideEmr.Should().Be(PreOpOverrideEmrSignOffStatusEnum.PendingEmrSignOff);
        model.EmrSignOffAt.Should().Be(SentinelDate);
        model.CompletedAt.Should().Be(UpdatedAt);
    }

    [Fact]
    public void EmergencyOverride_rejects_elective_case()
    {
        var act = () => CreateModel().EmergencyOverride("DOK-1", "Alasan medis darurat", "user-1", UpdatedAt,
            UrgencyLevelEnum.Elective, true);

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void EmergencyOverride_rejects_unauthorized_doctor()
    {
        var act = () => CreateModel().EmergencyOverride("DOK-2", "Pasien dalam kondisi gawat darurat", "user-1",
            UpdatedAt, UrgencyLevelEnum.Cito, false);

        act.Should().Throw<UnauthorizedAccessException>();
    }

    [Fact]
    public void EmergencyOverride_rejects_short_reason()
    {
        var act = () => CreateModel().EmergencyOverride("DOK-1", "singkat", "user-1", UpdatedAt,
            UrgencyLevelEnum.Cito, true);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void VerifyOverrideFromEmr_transitions_to_verified_and_preserves_recorder()
    {
        var model = CreateModel();
        model.EmergencyOverride("DOK-1", "Instruksi lisan CITO dari DPJP", "perawat-ok-1", UpdatedAt,
            UrgencyLevelEnum.Cito, true);

        model.VerifyOverrideFromEmr("DOK-1", "Pasien mengalami ruptur aneurisma aorta abdominalis.", VerifiedAt);

        model.StatusSignOffOverrideEmr.Should().Be(PreOpOverrideEmrSignOffStatusEnum.VerifiedByDoctor);
        model.EmrClinicalReason.Should().Be("Pasien mengalami ruptur aneurisma aorta abdominalis.");
        model.EmrSignOffAt.Should().Be(VerifiedAt);
        model.OverrideRecordedByUserId.Should().Be("perawat-ok-1");
        model.DokterOverrideId.Should().Be("DOK-1");
        model.AuditTrail.Modified.UserId.Should().Be("DOK-1");
        model.AuditTrail.Modified.Timestamp.Should().Be(VerifiedAt);
    }

    [Fact]
    public void VerifyOverrideFromEmr_rejects_non_emergency_overridden_record()
    {
        var model = CreateModel();

        var act = () => model.VerifyOverrideFromEmr("DOK-1", "Alasan klinis lengkap minimal 10 char", VerifiedAt);

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void VerifyOverrideFromEmr_rejects_duplicate_sign_off()
    {
        var model = CreateModel();
        model.EmergencyOverride("DOK-1", "Instruksi lisan CITO dari DPJP", "perawat-ok-1", UpdatedAt,
            UrgencyLevelEnum.Cito, true);
        model.VerifyOverrideFromEmr("DOK-1", "Rasional klinis pertama sudah sah", VerifiedAt);

        var act = () => model.VerifyOverrideFromEmr("DOK-1", "Sign off ulang tidak diizinkan", VerifiedAt.AddMinutes(5));

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void VerifyOverrideFromEmr_rejects_empty_dokter_id()
    {
        var model = CreateModel();
        model.EmergencyOverride("DOK-1", "Instruksi lisan CITO dari DPJP", "perawat-ok-1", UpdatedAt,
            UrgencyLevelEnum.Cito, true);

        var act = () => model.VerifyOverrideFromEmr("  ", "Rasional klinis lengkap pasien CITO", VerifiedAt);

        act.Should().Throw<UnauthorizedAccessException>();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("singkat")]
    public void VerifyOverrideFromEmr_rejects_empty_or_short_reason(string reason)
    {
        var model = CreateModel();
        model.EmergencyOverride("DOK-1", "Instruksi lisan CITO dari DPJP", "perawat-ok-1", UpdatedAt,
            UrgencyLevelEnum.Cito, true);

        var act = () => model.VerifyOverrideFromEmr("DOK-1", reason, VerifiedAt);

        act.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(PreOpOverrideEmrSignOffStatusEnum.NotApplicable, "NOT_APPLICABLE")]
    [InlineData(PreOpOverrideEmrSignOffStatusEnum.PendingEmrSignOff, "PENDING_EMR_SIGNOFF")]
    [InlineData(PreOpOverrideEmrSignOffStatusEnum.VerifiedByDoctor, "VERIFIED_BY_DOCTOR")]
    public void PreOpOverrideEmrSignOffStatusEnum_ToStatusCode_returns_canonical_code(
        PreOpOverrideEmrSignOffStatusEnum status, string expected)
    {
        status.ToStatusCode().Should().Be(expected);
    }

    [Theory]
    [InlineData(PreOpClearanceStatusEnum.PendingClearance, "PENDING_CLEARANCE")]
    [InlineData(PreOpClearanceStatusEnum.Cleared, "CLEARED")]
    [InlineData(PreOpClearanceStatusEnum.NotCleared, "NOT_CLEARED")]
    [InlineData(PreOpClearanceStatusEnum.EmergencyOverridden, "EMERGENCY_OVERRIDDEN")]
    public void PreOpClearanceStatusEnum_ToStatusCode_returns_canonical_code(
        PreOpClearanceStatusEnum status, string expected)
    {
        status.ToStatusCode().Should().Be(expected);
    }
}
