using System.Text.Json;
using Bilreg.Application.LabContext.LabResultFeature;
using Bilreg.Application.Shared.EmrLabelFeature;
using Bilreg.Domain.LabContext.LabOrderFeature;
using Bilreg.Domain.LabContext.LabResultFeature;
using Bilreg.Domain.Shared.EmrLabelFeature;
using Bilreg.Domain.Shared.Helpers.CommonValueObjects;
using Bilreg.Test.LabContext.LabOrderFeature;
using FluentAssertions;
using Xunit;

namespace Bilreg.Test.LabContext.LabResultFeature;

public class LabEmrLabelPayloadBuilderTest
{
    private readonly LabEmrLabelPayloadBuilder _sut = new();

    [Fact]
    public void Build_ClinicalPathology_MapsMetadataAndPkItemsWithFlagsAndGroups()
    {
        var snapshot = new PatientSnapshotType(
            "REG-001", "MR-001", "Tn. Budi Santoso", new DateTime(1985, 4, 12), "L", 41);

        var orderItem = LabOrderItemModel.Create(
            testDefinitionId: "LTD-HB",
            labTestCode: "DL",
            labTestName: "Darah Lengkap",
            tarifId: "TRF-01",
            tarifCode: "T-DL",
            tarifName: "Tarif Darah Lengkap",
            tubeType: VacutainerTypeEnum.Edta,
            specimenType: "Whole Blood",
            requiredTubeCount: 1,
            serviceType: LaboratoryServiceType.ClinicalPathology,
            disciplineId: "DISC-PK",
            disciplineName: "Hematologi",
            testGroupId: "GRP-DR",
            testGroupName: "Darah Rutin");

        var line = new LabOrderModel.ResolvedOrderLine(orderItem, [LabOrderTestSupport.SampleComponent()]);
        var order = LabOrderModel.CreateFromEmr(
            emrOrderId: "EMR-ORD-01",
            snapshot: snapshot,
            lines: [line],
            orderNo: "LAB-2026-0001",
            audit: new AuditInfoType("USR-ADM", new DateTime(2026, 11, 30, 8, 0, 0)),
            dokterPerujukId: "DR-001",
            dokterPerujukName: "dr. Andi Sp.PD",
            layananPerujukId: "LYN-IGD",
            layananPerujukName: "IGD",
            clinicalNote: "Suspek anemia",
            serviceType: LaboratoryServiceType.ClinicalPathology);
        order.MarkCharged("TU2026110001", "USR-ADM", new DateTime(2026, 11, 30, 8, 5, 0));
        order.ExecutionRegId = "REG-EXEC-001";

        var document = LabResultDocumentModel.CreateInitial(
            order.OrderId,
            new AuditInfoType("USR-LAB", new DateTime(2026, 11, 30, 9, 0, 0)));

        var verifiedAt = new DateTime(2026, 11, 30, 10, 15, 0);
        document.RecordResult(
            LabResultSourceEnum.Manual,
            [
                new LabResultItemCapture("C1", "LTD-HB", "Darah Lengkap", "HB", "Hemoglobin", 1, LabResultTypeEnum.Numeric, 6.8m, "", "", "", "g/dL", "13.0-17.0", true),
                new LabResultItemCapture("C2", "LTD-HB", "Darah Lengkap", "WBC", "Leukosit", 2, LabResultTypeEnum.Numeric, 14.5m, "", "", "", "10^3/uL", "4.0-10.0", true),
                new LabResultItemCapture("C3", "LTD-HB", "Darah Lengkap", "PLT", "Trombosit", 3, LabResultTypeEnum.Numeric, 250m, "", "", "", "10^3/uL", "150-450", true),
                new LabResultItemCapture("C4", "LTD-HB", "Darah Lengkap", "KET", "Kesan Morfologi", 4, LabResultTypeEnum.Text, 0m, "Normositik normokrom", "", "", "", "", false)
            ],
            "USR-LAB",
            new DateTime(2026, 11, 30, 9, 30, 0));

        // Force one Critical item via Load to verify "CR" flag mapping
        var criticalItems = document.Items.Select((item, idx) =>
            idx == 0 ? item with { FlagStatus = LabResultFlagEnum.Critical } : item).ToList();
        var verifiedDoc = LabResultDocumentModel.Load(
            document.ResultDocumentId,
            document.OrderId,
            versionNo: 2,
            isCurrentVersion: true,
            LabResultSourceEnum.Manual,
            LabResultStatusEnum.Verified,
            new DateTime(2026, 11, 30, 9, 30, 0),
            "USR-LAB",
            verifiedAt,
            "DR-SPPK-01",
            "Koreksi alat",
            new DateTime(2026, 11, 30, 9, 20, 0),
            "USR-LAB",
            "LRD-PREV",
            document.AuditTrail,
            criticalItems,
            expertiseNote: "Anemia berat, perlu evaluasi klinis segera.",
            criticalNote: "Hb 6.8 g/dL dilaporkan ke DPJP.");

        var envelope = _sut.Build(order, verifiedDoc);

        envelope.ReffId.Should().Be("TU2026110001");
        envelope.RegId.Should().Be("REG-EXEC-001");
        envelope.LabelTypeId.Should().Be(EmrLabelTypeEnum.LabResult.ToCode());
        envelope.TglJam.Should().Be("2026-11-30 10:15:00");
        envelope.Keterangan.Should().Be("LAB-2026-0001 - Darah Lengkap");
        envelope.UserrId.Should().Be("DR-SPPK-01");
        envelope.Content.ContentType.Should().Be("json");

        var payload = envelope.Content.Value.Should().BeOfType<LabEmrLabelSyncPayload>().Subject;
        payload.ReffId.Should().Be("TU2026110001");
        payload.RegId.Should().Be("REG-EXEC-001");
        payload.PasienId.Should().Be("MR-001");
        payload.PasienName.Should().Be("Tn. Budi Santoso");
        payload.OrderId.Should().Be(order.OrderId);
        payload.OrderNo.Should().Be("LAB-2026-0001");
        payload.ResultDocumentId.Should().Be(verifiedDoc.ResultDocumentId);
        payload.VersionNo.Should().Be(2);
        payload.Discipline.Should().Be("PK");
        payload.TglJamHasil.Should().Be(verifiedAt);
        payload.DokterPerujukId.Should().Be("DR-001");
        payload.DokterPerujukName.Should().Be("dr. Andi Sp.PD");
        payload.LayananPerujukId.Should().Be("LYN-IGD");
        payload.LayananPerujukName.Should().Be("IGD");
        payload.VerifiedUserId.Should().Be("DR-SPPK-01");
        payload.VerifiedUserName.Should().Be("DR-SPPK-01");
        payload.ExpertiseNote.Should().Be("Anemia berat, perlu evaluasi klinis segera.");
        payload.CriticalNote.Should().Be("Hb 6.8 g/dL dilaporkan ke DPJP.");
        payload.PaPayload.Should().BeNull();
        payload.MicroPayload.Should().BeNull();

        payload.PkItems.Should().HaveCount(4);
        var hb = payload.PkItems[0];
        hb.TestDepartement.Should().Be("Hematologi");
        hb.TestGroup.Should().Be("Darah Rutin");
        hb.TestId.Should().Be("LTD-HB");
        hb.TestName.Should().Be("Hemoglobin");
        hb.ComponentCode.Should().Be("HB");
        hb.ResultValue.Should().Be("6.8");
        hb.Unit.Should().Be("g/dL");
        hb.ReferenceRange.Should().Be("13.0-17.0");
        hb.Flag.Should().Be("CR");
        hb.Note.Should().Be("KRITIS");
        hb.ValidatorName.Should().Be("DR-SPPK-01");

        payload.PkItems[1].Flag.Should().Be("H");
        payload.PkItems[1].Note.Should().BeEmpty();
        payload.PkItems[2].Flag.Should().BeEmpty();
        payload.PkItems[3].ResultValue.Should().Be("Normositik normokrom");
    }

