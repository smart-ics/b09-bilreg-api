using System.Data.SqlClient;
using System.Xml.Linq;
using Dapper;
using FluentAssertions;
using Xunit;

namespace Bilreg.Test.BedUsageContext.KamarOperasiFeature;

public sealed class KmoPersistenceMigrationScriptTest
{
    [Fact]
    public void MigrationScript_ShouldBeIdempotentAndDeclareRequiredPersistenceContracts()
    {
        var root = FindRepositoryRoot();
        var path = Path.Combine(root, "src", "bilreg", "Bilreg.SqlDb", "BedUsageContext", "KamarOperasiFeature", "BILRG_KMO_OperativeProcedure_P1S02.sql");
        File.Exists(path).Should().BeTrue();
        var sql = File.ReadAllText(path);

        sql.Should().Contain("SET ANSI_NULLS ON;");
        sql.Should().Contain("SET QUOTED_IDENTIFIER ON;");

        // OpCase column extensions and safe defaults
        sql.Should().Contain("IF COL_LENGTH('BILRG_OpCase', 'StatusMaterialUsage') IS NULL");
        sql.Should().Contain("DEFAULT('NO_MATERIAL')");
        sql.Should().Contain("IF COL_LENGTH('BILRG_OpCase', 'StatusBilling') IS NULL");
        sql.Should().Contain("DEFAULT('PENDING')");
        sql.Should().Contain("IF COL_LENGTH('BILRG_OpCase', 'StatusEmr') IS NULL");
        sql.Should().Contain("DEFAULT('NOT_STARTED')");
        sql.Should().Contain("IF COL_LENGTH('BILRG_OpCase', 'WhoChecklistJson') IS NULL");
        sql.Should().Contain("IF COL_LENGTH('BILRG_OpCase', 'ActualTeamJson') IS NULL");
        sql.Should().Contain("IF COL_LENGTH('BILRG_OpCase', 'RoomInDate') IS NULL");
        sql.Should().Contain("IF COL_LENGTH('BILRG_OpCase', 'RoomOutDate') IS NULL");
        sql.Should().Contain("IF COL_LENGTH('BILRG_OpCase', 'EarlyExitReason') IS NULL");
        sql.Should().Contain("IF COL_LENGTH('BILRG_OpCase', 'EmrReferenceId') IS NULL");

        // Required tables
        sql.Should().Contain("IF OBJECT_ID('BILRG_OperativeProcedureMaterial', 'U') IS NULL");
        sql.Should().Contain("IF OBJECT_ID('BILRG_OperativeProcedureMaterialLine', 'U') IS NULL");
        sql.Should().Contain("IF OBJECT_ID('BILRG_OperativeProcedureAudit', 'U') IS NULL");
        sql.Should().Contain("IF OBJECT_ID('BILRG_KMO_Config', 'U') IS NULL");

        // Required keys, FKs, indexes, and filtered idempotency index
        sql.Should().Contain("CONSTRAINT PK_BILRG_OperativeProcedureMaterial PRIMARY KEY");
        sql.Should().Contain("CONSTRAINT UQ_BILRG_OperativeProcedureMaterial_OrderOp UNIQUE(OrderOpId)");
        sql.Should().Contain("CREATE INDEX IX_BILRG_OperativeProcedureMaterial_StatusDue ON BILRG_OperativeProcedureMaterial(MaterialStatus, PendingDueAt)");

        sql.Should().Contain("CONSTRAINT PK_BILRG_OperativeProcedureMaterialLine PRIMARY KEY");
        sql.Should().Contain("CONSTRAINT FK_BILRG_OperativeProcedureMaterialLine_Header FOREIGN KEY(MaterialId) REFERENCES BILRG_OperativeProcedureMaterial(MaterialId)");
        sql.Should().Contain("CREATE INDEX IX_BILRG_OperativeProcedureMaterialLine_Material ON BILRG_OperativeProcedureMaterialLine(MaterialId)");
        sql.Should().Contain("CREATE INDEX IX_BILRG_OperativeProcedureMaterialLine_Posting ON BILRG_OperativeProcedureMaterialLine(PostingReference)");

        sql.Should().Contain("CONSTRAINT PK_BILRG_OperativeProcedureAudit PRIMARY KEY");
        sql.Should().Contain("CREATE INDEX IX_BILRG_OperativeProcedureAudit_OrderOp ON BILRG_OperativeProcedureAudit(OrderOpId, OccurredAt)");
        sql.Should().Contain("CREATE UNIQUE INDEX UX_BILRG_OperativeProcedureAudit_Idempotency ON BILRG_OperativeProcedureAudit(IdempotencyKey) WHERE IdempotencyKey <> ''");

        sql.Should().Contain("ConfigKey VARCHAR(64)");
        sql.Should().Contain("ConfigValue VARCHAR(255)");
        sql.Should().Contain("CONSTRAINT PK_BILRG_KMO_Config PRIMARY KEY(ConfigKey)");
        sql.Should().Contain("KMO_FLOOR_STOCK_LAYANAN_ID");
        sql.Should().Contain("KMO_DEPO_FARMASI_LAYANAN_ID");
        sql.Should().Contain("KMO_PENDING_MATERIAL_SLA_HOURS");
        sql.Should().Contain("PostingReference");
        sql.Should().Contain("MaterialVersion");
        sql.Should().Contain("IF COL_LENGTH('BILRG_OperativeProcedureMaterial', 'CreatedAt') IS NULL");
        sql.Should().Contain("IF COL_LENGTH('BILRG_OperativeProcedureMaterial', 'UpdatedAt') IS NULL");
        sql.Should().Contain("IF COL_LENGTH('BILRG_OperativeProcedureMaterialLine', 'MaterialType') IS NULL");
        sql.Should().Contain("MaterialType VARCHAR(20)");
    }

