using Bilreg.Domain.AdmisiContext.PpaFeature;
using Bilreg.Domain.AdmisiContext.RegFeature;
using Bilreg.Domain.IgdContext.IgdVisitFeature;
using Bilreg.Domain.PasienContext.PasienFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using FluentAssertions;
using Xunit;

namespace Bilreg.Test.IgdContext.IgdVisitFeature;

public class IgdVisitModelTest
{
    private static AuditInfoType TestAudit() => new("U1", new DateTime(2026, 1, 1, 8, 0, 0));

    private static VisitorType TestVisitor() => new(
        VisitorName: "Pasien Tes",
        Gender: "L",
        TglLahir: new DateOnly(1990, 1, 1),
        Kontak: "0812000");

    private static PpaType TestDokter()
    {
        var smf = SmfType.Default;
        var groupSpesialis = GroupSpesialisType.Default;
        var satTugas = new SatTugasType("ST1", "Dokter", ProfesiType.Dokter);
        var listSatTugas = new[] { new PpaSatTugasType(satTugas, true) };
        return new PpaType("DK1", "Dr. Tes", "Tes", smf, groupSpesialis,
            listLayanan: [], listSatTugas: listSatTugas, listContact: []);
    }

    [Fact]
    public void Create_GivenValidVisitor_ProducesAggregateInDaftarState()
    {
        var visit = IgdVisitModel.Create(TestVisitor(), TestAudit());

        visit.IgdVisitId.Should().StartWith("IGV");
        visit.AdministrativeState.Should().Be(AdministrativeStateEnum.Daftar);
        visit.HasTriage.Should().BeFalse();
        visit.HasObserved.Should().BeFalse();
        visit.HasReg.Should().BeFalse();
        visit.IsTerminal.Should().BeFalse();
        visit.ListEvent.Should().HaveCount(1);
        visit.ListEvent.First().EventKind.Should().Be(IgdEventEnum.Daftar);
    }