    [Fact]
    public void Build_WhenExecutionRegIdEmpty_FallsBackToPatientRegId()
    {
        var snapshot = new PatientSnapshotType("REG-SNAP-01", "MR-02", "Ny. Sari", new DateTime(1990, 1, 1), "P", 36);
        var order = LabOrderTestSupport.CreateEmrOrder(snapshot: snapshot);
        order.MarkCharged("TU002", "U1");

        var doc = LabResultDocumentModel.CreateInitial(order.OrderId, new AuditInfoType("U1", new DateTime(2026, 11, 30, 8, 0, 0)));
        doc.RecordResult(LabResultSourceEnum.Manual, [LabResultTestSupport.Capture()], "U1", new DateTime(2026, 11, 30, 8, 10, 0));
        doc.MarkRecorded("U1", new DateTime(2026, 11, 30, 8, 10, 0));
        doc.Verify("DR-PK", new DateTime(2026, 11, 30, 8, 20, 0));

        var envelope = _sut.Build(order, doc);

        envelope.RegId.Should().Be("REG-SNAP-01");
        var payload = envelope.Content.Value.Should().BeOfType<LabEmrLabelSyncPayload>().Subject;
        payload.RegId.Should().Be("REG-SNAP-01");
    }

    [Fact]
    public void Build_AnatomicalPathology_MapsPaPayloadAlignedWithOwareContract()
    {
        var snapshot = new PatientSnapshotType("REG-PA-01", "MR-PA-01", "Ny. Setyawati", new DateTime(1980, 5, 12), "P", 46);
        var orderItem = LabOrderItemModel.Create(
            testDefinitionId: "LTD-PA-01",
            labTestCode: "PA-BIO",
            labTestName: "Biopsi Jaringan Mammae",
            tarifId: "TRF-PA",
            tarifCode: "T-PA",
            tarifName: "Tarif PA",
            tubeType: VacutainerTypeEnum.None,
            specimenType: "Jaringan Mammae",
            requiredTubeCount: 1,
            serviceType: LaboratoryServiceType.AnatomicalPathology,
            disciplineId: "DISC-PA",
            disciplineName: "Patologi Anatomi",
            testGroupId: "GRP-PA",
            testGroupName: "Histopatologi");

        var order = LabOrderModel.CreateFromEmr(
            emrOrderId: "EMR-PA-01",
            snapshot: snapshot,
            lines: [new LabOrderModel.ResolvedOrderLine(orderItem, [LabOrderTestSupport.SampleComponent("PA_REG_NO", "PA_REG_NO", "Nomor Registrasi PA", LabResultTypeEnum.Text, "", "", 1, false)])],
            orderNo: "LAB-PA-001",
            audit: new AuditInfoType("U1", new DateTime(2026, 11, 29, 9, 0, 0)),
            dokterPerujukId: "DR-B",
            dokterPerujukName: "dr. Bambang Sp.B",
            layananPerujukId: "LYN-BD",
            layananPerujukName: "Poli Bedah",
            clinicalNote: "Tumor mammae sinistra",
            serviceType: LaboratoryServiceType.AnatomicalPathology);
        order.MarkCharged("TU-PA-001", "U1", new DateTime(2026, 11, 29, 9, 5, 0));
        order.CollectSpecimen("U1", new CollectionInfoType(new DateTime(2026, 11, 29, 9, 30, 0), "U1", "Fiksasi formalin"), new DateTime(2026, 11, 29, 9, 30, 0));

        var verifiedAt = new DateTime(2026, 11, 30, 14, 0, 0);
        var doc = LabResultDocumentModel.Load(
            "LRD-PA-001",
            order.OrderId,
            1,
            true,
            LabResultSourceEnum.Manual,
            LabResultStatusEnum.Verified,
            new DateTime(2026, 11, 30, 13, 0, 0),
            "USR-PA",
            verifiedAt,
            "DR-SPPA-01",
            "",
            new DateTime(3000, 1, 1),
            "",
            "",
            AuditTrailType.Create("USR-PA", new DateTime(2026, 11, 30, 13, 0, 0)),
            [
                new LabResultItemModel(1, "PA_REG_NO", "LTD-PA-01", "Biopsi Jaringan Mammae", "PA_REG_NO", "Nomor Registrasi PA", 1, LabResultTypeEnum.Text, 0m, "H.26.0452", "", "", "", "", false, LabResultFlagEnum.Normal),
                new LabResultItemModel(2, "PA_SLIDE_NO", "LTD-PA-01", "Biopsi Jaringan Mammae", "PA_SLIDE_NO", "Nomor Sediaan / Slide", 2, LabResultTypeEnum.Text, 0m, "SL-01 s/d SL-03", "", "", "", "", false, LabResultFlagEnum.Normal),
                new LabResultItemModel(3, "PA_SPECIMEN_SITE", "LTD-PA-01", "Biopsi Jaringan Mammae", "PA_SPECIMEN_SITE", "Asal / Lokasi Jaringan", 3, LabResultTypeEnum.Text, 0m, "Biopsi Mammae Sinistra", "", "", "", "", false, LabResultFlagEnum.Normal),
                new LabResultItemModel(4, "PA_SPECIMEN_ADEQUACY", "LTD-PA-01", "Biopsi Jaringan Mammae", "PA_SPECIMEN_ADEQUACY", "Kecukupan Sediaan (Adekuasi)", 4, LabResultTypeEnum.Narrative, 0m, "", "", "Adekuat", "", "", false, LabResultFlagEnum.Normal),
                new LabResultItemModel(5, "PA_MACROSCOPIC", "LTD-PA-01", "Biopsi Jaringan Mammae", "PA_MACROSCOPIC", "Pemeriksaan Makroskopis", 5, LabResultTypeEnum.Narrative, 0m, "", "", "3 potong jaringan putih keabuan", "", "", false, LabResultFlagEnum.Normal),
                new LabResultItemModel(6, "PA_MICROSCOPIC", "LTD-PA-01", "Biopsi Jaringan Mammae", "PA_MICROSCOPIC", "Pemeriksaan Mikroskopis", 6, LabResultTypeEnum.Narrative, 0m, "", "", "Proliferasi epitel duktus atipik", "", "", false, LabResultFlagEnum.Normal),
                new LabResultItemModel(7, "PA_CONCLUSION", "LTD-PA-01", "Biopsi Jaringan Mammae", "PA_CONCLUSION", "Kesimpulan / Diagnosis Patologi", 7, LabResultTypeEnum.Narrative, 0m, "", "", "Invasive Ductal Carcinoma", "", "", false, LabResultFlagEnum.Normal),
                new LabResultItemModel(8, "PA_RECOMMENDATION", "LTD-PA-01", "Biopsi Jaringan Mammae", "PA_RECOMMENDATION", "Rekomendasi Klinis", 8, LabResultTypeEnum.Narrative, 0m, "", "", "Evaluasi ER/PR/HER2", "", "", false, LabResultFlagEnum.Normal),
                new LabResultItemModel(9, "PA_SNOMED", "LTD-PA-01", "Biopsi Jaringan Mammae", "PA_SNOMED", "Kode Morfologi (ICD-O / SNOMED)", 9, LabResultTypeEnum.Text, 0m, "8500/3", "", "", "", "", false, LabResultFlagEnum.Normal)
            ],
            expertiseNote: "Konfirmasi IHK");

        var envelope = _sut.Build(order, doc);

        envelope.LabelTypeId.Should().Be(EmrLabelTypeEnum.PaResult.ToCode());
        envelope.ReffId.Should().Be("TU-PA-001");
        envelope.Keterangan.Should().Be("LAB-PA-001 - Biopsi Jaringan Mammae");
        envelope.UserrId.Should().Be("DR-SPPA-01");
        envelope.Content.ContentType.Should().Be("json");

        var payload = envelope.Content.Value.Should().BeOfType<LabEmrLabelSyncPayload>().Subject;
        payload.Discipline.Should().Be("PA");
        payload.ReffId.Should().Be("TU-PA-001");
        payload.PkItems.Should().BeEmpty();
        payload.MicroPayload.Should().BeNull();
        payload.PaPayload.Should().NotBeNull();

        var pa = payload.PaPayload!;
        pa.CaseNumber.Should().Be("H.26.0452");
        pa.SlideNo.Should().Be("SL-01 s/d SL-03");
        pa.SpecimenSite.Should().Be("Biopsi Mammae Sinistra");
        pa.SpecimenAdequacy.Should().Be("Adekuat");
        pa.ClinicalDiagnosis.Should().Be("Tumor mammae sinistra");
        pa.ProcedureType.Should().Be("Biopsi Jaringan Mammae");
        pa.Macroscopic.Should().Be("3 potong jaringan putih keabuan");
        pa.Microscopic.Should().Be("Proliferasi epitel duktus atipik");
        pa.Conclusion.Should().Be("Invasive Ductal Carcinoma");
        pa.Recommendation.Should().Be("Evaluasi ER/PR/HER2");
        pa.ReceivedDate.Should().Be("2026-11-29");
        pa.ExamDate.Should().Be("2026-11-30");
        pa.CompletedDate.Should().Be("2026-11-30");
        pa.IcdOMorphology.Should().Be("8500/3");
    }