    [Fact]
    public void MigrationScript_ShouldBeRegisteredInSqlProject()
    {
        var root = FindRepositoryRoot();
        var sqlProjPath = Path.Combine(root, "src", "bilreg", "Bilreg.SqlDb", "Bilreg.SqlDb.sqlproj");
        File.Exists(sqlProjPath).Should().BeTrue();

        var doc = XDocument.Load(sqlProjPath);
        var includes = doc.Descendants()
            .Where(e => e.Name.LocalName is "None" or "Build" or "Content")
            .Select(e => (string?)e.Attribute("Include"))
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .ToList();

        includes.Should().Contain(@"BedUsageContext\KamarOperasiFeature\BILRG_KMO_OperativeProcedure_P1S02.sql");
    }

    [Fact]
    public void MigrationScript_ShouldExecuteIdempotentlyTwiceOnLocalDb()
    {
        var root = FindRepositoryRoot();
        var opCaseSql = File.ReadAllText(Path.Combine(root, "src", "bilreg", "Bilreg.SqlDb", "BedUsageContext", "KamarOperasiFeature", "BILRG_OpCase.sql"));
        var migrationSql = File.ReadAllText(Path.Combine(root, "src", "bilreg", "Bilreg.SqlDb", "BedUsageContext", "KamarOperasiFeature", "BILRG_KMO_OperativeProcedure_P1S02.sql"));

        var dbName = $"KmoP1S02Test_{Guid.NewGuid():N}";
        const string masterConnStr = "Server=(localdb)\\MSSQLLocalDB;Database=master;Integrated Security=true;TrustServerCertificate=true;";
        var dbConnStr = $"Server=(localdb)\\MSSQLLocalDB;Database={dbName};Integrated Security=true;TrustServerCertificate=true;";

        using (var masterConn = new SqlConnection(masterConnStr))
        {
            masterConn.Execute($"CREATE DATABASE [{dbName}];");
        }

        try
        {
            using var dbConn = new SqlConnection(dbConnStr);
            dbConn.Execute(opCaseSql);
            // Execute migration twice to verify idempotency
            dbConn.Execute(migrationSql);
            dbConn.Execute(migrationSql);

            var indexes = dbConn.Query<(string Name, bool IsUnique, bool HasFilter, string? FilterDefinition)>(
                """
                SELECT name AS Name, is_unique AS IsUnique, has_filter AS HasFilter, filter_definition AS FilterDefinition
                FROM sys.indexes
                WHERE object_id IN (
                    OBJECT_ID('BILRG_OperativeProcedureMaterial'),
                    OBJECT_ID('BILRG_OperativeProcedureMaterialLine'),
                    OBJECT_ID('BILRG_OperativeProcedureAudit'),
                    OBJECT_ID('BILRG_KMO_Config')
                ) AND name IS NOT NULL
                """).ToList();

            indexes.Select(i => i.Name).Should().Contain([
                "PK_BILRG_OperativeProcedureMaterial",
                "UQ_BILRG_OperativeProcedureMaterial_OrderOp",
                "IX_BILRG_OperativeProcedureMaterial_StatusDue",
                "PK_BILRG_OperativeProcedureMaterialLine",
                "IX_BILRG_OperativeProcedureMaterialLine_Material",
                "IX_BILRG_OperativeProcedureMaterialLine_Posting",
                "PK_BILRG_OperativeProcedureAudit",
                "IX_BILRG_OperativeProcedureAudit_OrderOp",
                "UX_BILRG_OperativeProcedureAudit_Idempotency",
                "PK_BILRG_KMO_Config"
            ]);

            var idempotencyIdx = indexes.Single(i => i.Name == "UX_BILRG_OperativeProcedureAudit_Idempotency");
            idempotencyIdx.IsUnique.Should().BeTrue();
            idempotencyIdx.HasFilter.Should().BeTrue();
            idempotencyIdx.FilterDefinition.Should().Contain("IdempotencyKey");

            var configRows = dbConn.Query<(string ConfigKey, string ConfigValue)>(
                "SELECT ConfigKey, ConfigValue FROM BILRG_KMO_Config").ToList();
            configRows.Should().HaveCount(3);
            configRows.Should().Contain(x => x.ConfigKey == "KMO_PENDING_MATERIAL_SLA_HOURS" && x.ConfigValue == "24");

            // Verify required columns on BILRG_OperativeProcedureMaterial and BILRG_OperativeProcedureMaterialLine
            var materialColumns = dbConn.Query<string>(
                "SELECT name FROM sys.columns WHERE object_id = OBJECT_ID('BILRG_OperativeProcedureMaterial')").ToList();
            materialColumns.Should().Contain([
                "MaterialId", "OrderOpId", "RegId", "ProsedurId",
                "MaterialStatus", "MaterialVersion", "FinalizedAt", "FinalizedBy",
                "PendingDueAt", "OverrideReason", "CreatedAt", "UpdatedAt"
            ]);

            var lineColumns = dbConn.Query<string>(
                "SELECT name FROM sys.columns WHERE object_id = OBJECT_ID('BILRG_OperativeProcedureMaterialLine')").ToList();
            lineColumns.Should().Contain([
                "MaterialLineId", "MaterialId", "LineType", "MaterialType",
                "BrgId", "Quantity", "CostClassification", "SourceServiceId",
                "PhysicalNoBatch", "PhysicalTglEd", "StockBatchId", "TargetStockLayer",
                "PostingReference", "ReversalReference", "LineVersion", "IsPosted"
            ]);

            // Verify existing BILRG_OpCase row receives safe NO_MATERIAL defaults
            dbConn.Execute("INSERT INTO BILRG_OpCase (OrderOpId) VALUES ('ORD-DEFAULT-1');");
            var statusMaterial = dbConn.QuerySingle<string>("SELECT StatusMaterialUsage FROM BILRG_OpCase WHERE OrderOpId = 'ORD-DEFAULT-1';");
            statusMaterial.Should().Be("NO_MATERIAL");
        }
        finally
        {
            using var masterConn = new SqlConnection(masterConnStr);
            masterConn.Execute($"ALTER DATABASE [{dbName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{dbName}];");
        }
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "src", "bilreg", "Bilreg.SqlDb")))
            directory = directory.Parent;
        return directory?.FullName ?? throw new DirectoryNotFoundException("b09-bilreg-api repository root not found");
    }
}
