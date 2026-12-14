using FluentAssertions;

namespace Bilreg.Test.BedUsageContext.KamarOperasiFeature;

public sealed class KmoPersistenceMigrationTest
{
    [Fact]
    public void P1S02_script_is_idempotent_and_contains_required_schema_contract()
    {
        var root = FindRepositoryRoot();
        var path = Path.Combine(root, "src", "bilreg", "Bilreg.SqlDb", "BedUsageContext", "KamarOperasiFeature", "BILRG_KMO_OperativeProcedure_P1S02.sql");
        File.Exists(path).Should().BeTrue();
        var sql = File.ReadAllText(path);

        sql.Should().Contain("IF OBJECT_ID('BILRG_OperativeProcedureMaterial', 'U') IS NULL");
        sql.Should().Contain("IF OBJECT_ID('BILRG_OperativeProcedureMaterialLine', 'U') IS NULL");
        sql.Should().Contain("IF OBJECT_ID('BILRG_OperativeProcedureAudit', 'U') IS NULL");
        sql.Should().Contain("IF OBJECT_ID('BILRG_KMO_Config', 'U') IS NULL");
        sql.Should().Contain("ConfigKey VARCHAR(64)");
        sql.Should().Contain("ConfigValue VARCHAR(255)");
        sql.Should().Contain("DEFAULT('NO_MATERIAL')");
        sql.Should().Contain("UX_BILRG_OperativeProcedureAudit_Idempotency");
        sql.Should().Contain("UQ_BILRG_OperativeProcedureMaterial_OrderOp");
        sql.Should().Contain("IF NOT EXISTS (SELECT 1 FROM BILRG_KMO_Config");
    }

    private static string FindRepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "bilreg", "Bilreg.SqlDb")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}