    [Fact]
    public void Build_Microbiology_WithGrowthAndAst_MapsMicroPayloadAlignedWithOwareContract()
    {
        var snapshot = new PatientSnapshotType("REG-MIC-01", "MR-MIC-01", "Tn. Hendra", new DateTime(1982, 7, 19), "L", 44);
        var orderItem = LabOrderItemModel.Create(
            testDefinitionId: "LTD-MIC-01",
            labTestCode: "KUL-UR",
            labTestName: "Kultur Urin & AST",
            tarifId: "TRF-MIC",
            tarifCode: "T-MIC",
            tarifName: "Tarif Kultur",
            tubeType: VacutainerTypeEnum.None,
            specimenType: "Urin Midstream",
            requiredTubeCount: 1,
            serviceType: LaboratoryServiceType.Microbiology,
            disciplineId: "DISC-MIK",
            disciplineName: "Mikrobiologi",
            testGroupId: "GRP-KUL",
            testGroupName: "Kultur");

        var order = LabOrderModel.CreateFromEmr(
            emrOrderId: "EMR-MIC-01",
            snapshot: snapshot,
            lines: [new LabOrderModel.ResolvedOrderLine(orderItem, [LabOrderTestSupport.SampleComponent("MIC_DIRECT_SMEAR", "MIC_DIRECT_SMEAR", "Pemeriksaan Mikroskopis Langsung", LabResultTypeEnum.Text, "", "", 1, false)])],
            orderNo: "LAB-MIC-001",
            audit: new AuditInfoType("U1", new DateTime(2026, 11, 28, 10, 0, 0)),
            serviceType: LaboratoryServiceType.Microbiology);
        order.MarkCharged("TU-MIC-001", "U1");

        var doc = LabResultDocumentModel.Load(
            "LRD-MIC-001",
            order.OrderId,
            1,
            true,
            LabResultSourceEnum.Manual,
            LabResultStatusEnum.Verified,
            new DateTime(2026, 11, 30, 9, 0, 0),
            "USR-MIC",
            new DateTime(2026, 11, 30, 11, 0, 0),
            "DR-SPMK-01",
            "",
            new DateTime(3000, 1, 1),
            "",
            "",
            AuditTrailType.Create("USR-MIC", new DateTime(2026, 11, 30, 9, 0, 0)),
            [
                new LabResultItemModel(1, "MIC_DIRECT_SMEAR", "LTD-MIC-01", "Kultur Urin & AST", "MIC_DIRECT_SMEAR", "Pemeriksaan Mikroskopis Langsung", 1, LabResultTypeEnum.Text, 0m, "Basil gram negatif", "", "", "", "", false, LabResultFlagEnum.Normal),
                new LabResultItemModel(2, "MIC_GROWTH_STATUS", "LTD-MIC-01", "Kultur Urin & AST", "MIC_GROWTH_STATUS", "Pertumbuhan Kuman", 2, LabResultTypeEnum.Option, 0m, "", "Ada Pertumbuhan", "", "", "", false, LabResultFlagEnum.Normal),
                new LabResultItemModel(3, "MIC_COLONY_COUNT", "LTD-MIC-01", "Kultur Urin & AST", "MIC_COLONY_COUNT", "Hitung Koloni", 3, LabResultTypeEnum.Text, 0m, "> 10^5", "", "", "CFU/mL", "", false, LabResultFlagEnum.Normal),
                new LabResultItemModel(4, "MIC_ISOLATED_ORGANISM", "LTD-MIC-01", "Kultur Urin & AST", "MIC_ISOLATED_ORGANISM", "Organisme yang Ditemukan", 4, LabResultTypeEnum.Text, 0m, "Escherichia coli", "", "", "", "", false, LabResultFlagEnum.Normal),
                new LabResultItemModel(5, "AST_MER", "LTD-MIC-01", "Kultur Urin & AST", "AST_MER", "AST: Meropenem", 5, LabResultTypeEnum.Option, 0m, "<= 0.25 ug/mL", "S", "", "", "<= 1", false, LabResultFlagEnum.Normal),
                new LabResultItemModel(6, "AST_CIP", "LTD-MIC-01", "Kultur Urin & AST", "AST_CIP", "AST: Ciprofloxacin", 6, LabResultTypeEnum.Option, 0m, ">= 4 ug/mL", "R", "", "", "<= 0.25", false, LabResultFlagEnum.High)
            ],
            expertiseNote: "ESBL positif; sensitif Karbapenem.");

        var envelope = _sut.Build(order, doc);

        envelope.LabelTypeId.Should().Be(EmrLabelTypeEnum.MicrobiologyResult.ToCode());
        envelope.ReffId.Should().Be("TU-MIC-001");
        envelope.UserrId.Should().Be("DR-SPMK-01");
        envelope.Content.ContentType.Should().Be("json");

        var payload = envelope.Content.Value.Should().BeOfType<LabEmrLabelSyncPayload>().Subject;
        payload.Discipline.Should().Be("MICRO");
        payload.PkItems.Should().BeEmpty();
        payload.PaPayload.Should().BeNull();
        payload.MicroPayload.Should().NotBeNull();

        var micro = payload.MicroPayload!;
        micro.Specimen.Should().Be("Urin Midstream");
        micro.Observations.Should().HaveCount(2);
        micro.Observations[0].ObservationName.Should().Be("Pemeriksaan Mikroskopis Langsung");
        micro.Observations[0].Result.Should().Be("Basil gram negatif");
        micro.Observations[1].ObservationName.Should().Be("Hitung Koloni");
        micro.Observations[1].Result.Should().Be("> 10^5");
        micro.Observations[1].Unit.Should().Be("CFU/mL");

        micro.Culture.Should().NotBeNull();
        micro.Culture!.GrowthStatus.Should().Be("Growth");
        micro.Culture.GrowthDescription.Should().Be("Ada Pertumbuhan");
        micro.Culture.Isolates.Should().ContainSingle();

        var isolate = micro.Culture.Isolates[0];
        isolate.Identifications.Should().ContainSingle(i => i.OrganismName == "Escherichia coli");
        isolate.AntibioticSusceptibilities.Should().HaveCount(2);
        isolate.AntibioticSusceptibilities[0].AntibioticName.Should().Be("Meropenem");
        isolate.AntibioticSusceptibilities[0].RawValue.Should().Be("<= 0.25 ug/mL");
        isolate.AntibioticSusceptibilities[0].Interpretation.Should().Be("S");
        isolate.AntibioticSusceptibilities[1].AntibioticName.Should().Be("Ciprofloxacin");
        isolate.AntibioticSusceptibilities[1].Interpretation.Should().Be("R");

        micro.Conclusion.Should().Be("ESBL positif; sensitif Karbapenem.");
    }

