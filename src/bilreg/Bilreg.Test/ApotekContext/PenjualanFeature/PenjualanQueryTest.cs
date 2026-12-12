using Bilreg.Application.ApotekContext.PenjualanFeature;
using Bilreg.Application.ApotekContext.PenjualanFeature.UseCases;
using Bilreg.Domain.ApotekContext.PenjualanFeature;
using Bilreg.Domain.ApotekContext.Shared;
using FluentAssertions;

namespace Bilreg.Test.ApotekContext.PenjualanFeature;

public class PenjualanQueryTest
{
    private readonly InMemoryPenjualanRepo _repo = new();

    private PenjualanModel CreateSampleModel(
        string penjualanId,
        DateTime date,
        string regId = "REG001",
        string pasienName = "Pasien Uji",
        PenjualanStatusEnum status = PenjualanStatusEnum.Issued,
        bool isVoid = false)
    {
        var item = PenjualanItemModel.Create(
            noUrut: 1,
            penjualanItemId: $"{penjualanId}001",
            brgId: "BRG001",
            brgName: "Paracetamol 500mg",
            satuanId: "TAB",
            satuanName: "Tablet",
            qty: 10,
            hargaSatuan: 1000m,
            diskon: 0m,
            biaya: 2000m,
            taxProsen: 0m,
            taxRupiah: 0m,
            fee: 0m);

        var model = PenjualanModel.Rehydrate(
            penjualanId: penjualanId,
            penjualanDate: date,
            penjualanTime: date.ToString("HH:mm:ss"),
            petugasId: "USER01",
            jenisPenjualan: JenisPenjualanEnum.PrescriptionBased,
            status: isVoid ? PenjualanStatusEnum.Cancelled : status,
            resepId: "RSP001",
            layananResepId: "POLI01",
            dokterId: "DOK001",
            layananId: "APT01",
            regId: regId,
            pasienName: pasienName,
            pasienAlamat: "Jl. Merdeka No. 1",
            pasienAlamat2: "",
            pasienKota: "Pekalongan",
            sex: "L",
            tipeJaminanId: "00000",
            kelasId: "3",
            sumSubTotal: 10000m,
            sumBiaya: 2000m,
            sumTaxRupiah: 0m,
            subTotal: 12000m,
            diskonLain: 0m,
            biayaLain: 0m,
            pembulatan: 0m,
            bulat: 0m,
            grandTotal: 12000m,
            kas: 0m,
            bank: 0m,
            kartuKredit: 0m,
            sisa: 12000m,
            trsKwitansiId: "",
            trsChargeId: "",
            trsMutasiId: "",
            tglSerah: new DateTime(3000, 1, 1),
            jamSerah: "00:00:00",
            petugasSerah: "",
            isVoid: isVoid,
            tglVoid: isVoid ? date : new DateTime(3000, 1, 1),
            jamVoid: isVoid ? "12:00:00" : "00:00:00",
            petugasVoid: isVoid ? "USER01" : "",
            voidReason: isVoid ? "Alasan Void" : "",
            items: new[] { item },
            version: 1);

        _repo.SaveChanges(model);
        return model;
    }

    [Fact]
    public async Task GetById_returns_detail_response_when_found()
    {
        // Arrange
        var date = new DateTime(2026, 10, 18, 9, 30, 0);
        var seeded = CreateSampleModel("DU2730001A", date, "REG100", "Ahmad Fauzi");
        var sut = new PenjualanGetByIdHandler(_repo);

        // Act
        var result = await sut.Handle(new PenjualanGetByIdQry("DU2730001A"), default);

        // Assert
        result.Should().NotBeNull();
        result!.PenjualanId.Should().Be("DU2730001A");
        result.RegId.Should().Be("REG100");
        result.PasienName.Should().Be("Ahmad Fauzi");
        result.GrandTotal.Should().Be(12000m);
        result.Items.Should().HaveCount(1);
        result.Items[0].BrgId.Should().Be("BRG001");
        result.Items[0].HargaSatuan.Should().Be(1000m);
        result.Items[0].Total.Should().Be(12000m);
    }