    [Fact]
    public void Create_GivenEmptyVisitorName_Throws()
    {
        var badVisitor = TestVisitor() with { VisitorName = "" };
        var act = () => IgdVisitModel.Create(badVisitor, TestAudit());
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void AssignDokter_GivenDokter_SetsDokterAndEmitsEvent()
    {
        var visit = IgdVisitModel.Create(TestVisitor(), TestAudit());
        var dokter = TestDokter();

        visit.AssignDokter(dokter, TestAudit());

        visit.Dokter.PpaId.Should().Be(dokter.PpaId);
        visit.ListEvent.Should().Contain(x => x.EventKind == IgdEventEnum.AssignDokter);
    }

    [Fact]
    public void AssessTriage_GivenLevel_SetsHasTriageAndAppendsHistory()
    {
        var visit = IgdVisitModel.Create(TestVisitor(), TestAudit());

        visit.AssessTriage(TriageLevelEnum.Ats2, "TD turun", TestAudit());

        visit.HasTriage.Should().BeTrue();
        visit.Triage.Level.Should().Be(TriageLevelEnum.Ats2);
        visit.ListTriage.Should().HaveCount(1);
        visit.ListTriage.First().NoTriage.Should().Be(1);
        visit.ListEvent.Should().Contain(x => x.EventKind == IgdEventEnum.AssessTriage);
    }

    [Fact]
    public void AssessTriage_TwoTimes_AssignsSequentialNoTriage()
    {
        var visit = IgdVisitModel.Create(TestVisitor(), TestAudit());

        visit.AssessTriage(TriageLevelEnum.Ats3, "-", TestAudit());
        visit.AssessTriage(TriageLevelEnum.Ats2, "-", TestAudit());

        visit.ListTriage.Should().HaveCount(2);
        visit.ListTriage.Select(x => x.NoTriage).Should().ContainInOrder(1, 2);
        visit.Triage.Level.Should().Be(TriageLevelEnum.Ats2);
    }

    [Fact]
    public void AssignBed_BeforeTriage_Throws()
    {
        var visit = IgdVisitModel.Create(TestVisitor(), TestAudit());
        var act = () => visit.AssignBed("B01", TestAudit());
        act.Should().Throw<InvalidOperationException>().WithMessage("*belum melalui triage*");
    }

    [Fact]
    public void AssignBed_GivenTriageDone_SetsBedAndEmitsEvent()
    {
        var visit = IgdVisitModel.Create(TestVisitor(), TestAudit());
        visit.AssessTriage(TriageLevelEnum.Ats3, "-", TestAudit());

        visit.AssignBed("B01", TestAudit());

        visit.BedId.Should().Be("B01");
        visit.HasObserved.Should().BeTrue();
        visit.ListEvent.Should().Contain(x => x.EventKind == IgdEventEnum.AssignBed);
    }

    [Fact]
    public void AssignBed_WhenAlreadyOnBed_Throws()
    {
        var visit = IgdVisitModel.Create(TestVisitor(), TestAudit());
        visit.AssessTriage(TriageLevelEnum.Ats3, "-", TestAudit());
        visit.AssignBed("B01", TestAudit());

        var act = () => visit.AssignBed("B02", TestAudit());

        act.Should().Throw<InvalidOperationException>().WithMessage("*sudah menempati bed*");
    }

    [Fact]
    public void TransferBed_WithoutObservation_Throws()
    {
        var visit = IgdVisitModel.Create(TestVisitor(), TestAudit());
        visit.AssessTriage(TriageLevelEnum.Ats3, "-", TestAudit());

        var act = () => visit.TransferBed("B02", "WRONG_ASSIGNMENT", "-", TestAudit());

        act.Should().Throw<InvalidOperationException>().WithMessage("*tidak sedang menempati bed*");
    }

    [Fact]
    public void TransferBed_ToSameBed_Throws()
    {
        var visit = IgdVisitModel.Create(TestVisitor(), TestAudit());
        visit.AssessTriage(TriageLevelEnum.Ats3, "-", TestAudit());
        visit.AssignBed("B01", TestAudit());

        var act = () => visit.TransferBed("B01", "WRONG_ASSIGNMENT", "-", TestAudit());

        act.Should().Throw<InvalidOperationException>().WithMessage("*sudah di bed*");
    }

    [Fact]
    public void TransferBed_WhenObserved_UpdatesBedIdAndEmitsEvent()
    {
        var visit = IgdVisitModel.Create(TestVisitor(), TestAudit());
        visit.AssessTriage(TriageLevelEnum.Ats3, "-", TestAudit());
        visit.AssignBed("B01", TestAudit());

        visit.TransferBed("B02", "PRIORITY_REALLOCATION", "ATS2 trauma incoming", TestAudit());

        visit.BedId.Should().Be("B02");
        visit.HasObserved.Should().BeTrue();
        visit.ListEvent.Should().Contain(x => x.EventKind == IgdEventEnum.TransferBed);
    }

    [Fact]
    public void TransferBed_WhenTerminal_Throws()
    {
        var visit = IgdVisitModel.Create(TestVisitor(), TestAudit());
        visit.AssessTriage(TriageLevelEnum.Ats3, "-", TestAudit());
        visit.AssignRegister((RegModel)RegModel.Key("R001")!, TestAudit());
        visit.AssignBed("B01", TestAudit());
        visit.Discharge(TestAudit());

        var act = () => visit.TransferBed("B02", "X", "-", TestAudit());

        act.Should().Throw<InvalidOperationException>().WithMessage("*tidak dapat transfer bed*");
    }

    [Fact]
    public void TransferBed_EmptyReason_Throws()
    {
        var visit = IgdVisitModel.Create(TestVisitor(), TestAudit());
        visit.AssessTriage(TriageLevelEnum.Ats3, "-", TestAudit());
        visit.AssignBed("B01", TestAudit());

        var act = () => visit.TransferBed("B02", "  ", "-", TestAudit());

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void CheckOutBed_FromOccupied_ClearsBed()
    {
        var visit = IgdVisitModel.Create(TestVisitor(), TestAudit());
        visit.AssessTriage(TriageLevelEnum.Ats3, "-", TestAudit());
        visit.AssignBed("B01", TestAudit());

        visit.CheckOutBed(TestAudit());

        visit.BedId.Should().Be("-");
        visit.HasObserved.Should().BeFalse();
        visit.ListEvent.Should().Contain(x => x.EventKind == IgdEventEnum.CheckOut);
    }

    [Fact]
    public void Discharge_WithoutReg_Throws()
    {
        var visit = IgdVisitModel.Create(TestVisitor(), TestAudit());
        var act = () => visit.Discharge(TestAudit());
        act.Should().Throw<InvalidOperationException>().WithMessage("*belum memiliki registrasi*");
    }

    [Fact]
    public void Discharge_WhenVoided_Throws()
    {
        var visit = IgdVisitModel.Create(TestVisitor(), TestAudit());
        visit.Void(false, false, TestAudit());

        var act = () => visit.Discharge(TestAudit());
        act.Should().Throw<InvalidOperationException>().WithMessage("*sudah di-void*");
    }

    [Fact]
    public void Void_WithExistingTindakan_Throws()
    {
        var visit = IgdVisitModel.Create(TestVisitor(), TestAudit());
        var act = () => visit.Void(hasTindakan: true, hasBhp: false, audit: TestAudit());
        act.Should().Throw<InvalidOperationException>().WithMessage("*tindakan*");
    }

    [Fact]
    public void Void_WithExistingBhp_Throws()
    {
        var visit = IgdVisitModel.Create(TestVisitor(), TestAudit());
        var act = () => visit.Void(hasTindakan: false, hasBhp: true, audit: TestAudit());
        act.Should().Throw<InvalidOperationException>().WithMessage("*BHP*");
    }

    [Fact]
    public void Void_WhenClean_MarksVoidedAndIdempotent()
    {
        var visit = IgdVisitModel.Create(TestVisitor(), TestAudit());

        visit.Void(false, false, TestAudit());
        visit.IsVoided.Should().BeTrue();

        var act = () => visit.Void(false, false, TestAudit());
        act.Should().NotThrow();
    }

    [Fact]
    public void RedirectToRawatJalan_WhenOnBed_Throws()
    {
        var visit = IgdVisitModel.Create(TestVisitor(), TestAudit());
        visit.AssessTriage(TriageLevelEnum.Ats3, "-", TestAudit());
        visit.AssignBed("B01", TestAudit());

        var act = () => visit.RedirectToRawatJalan("RDR1", "Dipulangkan rawat jalan", TestAudit());

        act.Should().Throw<InvalidOperationException>().WithMessage("*menempati bed*");
    }

    [Fact]
    public void RedirectToRawatJalan_WhenFree_TransitionsToRedirected()
    {
        var visit = IgdVisitModel.Create(TestVisitor(), TestAudit());
        visit.AssessTriage(TriageLevelEnum.Ats3, "-", TestAudit());

        visit.RedirectToRawatJalan("RDR1", "Rajal", TestAudit());

        visit.AdministrativeState.Should().Be(AdministrativeStateEnum.Redirected);
        visit.Redirection.RedirectRajalId.Should().Be("RDR1");
    }

    [Fact]
    public void ClearBed_OnCascade_ResetsBedAndEmitsEvent()
    {
        var visit = IgdVisitModel.Create(TestVisitor(), TestAudit());
        visit.AssessTriage(TriageLevelEnum.Ats3, "-", TestAudit());
        visit.AssignBed("B01", TestAudit());

        visit.ClearBed(TestAudit());

        visit.BedId.Should().Be("-");
        visit.ListEvent.Should().Contain(x => x.EventKind == IgdEventEnum.ClearBed);
    }

    private static AtsAssessmentType TestAtsAssessment() => new(
        AirwaysScore: 0,
        BreathingScore: 0,
        BloodCirculationScore: 0,
        GcsEyeScore: 1,
        GcsMotorScore: 1,
        GcsVoiceScore: 1);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void AssessTriage_WhenOverrideBlackWithEmptyReason_ShouldThrowArgumentException(string? badReason)
    {
        var visit = IgdVisitModel.Create(TestVisitor(), TestAudit());
        var act = () => visit.AssessTriage(
            assessment: TestAtsAssessment(),
            method: TriageMethodEnum.Ats,
            level: TriageLevelEnum.Ats1,
            color: TriageColorEnum.Red,
            notes: "-",
            isManualOverrideBlack: true,
            overrideByUserId: "D01",
            overrideReason: badReason!,
            nextReTriageAt: null,
            audit: TestAudit());

        act.Should().Throw<ArgumentException>()
            .WithMessage("Alasan klinis Manual Override Black wajib diisi.");
    }

    [Theory]
    [InlineData("-")]
    [InlineData(" - ")]
    public void AssessTriage_WhenOverrideBlackWithDashReason_ShouldThrowArgumentException(string dashReason)
    {
        var visit = IgdVisitModel.Create(TestVisitor(), TestAudit());
        var act = () => visit.AssessTriage(
            assessment: TestAtsAssessment(),
            method: TriageMethodEnum.Ats,
            level: TriageLevelEnum.Ats1,
            color: TriageColorEnum.Red,
            notes: "-",
            isManualOverrideBlack: true,
            overrideByUserId: "D01",
            overrideReason: dashReason,
            nextReTriageAt: null,
            audit: TestAudit());

        act.Should().Throw<ArgumentException>()
            .WithMessage("Alasan klinis Manual Override Black wajib diisi.");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("-")]
    [InlineData(" - ")]
    public void AssessTriage_WhenOverrideBlackWithEmptyDoctor_ShouldThrowArgumentException(string? badDoctor)
    {
        var visit = IgdVisitModel.Create(TestVisitor(), TestAudit());
        var act = () => visit.AssessTriage(
            assessment: TestAtsAssessment(),
            method: TriageMethodEnum.Ats,
            level: TriageLevelEnum.Ats1,
            color: TriageColorEnum.Red,
            notes: "-",
            isManualOverrideBlack: true,
            overrideByUserId: badDoctor!,
            overrideReason: "Pasien henti jantung dan napas lebih dari 30 menit",
            nextReTriageAt: null,
            audit: TestAudit());

        act.Should().Throw<ArgumentException>()
            .WithMessage("Dokter otorisator Manual Override Black wajib diisi.");
    }

    [Fact]
    public void AssessTriage_WhenOverrideBlackValid_ShouldSetBlackColorAndHitamLevelAndStoreReason()
    {
        var audit = TestAudit();
        var visit = IgdVisitModel.Create(TestVisitor(), audit);

        visit.AssessTriage(
            assessment: TestAtsAssessment(),
            method: TriageMethodEnum.Ats,
            level: TriageLevelEnum.Ats1,
            color: TriageColorEnum.Red,
            notes: "DOA case",
            isManualOverrideBlack: true,
            overrideByUserId: "  DK01  ",
            overrideReason: "  Pasien henti napas dan denyut jantung irreversible di TKP  ",
            nextReTriageAt: null,
            audit: audit);

        visit.HasTriage.Should().BeTrue();
        visit.TriageColor.Should().Be(TriageColorEnum.Black);
        visit.Triage.Color.Should().Be(TriageColorEnum.Black);
        visit.Triage.Level.Should().Be(TriageLevelEnum.Ats1);
        visit.Triage.IsManualOverrideBlack.Should().BeTrue();
        visit.Triage.OverrideByUserId.Should().Be("DK01");
        visit.Triage.OverrideReason.Should().Be("Pasien henti napas dan denyut jantung irreversible di TKP");
        visit.Triage.OverrideDateTime.Should().Be(audit.Timestamp);
    }

    [Fact]
    public void SetPendingBilling_GivenBool_UpdatesHasPendingBillingFlag()
    {
        var visit = IgdVisitModel.Create(TestVisitor(), TestAudit());
        visit.HasPendingBilling.Should().BeFalse();

        visit.SetPendingBilling(true);
        visit.HasPendingBilling.Should().BeTrue();

        visit.SetPendingBilling(false);
        visit.HasPendingBilling.Should().BeFalse();
    }

    [Fact]
    public void VoidTriage_WhenOnlyTriageVoided_ResetsActiveTriageStateAndEmitsEvent()
    {
        var t1 = new DateTime(2026, 1, 1, 8, 10, 0);
        var tVoid = new DateTime(2026, 1, 1, 8, 20, 0);
        var visit = IgdVisitModel.Create(TestVisitor(), TestAudit());
        visit.AssessTriage(TriageLevelEnum.Ats2, "Awal", new AuditInfoType("U1", t1));

        visit.VoidTriage(1, "  Salah pasien  ", new AuditInfoType("U2", tVoid));

        visit.HasTriage.Should().BeFalse();
        visit.Triage.Should().Be(IgdVisitTriageType.Default);
        visit.TriageMethod.Should().Be(TriageMethodEnum.Unknown);
        visit.TriageColor.Should().Be(TriageColorEnum.Unknown);
        visit.LastTriageAt.Should().Be(new DateTime(3000, 1, 1));
        visit.NextReTriageAt.Should().Be(new DateTime(3000, 1, 1));

        var voidedEntry = visit.ListTriage.Single(x => x.NoTriage == 1);
        voidedEntry.IsVoided.Should().BeTrue();
        voidedEntry.VoidUserId.Should().Be("U2");
        voidedEntry.VoidDateTime.Should().Be(tVoid);
        voidedEntry.VoidReason.Should().Be("Salah pasien");

        var voidEvt = visit.ListEvent.Last();
        voidEvt.EventKind.Should().Be(IgdEventEnum.VoidTriage);
        voidEvt.EventKind.ToCode().Should().Be("VOID_TRIAGE");
        "VOID_TRIAGE".ToIgdEventEnum().Should().Be(IgdEventEnum.VoidTriage);
        voidEvt.UserId.Should().Be("U2");
        voidEvt.EventDateTime.Should().Be(tVoid);
        voidEvt.Notes.Should().Be("Void Triage #1 (ATS2): Salah pasien");
    }

    [Fact]
    public void VoidTriage_WhenLatestOfTwoVoided_RollsBackToPreviousActiveTriage()
    {
        var t1 = new DateTime(2026, 1, 1, 8, 10, 0);
        var t2 = new DateTime(2026, 1, 1, 8, 30, 0);
        var tVoid = new DateTime(2026, 1, 1, 8, 40, 0);
        var visit = IgdVisitModel.Create(TestVisitor(), TestAudit());
        visit.AssessTriage(TriageLevelEnum.Ats3, "Triase 1", new AuditInfoType("U1", t1));
        visit.AssessTriage(TriageLevelEnum.Ats2, "Triase 2", new AuditInfoType("U1", t2));

        visit.VoidTriage(2, "Duplikat input", new AuditInfoType("U2", tVoid));

        visit.HasTriage.Should().BeTrue();
        visit.Triage.NoTriage.Should().Be(1);
        visit.Triage.Level.Should().Be(TriageLevelEnum.Ats3);
        visit.TriageMethod.Should().Be(TriageMethodEnum.Ats);
        visit.TriageColor.Should().Be(TriageColorEnum.Yellow);
        visit.LastTriageAt.Should().Be(t1);
        visit.NextReTriageAt.Should().Be(t1.AddMinutes(30));

        visit.ListTriage.Single(x => x.NoTriage == 1).IsVoided.Should().BeFalse();
        visit.ListTriage.Single(x => x.NoTriage == 2).IsVoided.Should().BeTrue();
    }

    [Fact]
    public void VoidTriage_WhenRollbackToOverrideBlack_SetsNextReTriageAtToSentinel()
    {
        var t1 = new DateTime(2026, 1, 1, 8, 10, 0);
        var t2 = new DateTime(2026, 1, 1, 8, 30, 0);
        var tVoid = new DateTime(2026, 1, 1, 8, 40, 0);
        var visit = IgdVisitModel.Create(TestVisitor(), TestAudit());
        visit.AssessTriage(
            assessment: TestAtsAssessment(),
            method: TriageMethodEnum.Ats,
            level: TriageLevelEnum.Ats2,
            color: TriageColorEnum.Red,
            notes: "DOA",
            isManualOverrideBlack: true,
            overrideByUserId: "DK01",
            overrideReason: "Henti jantung irreversible",
            nextReTriageAt: null,
            audit: new AuditInfoType("U1", t1));
        visit.AssessTriage(TriageLevelEnum.Ats3, "Salah retriage", new AuditInfoType("U1", t2));

        visit.VoidTriage(2, "Salah input", new AuditInfoType("U2", tVoid));

        visit.HasTriage.Should().BeTrue();
        visit.Triage.NoTriage.Should().Be(1);
        visit.TriageColor.Should().Be(TriageColorEnum.Black);
        visit.NextReTriageAt.Should().Be(new DateTime(3000, 1, 1));
    }

    [Fact]
    public void VoidTriage_WhenVisitOnBed_IsAllowedWithoutBlockingBed()
    {
        var visit = IgdVisitModel.Create(TestVisitor(), TestAudit());
        visit.AssessTriage(TriageLevelEnum.Ats3, "Awal", TestAudit());
        visit.AssignBed("B01", TestAudit());

        visit.VoidTriage(1, "Perlu asesmen ulang", new AuditInfoType("U2", new DateTime(2026, 1, 1, 8, 30, 0)));

        visit.HasTriage.Should().BeFalse();
        visit.HasObserved.Should().BeTrue();
        visit.BedId.Should().Be("B01");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("-")]
    [InlineData(" - ")]
    public void VoidTriage_WhenVoidReasonInvalid_ThrowsArgumentException(string? badReason)
    {
        var visit = IgdVisitModel.Create(TestVisitor(), TestAudit());
        visit.AssessTriage(TriageLevelEnum.Ats3, "-", TestAudit());

        var act = () => visit.VoidTriage(1, badReason!, TestAudit());

        act.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("-")]
    public void VoidTriage_WhenUserIdInvalid_ThrowsArgumentException(string badUser)
    {
        var visit = IgdVisitModel.Create(TestVisitor(), TestAudit());
        visit.AssessTriage(TriageLevelEnum.Ats3, "-", TestAudit());

        var act = () => visit.VoidTriage(1, "Salah input", new AuditInfoType(badUser, new DateTime(2026, 1, 1, 8, 10, 0)));

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void VoidTriage_WhenVisitDischarged_ThrowsInvalidOperationException()
    {
        var visit = IgdVisitModel.Create(TestVisitor(), TestAudit());
        visit.AssessTriage(TriageLevelEnum.Ats3, "-", TestAudit());
        visit.AssignRegister((RegModel)RegModel.Key("R001")!, TestAudit());
        visit.Discharge(TestAudit());

        var act = () => visit.VoidTriage(1, "Salah input", TestAudit());

        act.Should().Throw<InvalidOperationException>().WithMessage("*tidak dapat void triage*");
    }

    [Fact]
    public void VoidTriage_WhenVisitVoided_ThrowsInvalidOperationException()
    {
        var visit = IgdVisitModel.Create(TestVisitor(), TestAudit());
        visit.AssessTriage(TriageLevelEnum.Ats3, "-", TestAudit());
        visit.Void(false, false, TestAudit());

        var act = () => visit.VoidTriage(1, "Salah input", TestAudit());

        act.Should().Throw<InvalidOperationException>().WithMessage("*tidak dapat void triage*");
    }

    [Fact]
    public void VoidTriage_WhenVisitRedirected_ThrowsInvalidOperationException()
    {
        var visit = IgdVisitModel.Create(TestVisitor(), TestAudit());
        visit.AssessTriage(TriageLevelEnum.Ats3, "-", TestAudit());
        visit.RedirectToRawatJalan("RDR1", "Rajal", TestAudit());

        var act = () => visit.VoidTriage(1, "Salah input", TestAudit());

        act.Should().Throw<InvalidOperationException>().WithMessage("*tidak dapat void triage*");
    }

    [Fact]
    public void VoidTriage_WhenNoTriageNotFound_ThrowsKeyNotFoundException()
    {
        var visit = IgdVisitModel.Create(TestVisitor(), TestAudit());
        visit.AssessTriage(TriageLevelEnum.Ats3, "-", TestAudit());

        var act = () => visit.VoidTriage(99, "Salah input", TestAudit());

        act.Should().Throw<KeyNotFoundException>();
    }

    [Fact]
    public void VoidTriage_WhenAlreadyVoided_ThrowsInvalidOperationException()
    {
        var visit = IgdVisitModel.Create(TestVisitor(), TestAudit());
        visit.AssessTriage(TriageLevelEnum.Ats3, "-", TestAudit());
        visit.VoidTriage(1, "Pertama", TestAudit());

        var act = () => visit.VoidTriage(1, "Kedua", TestAudit());

        act.Should().Throw<InvalidOperationException>().WithMessage("*sudah di-void*");
    }

    [Fact]
    public void AttachTriages_WhenAllVoided_SetsHasTriageFalse()
    {
        var visit = IgdVisitModel.Create(TestVisitor(), TestAudit());
        var voided = IgdVisitTriageType.Default with
        {
            NoTriage = 1,
            Method = TriageMethodEnum.Ats,
            Level = TriageLevelEnum.Ats2,
            Color = TriageColorEnum.Red,
            AssessmentDateTime = new DateTime(2026, 1, 1, 8, 10, 0),
            IsVoided = true,
            VoidUserId = "U2",
            VoidDateTime = new DateTime(2026, 1, 1, 8, 20, 0),
            VoidReason = "Salah input",
        };

        visit.AttachTriages([voided]);

        visit.HasTriage.Should().BeFalse();
        visit.Triage.Should().Be(IgdVisitTriageType.Default);
        visit.ListTriage.Should().HaveCount(1);
    }

    [Fact]
    public void UpdateVisitor_WhenActive_UpdatesVisitorIdentity()
    {
        var visit = IgdVisitModel.Create(
            new VisitorType("Mr. X", "L", new DateOnly(3000, 1, 1), "-"),
            TestAudit());
        var updated = new VisitorType("Budi Santoso", "L", new DateOnly(1992, 5, 10), "08123456789");

        visit.UpdateVisitor(updated, TestAudit());

        visit.Visitor.Should().Be(updated);
    }

    [Fact]
    public void RedirectToRawatJalan_WithBookingAndQueue_RecordsTruncatedEventNotes()
    {
        var visit = IgdVisitModel.Create(TestVisitor(), TestAudit());
        var longQueue = new string('Q', 250);

        visit.RedirectToRawatJalan("RDR1", "Alih ke poli", TestAudit(), "BOK000000001", longQueue);

        visit.IsRedirected.Should().BeTrue();
        var redirectEvent = visit.ListEvent.Last();
        redirectEvent.EventKind.Should().Be(IgdEventEnum.Redirect);
        redirectEvent.Notes.Length.Should().BeLessOrEqualTo(200);
        redirectEvent.Notes.Should().Contain("BOK000000001");
    }

    [Fact]
    public void AssessTriage_WithVitalSign_StoresNullableTtvValues()
    {
        var visit = IgdVisitModel.Create(TestVisitor(), TestAudit());
        var vitalSign = new IgdVisitVitalSignType(
            Sistole: 120,
            Diastole: 80,
            HeartRate: 88,
            RespiratoryRate: 20,
            Spo2: 98,
            BodyTemp: 36.5m);

        visit.AssessTriage(
            assessment: TestAtsAssessment(),
            method: TriageMethodEnum.Ats,
            level: TriageLevelEnum.Ats3,
            color: TriageColorEnum.Yellow,
            notes: "Observasi",
            isManualOverrideBlack: false,
            overrideByUserId: "-",
            overrideReason: "-",
            nextReTriageAt: null,
            audit: TestAudit(),
            vitalSign: vitalSign);

        visit.Triage.Sistole.Should().Be(120);
        visit.Triage.Diastole.Should().Be(80);
        visit.Triage.HeartRate.Should().Be(88);
        visit.Triage.RespiratoryRate.Should().Be(20);
        visit.Triage.Spo2.Should().Be(98);
        visit.Triage.BodyTemp.Should().Be(36.5m);
    }

    [Fact]
    public void AssessTriage_WithoutVitalSign_DefaultsTtvToNull()
    {
        var visit = IgdVisitModel.Create(TestVisitor(), TestAudit());

        visit.AssessTriage(
            assessment: TestAtsAssessment(),
            method: TriageMethodEnum.Ats,
            level: TriageLevelEnum.Ats3,
            color: TriageColorEnum.Yellow,
            notes: "Observasi",
            isManualOverrideBlack: false,
            overrideByUserId: "-",
            overrideReason: "-",
            nextReTriageAt: null,
            audit: TestAudit());

        visit.Triage.Sistole.Should().BeNull();
        visit.Triage.Diastole.Should().BeNull();
        visit.Triage.HeartRate.Should().BeNull();
        visit.Triage.RespiratoryRate.Should().BeNull();
        visit.Triage.Spo2.Should().BeNull();
        visit.Triage.BodyTemp.Should().BeNull();
    }

    [Fact]
    public void AssessTriage_WithZeroVitalSignValues_PreservesZeroNotNull()
    {
        var visit = IgdVisitModel.Create(TestVisitor(), TestAudit());
        var vitalSign = new IgdVisitVitalSignType(
            Sistole: 0,
            Diastole: 0,
            HeartRate: 0,
            RespiratoryRate: 0,
            Spo2: 0,
            BodyTemp: null);

        visit.AssessTriage(
            assessment: TestAtsAssessment(),
            method: TriageMethodEnum.Ats,
            level: TriageLevelEnum.Ats1,
            color: TriageColorEnum.Red,
            notes: "Henti jantung",
            isManualOverrideBlack: false,
            overrideByUserId: "-",
            overrideReason: "-",
            nextReTriageAt: null,
            audit: TestAudit(),
            vitalSign: vitalSign);

        visit.Triage.Sistole.Should().Be(0);
        visit.Triage.Diastole.Should().Be(0);
        visit.Triage.HeartRate.Should().Be(0);
        visit.Triage.RespiratoryRate.Should().Be(0);
        visit.Triage.Spo2.Should().Be(0);
        visit.Triage.BodyTemp.Should().BeNull();
    }
}
