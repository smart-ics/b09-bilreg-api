using System.Data.SqlClient;
using Bilreg.Infrastructure.ChargeContext.TindakanFeature;
using Bilreg.Infrastructure.Shared.Helpers;
using Dapper;
using FluentAssertions;
using Nuna.Lib.TransactionHelper;

namespace Bilreg.Test.ChargeContext.TindakanFeature;

public class TindakanEmrLabelUpdaterTest
{
    private readonly TindakanDal _tindakanDal = new(ConnStringHelper.GetTestEnv());
    private readonly TindakanEmrLabelUpdater _sut = new(ConnStringHelper.GetTestEnv());

    public TindakanEmrLabelUpdaterTest()
    {
        EnsureTestColumns();
    }

    private static void EnsureTestColumns()
    {
        const string sql = """
            IF COL_LENGTH('BILRG_Tindakan', 'PakaiBedId') IS NULL
            BEGIN
                ALTER TABLE BILRG_Tindakan
                    ADD PakaiBedId VARCHAR(30) NOT NULL
                        CONSTRAINT DF_BILRG_Tindakan_PakaiBedId DEFAULT('');
            END
            IF COL_LENGTH('BILRG_Tindakan', 'EmrLabelId') IS NULL
            BEGIN
                ALTER TABLE BILRG_Tindakan
                    ADD EmrLabelId VARCHAR(30) NOT NULL
                        CONSTRAINT DF_BILRG_Tindakan_EmrLabelId DEFAULT('');
            END
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(ConnStringHelper.GetTestEnv().Value));
        conn.Execute(sql);
    }

    private static TindakanDto Faker(string tindakanId, DateTime vodDate, string vodUser = "")
        => new TindakanDto(
            TindakanId: tindakanId,
            TindakanDate: new DateTime(2026, 12, 9),
            OrderTdkId: "ORD001",
            RegId: "RG00902457",
            PasienId: "337502200000001",
            PasienName: "AKSADARU MAHAMERU, AN",
            LayananId: "_AWAL",
            LayananName: "PERIKSA AWAL",
            KelasId: "000",
            KelasName: "NON KELAS",
            TipeTarifId: "AK",
            TipeTarifName: "ASKES",
            TarifId: "A0401101",
            TarifName: "Abdomen 1 Posisi",
            Qty: 1,
            Total: 150000,
            CrtUser: "USR001",
            CrtDate: new DateTime(2026, 12, 9),
            UpdUser: "USR001",
            UpdDate: new DateTime(2026, 12, 9),
            VodUser: vodUser,
            VodDate: vodDate,
            PakaiBedId: "BED01",
            IsDiskonDokter: false,
            DiskonDokter: 0m
        );

    private static string ReadRawEmrLabelId(string tindakanId)
    {
        const string sql = """
            SELECT EmrLabelId
            FROM BILRG_Tindakan
            WHERE TindakanId = @TindakanId
            """;

        using var conn = new SqlConnection(ConnStringHelper.Get(ConnStringHelper.GetTestEnv().Value));
        return conn.QuerySingle<string>(sql, new { TindakanId = tindakanId });
    }

    [Fact]
    public void TryUpdateEmrLabelIdIfActive_WhenTindakanIsActive_ReturnsTrueAndUpdatesEmrLabelId()
    {
        using var trans = TransHelper.NewScope();
        const string tindakanId = "TDK_EMR_ACT_01";
        const string emrLabelId = "01JEMRLABEL000000000000001";

        _tindakanDal.Insert(Faker(tindakanId, new DateTime(3000, 1, 1)));

        var updated = _sut.TryUpdateEmrLabelIdIfActive(tindakanId, emrLabelId);

        updated.Should().BeTrue();
        _sut.GetEmrLabelId(tindakanId).Should().Be(emrLabelId);
        ReadRawEmrLabelId(tindakanId).Should().Be(emrLabelId);
    }

    [Fact]
    public void TryUpdateEmrLabelIdIfActive_WhenTindakanIsVoided_ReturnsFalseAndDoesNotUpdateEmrLabelId()
    {
        using var trans = TransHelper.NewScope();
        const string tindakanId = "TDK_EMR_VOD_01";
        const string emrLabelId = "01JEMRLABEL000000000000002";

        _tindakanDal.Insert(Faker(tindakanId, new DateTime(2026, 12, 9), vodUser: "USR001"));

        var updated = _sut.TryUpdateEmrLabelIdIfActive(tindakanId, emrLabelId);

        updated.Should().BeFalse();
        _sut.GetEmrLabelId(tindakanId).Should().BeNull();
        ReadRawEmrLabelId(tindakanId).Should().Be(string.Empty);
    }
}