    [Fact]
    public async Task GetById_returns_null_when_not_found()
    {
        // Arrange
        var sut = new PenjualanGetByIdHandler(_repo);

        // Act
        var result = await sut.Handle(new PenjualanGetByIdQry("DU9999999A"), default);

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public async Task ListByReg_returns_all_active_sales_for_registration()
    {
        // Arrange
        var date1 = new DateTime(2026, 10, 18, 8, 0, 0);
        var date2 = new DateTime(2026, 10, 18, 10, 0, 0);

        CreateSampleModel("DU2730001A", date1, "REG200", "Siti Aminah");
        CreateSampleModel("DU2730002A", date2, "REG200", "Siti Aminah");
        CreateSampleModel("DU2730003A", date2, "REG200", "Siti Aminah", isVoid: true); // Voided
        CreateSampleModel("DU2730004A", date2, "REG300", "Other Patient"); // Other Reg

        var sut = new PenjualanListByRegHandler(_repo);

        // Act
        var result = await sut.Handle(new PenjualanListByRegQry("REG200"), default);

        // Assert
        result.Should().HaveCount(2);
        result.Select(x => x.PenjualanId).Should().Contain("DU2730001A", "DU2730002A");
        result.Select(x => x.PenjualanId).Should().NotContain("DU2730003A");
        result.Select(x => x.PenjualanId).Should().NotContain("DU2730004A");
    }

    [Fact]
    public async Task Worklist_returns_sales_filtered_by_business_date_and_status()
    {
        // Arrange
        var today = new DateOnly(2026, 10, 18);
        var yesterday = new DateOnly(2026, 10, 17);

        CreateSampleModel("DU2730010A", today.ToDateTime(new TimeOnly(8, 0)), status: PenjualanStatusEnum.Issued);
        CreateSampleModel("DU2730011A", today.ToDateTime(new TimeOnly(9, 0)), status: PenjualanStatusEnum.FinanciallyCleared);
        CreateSampleModel("DU2730012A", today.ToDateTime(new TimeOnly(10, 0)), status: PenjualanStatusEnum.Issued, isVoid: true); // Voided
        CreateSampleModel("DU2730013A", yesterday.ToDateTime(new TimeOnly(11, 0)), status: PenjualanStatusEnum.Issued); // Yesterday

        var sut = new PenjualanWorklistHandler(_repo);

        // Act 1: Worklist without status filter
        var allToday = await sut.Handle(new PenjualanWorklistQry(today), default);

        // Assert 1
        allToday.Should().HaveCount(2);
        allToday.Select(x => x.PenjualanId).Should().Contain("DU2730010A", "DU2730011A");

        // Act 2: Worklist with status filter (Issued = 2)
        var issuedOnly = await sut.Handle(new PenjualanWorklistQry(today, StatusFilter: (int)PenjualanStatusEnum.Issued), default);

        // Assert 2
        issuedOnly.Should().HaveCount(1);
        issuedOnly[0].PenjualanId.Should().Be("DU2730010A");
    }

    [Fact]
    public async Task History_throws_ApotekDomainException_when_end_date_before_start_date()
    {
        var sut = new PenjualanHistoryHandler(_repo);
        var qry = new PenjualanHistoryQry(
            StartDate: new DateOnly(2026, 10, 18),
            EndDate: new DateOnly(2026, 10, 17));

        var act = async () => await sut.Handle(qry, default);

        await act.Should().ThrowAsync<ApotekDomainException>();
    }

    [Fact]
    public async Task History_throws_ApotekDomainException_when_date_range_exceeds_31_days()
    {
        var sut = new PenjualanHistoryHandler(_repo);
        var qry = new PenjualanHistoryQry(
            StartDate: new DateOnly(2026, 10, 1),
            EndDate: new DateOnly(2026, 11, 1)); // DayNumber diff = 31 (> 30)

        var act = async () => await sut.Handle(qry, default);

        await act.Should().ThrowAsync<ApotekDomainException>();
    }

    [Fact]
    public async Task History_allows_31_day_inclusive_range_and_clamps_pagination()
    {
        var start = new DateOnly(2026, 10, 1);
        var end = new DateOnly(2026, 10, 31); // DayNumber diff = 30 (31 days inclusive)

        CreateSampleModel("DU2730020A", start.ToDateTime(new TimeOnly(8, 0)), "REG001", "Pasien A");
        CreateSampleModel("DU2730021A", end.ToDateTime(new TimeOnly(9, 0)), "REG002", "Pasien B", isVoid: true);
        CreateSampleModel("DU2730022A", end.ToDateTime(new TimeOnly(10, 0)), "REG003", "Pasien C");

        var sut = new PenjualanHistoryHandler(_repo);

        // Page < 1 and PageSize > 100 should clamp to Page=1, PageSize=100
        var resMax = await sut.Handle(new PenjualanHistoryQry(start, end, Page: 0, PageSize: 500), default);
        resMax.Page.Should().Be(1);
        resMax.PageSize.Should().Be(100);
        resMax.TotalCount.Should().Be(3);
        resMax.TotalPages.Should().Be(1);
        resMax.Items.Should().HaveCount(3);
        resMax.Items.Should().Contain(x => x.PenjualanId == "DU2730021A" && x.IsVoid);

        // PageSize < 1 should clamp to 1
        var resMin = await sut.Handle(new PenjualanHistoryQry(start, end, Page: 2, PageSize: 0), default);
        resMin.Page.Should().Be(2);
        resMin.PageSize.Should().Be(1);
        resMin.TotalCount.Should().Be(3);
        resMin.TotalPages.Should().Be(3);
        resMin.Items.Should().HaveCount(1);
    }

    [Fact]
    public async Task GetById_sets_IsBillingClosed_from_permission_port_when_charge_exists()
    {
        var date = new DateTime(2026, 10, 18, 9, 30, 0);
        var model = CreateSampleModel("DU2730030A", date, "REG300", "Siti Rahma");
        model.SetChargeId("BI0000001A");
        _repo.SaveChanges(model);

        var denyPermission = new FakeTataRekeningPermissionPort { AllowModificationResult = false };
        var sutClosed = new PenjualanGetByIdHandler(_repo, denyPermission);
        var resClosed = await sutClosed.Handle(new PenjualanGetByIdQry("DU2730030A"), default);
        resClosed!.IsBillingClosed.Should().BeTrue();

        var allowPermission = new FakeTataRekeningPermissionPort { AllowModificationResult = true };
        var sutOpen = new PenjualanGetByIdHandler(_repo, allowPermission);
        var resOpen = await sutOpen.Handle(new PenjualanGetByIdQry("DU2730030A"), default);
        resOpen!.IsBillingClosed.Should().BeFalse();
    }

    [Fact]
    public async Task GetById_sets_IsRegKeluar_from_registrasi_status_port_and_exempts_WalkInOTC()
    {
        var date = new DateTime(2026, 10, 18, 9, 30, 0);
        var registeredModel = CreateSampleModel("DU2730031A", date, "REG301", "Budi");
        _repo.SaveChanges(registeredModel);

        var walkInModel = PenjualanModel.CreateWalkIn(
            "Pembeli OTC", "Alamat", "APT01", "USR01", date,
            new[]
            {
                PenjualanItemModel.Create(1, "DU2730032A001", "BRG01", "Paracetamol", "TAB", "Tablet", 2, 1000m, isBeliBebas: true)
            });
        _repo.SaveChanges(walkInModel);

        var sutKeluar = new PenjualanGetByIdHandler(
            _repo,
            new AllowTataRekeningInvoicePermissionPort(),
            new DenyRegistrasiStatusPort());
        var resRegisteredKeluar = await sutKeluar.Handle(new PenjualanGetByIdQry("DU2730031A"), default);
        resRegisteredKeluar!.IsRegKeluar.Should().BeTrue();

        var resWalkIn = await sutKeluar.Handle(new PenjualanGetByIdQry(walkInModel.PenjualanId), default);
        resWalkIn!.IsRegKeluar.Should().BeFalse();

        var sutAktif = new PenjualanGetByIdHandler(
            _repo,
            new AllowTataRekeningInvoicePermissionPort(),
            new AllowRegistrasiStatusPort());
        var resRegisteredAktif = await sutAktif.Handle(new PenjualanGetByIdQry("DU2730031A"), default);
        resRegisteredAktif!.IsRegKeluar.Should().BeFalse();
    }
}