    [Fact]
    public void Build_Microbiology_SterileNoGrowth_SetsNoGrowthAndEmptyIsolates()
    {
        var snapshot = new PatientSnapshotType("REG-MIC-02", "MR-MIC-02", "Ny. Ratna", new DateTime(1990, 3, 10), "P", 36);
        var orderItem = LabOrderItemModel.Create(
            "LTD-MIC-02", "KUL-DR", "Kultur Darah", "TRF-M2", "T-M2", "Kultur Darah",
            VacutainerTypeEnum.None, "Darah", 1, serviceType: LaboratoryServiceType.Microbiology);
        var order = LabOrderModel.CreateFromEmr(
            "EMR-MIC-02",
            snapshot,
            [new LabOrderModel.ResolvedOrderLine(orderItem, [LabOrderTestSupport.SampleComponent("MIC_GROWTH_STATUS", "MIC_GROWTH_STATUS", "Pertumbuhan Kuman", LabResultTypeEnum.Option, "", "", 1, false)])],
            "LAB-MIC-002",
            new AuditInfoType("U1", DateTime.Now),
            serviceType: LaboratoryServiceType.Microbiology);
        order.MarkCharged("TU-MIC-002", "U1");

        var doc = LabResultDocumentModel.Load(
            "LRD-MIC-002",
            order.OrderId,
            1,
            true,
            LabResultSourceEnum.Manual,
            LabResultStatusEnum.Verified,
            DateTime.Now,
            "USR-MIC",
            DateTime.Now,
            "DR-SPMK-01",
            "",
            new DateTime(3000, 1, 1),
            "",
            "",
            AuditTrailType.Create("USR-MIC", DateTime.Now),
            [
                new LabResultItemModel(1, "MIC_GROWTH_STATUS", "LTD-MIC-02", "Kultur Darah", "MIC_GROWTH_STATUS", "Pertumbuhan Kuman", 1, LabResultTypeEnum.Option, 0m, "", "Tidak Ada Pertumbuhan Kuman (Steril)", "", "", "", false, LabResultFlagEnum.Normal),
                new LabResultItemModel(2, "MIC_ISOLATED_ORGANISM", "LTD-MIC-02", "Kultur Darah", "MIC_ISOLATED_ORGANISM", "Organisme yang Ditemukan", 2, LabResultTypeEnum.Text, 0m, "-", "", "", "", "", false, LabResultFlagEnum.Normal)
            ],
            expertiseNote: "Kultur darah steril 5 hari.");

        var envelope = _sut.Build(order, doc);
        var payload = envelope.Content.Value.Should().BeOfType<LabEmrLabelSyncPayload>().Subject;

        payload.MicroPayload.Should().NotBeNull();
        payload.MicroPayload!.Culture!.GrowthStatus.Should().Be("NoGrowth");
        payload.MicroPayload.Culture.Isolates.Should().BeEmpty();
        payload.MicroPayload.Conclusion.Should().Be("Kultur darah steril 5 hari.");
    }

    [Fact]
    public void BuildJson_RoundTrip_PreservesEmrLabelGenPayloadAndInnerContent()
    {
        var order = LabOrderTestSupport.CreateEmrOrder();
        order.MarkCharged("TU-SER-01", "U1");
        var doc = LabResultDocumentModel.CreateInitial(order.OrderId, new AuditInfoType("U1", new DateTime(2026, 11, 30, 8, 0, 0)));
        doc.RecordResult(LabResultSourceEnum.Manual, [LabResultTestSupport.Capture(numeric: 13.2m)], "U1", new DateTime(2026, 11, 30, 9, 0, 0));
        doc.MarkRecorded("U1", new DateTime(2026, 11, 30, 9, 0, 0));
        doc.Verify("DR-SPPK", new DateTime(2026, 11, 30, 10, 0, 0), "Normal");

        var json = _sut.BuildJson(order, doc);
        using var jsonDoc = JsonDocument.Parse(json);
        var root = jsonDoc.RootElement;

        root.GetProperty("reffId").GetString().Should().Be("TU-SER-01");
        root.GetProperty("labelTypeId").GetString().Should().Be("06");
        root.GetProperty("tglJam").GetString().Should().Be("2026-11-30 10:00:00");
        root.GetProperty("userrId").GetString().Should().Be("DR-SPPK");

        var content = root.GetProperty("content");
        content.GetProperty("contentType").GetString().Should().Be("json");

        var deserialized = JsonSerializer.Deserialize<LabEmrLabelSyncPayload>(
            content.GetProperty("value").GetRawText(),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        deserialized.Should().NotBeNull();
        deserialized!.ReffId.Should().Be("TU-SER-01");
        deserialized.Discipline.Should().Be("PK");
        deserialized.PkItems.Should().ContainSingle();
        deserialized.PkItems[0].ResultValue.Should().Be("13.2");
    }

    [Fact]
    public void Build_NullOrderOrResult_ThrowsArgumentNullException()
    {
        var order = LabOrderTestSupport.CreateEmrOrder();
        var doc = LabResultDocumentModel.Default;

        var actNullOrder = () => _sut.Build(null!, doc);
        var actNullResult = () => _sut.Build(order, null!);

        actNullOrder.Should().Throw<ArgumentNullException>();
        actNullResult.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Build_RecordedPartialPk_SetsIsVerifiedFalseAndPendingItemsAsHasilMenyusul()
    {
        var order = LabOrderTestSupport.CreateEmrOrder();
        order.MarkCharged("TU-PARTIAL-01", "U1");

        var doc = LabResultDocumentModel.CreateInitial(
            order.OrderId,
            new AuditInfoType("U1", new DateTime(2026, 12, 1, 8, 0, 0)));

        doc.RecordResult(
            LabResultSourceEnum.Manual,
            [
                new LabResultItemCapture("C1", "LTD-01", "Darah Lengkap", "HB", "Hemoglobin", 1, LabResultTypeEnum.Numeric, 0m, "", "", "", "g/dL", "13.0-17.0", true, IsValueFilled: true),
                new LabResultItemCapture("C2", "LTD-01", "Darah Lengkap", "WBC", "Leukosit", 2, LabResultTypeEnum.Numeric, 0m, "", "", "", "10^3/uL", "4.0-10.0", true, IsValueFilled: false)
            ],
            "U1",
            new DateTime(2026, 12, 1, 9, 0, 0));
        doc.MarkRecorded("U1", new DateTime(2026, 12, 1, 9, 0, 0));

        var envelope = _sut.Build(order, doc);

        envelope.LabelTypeId.Should().Be("06");
        envelope.UserrId.Should().Be("U1");

        var payload = envelope.Content.Value.Should().BeOfType<LabEmrLabelSyncPayload>().Subject;
        payload.IsVerified.Should().BeFalse();
        payload.PkItems.Should().HaveCount(2);

        payload.PkItems[0].IsPending.Should().BeFalse();
        payload.PkItems[0].ResultValue.Should().Be("0");

        payload.PkItems[1].IsPending.Should().BeTrue();
        payload.PkItems[1].ResultValue.Should().Be("Hasil Menyusul");
        payload.PkItems[1].Flag.Should().BeEmpty();
        payload.PkItems[1].Note.Should().BeEmpty();
    }

    [Fact]
    public void Build_VerifiedPk_SetsIsVerifiedTrueAndIsPendingFalse()
    {
        var order = LabOrderTestSupport.CreateEmrOrder();
        order.MarkCharged("TU-VER-01", "U1");

        var doc = LabResultDocumentModel.CreateInitial(
            order.OrderId,
            new AuditInfoType("U1", new DateTime(2026, 12, 1, 8, 0, 0)));
        doc.RecordResult(
            LabResultSourceEnum.Manual,
            [new LabResultItemCapture("C1", "LTD-01", "Darah Lengkap", "HB", "Hemoglobin", 1, LabResultTypeEnum.Numeric, 13.5m, "", "", "", "g/dL", "13.0-17.0", true, IsValueFilled: true)],
            "U1",
            new DateTime(2026, 12, 1, 9, 0, 0));
        doc.MarkRecorded("U1", new DateTime(2026, 12, 1, 9, 0, 0));
        doc.Verify("DR-SPPK", new DateTime(2026, 12, 1, 10, 0, 0), "Normal");

        var envelope = _sut.Build(order, doc);
        var payload = envelope.Content.Value.Should().BeOfType<LabEmrLabelSyncPayload>().Subject;

        payload.IsVerified.Should().BeTrue();
        payload.PkItems.Should().ContainSingle();
        payload.PkItems[0].IsPending.Should().BeFalse();
        payload.PkItems[0].ResultValue.Should().Be("13.5");
    }

    [Fact]
    public void Build_NonNumericAbnormalPkItem_MapsFlagToAsterisk_AndKeepsCriticalAsCr()
    {
        var order = LabOrderTestSupport.CreateEmrOrder();
        order.MarkCharged("TU-NN-01", "U1");

        var doc = LabResultDocumentModel.CreateInitial(
            order.OrderId,
            new AuditInfoType("U1", new DateTime(2026, 12, 1, 8, 0, 0)));
        doc.RecordResult(
            LabResultSourceEnum.Manual,
            [
                new LabResultItemCapture("C1", "LTD-01", "Urinalisa", "PROT", "Protein Urine", 1, LabResultTypeEnum.Option, 0m, "", "Positif", "", "", "Negatif", true, IsValueFilled: true),
                new LabResultItemCapture("C2", "LTD-01", "Serologi", "HBSAG", "HBsAg", 2, LabResultTypeEnum.Text, 0m, "Reaktif", "", "", "", "Non-Reaktif", true, IsValueFilled: true, FlagStatusOverride: LabResultFlagEnum.Critical)
            ],
            "U1",
            new DateTime(2026, 12, 1, 9, 0, 0));
        doc.MarkRecorded("U1", new DateTime(2026, 12, 1, 9, 0, 0));

        var envelope = _sut.Build(order, doc);
        var payload = envelope.Content.Value.Should().BeOfType<LabEmrLabelSyncPayload>().Subject;

        payload.PkItems.Should().HaveCount(2);
        payload.PkItems[0].Flag.Should().Be("*");
        payload.PkItems[1].Flag.Should().Be("CR");
    }
}
