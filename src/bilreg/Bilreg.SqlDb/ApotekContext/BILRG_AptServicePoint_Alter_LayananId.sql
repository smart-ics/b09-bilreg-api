SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;

IF OBJECT_ID('BILRG_AptServicePoint', 'U') IS NOT NULL
BEGIN
    IF EXISTS (
        SELECT 1
        FROM sys.indexes
        WHERE object_id = OBJECT_ID('BILRG_AptServicePoint')
          AND name = 'IX_BILRG_AptServicePoint_Depo'
    )
    BEGIN
        DROP INDEX IX_BILRG_AptServicePoint_Depo ON BILRG_AptServicePoint;
    END;

    IF OBJECT_ID('DF_BILRG_AptServicePoint_DepoFarmasiId', 'D') IS NOT NULL
    BEGIN
        ALTER TABLE BILRG_AptServicePoint
            DROP CONSTRAINT DF_BILRG_AptServicePoint_DepoFarmasiId;
    END;

    IF COL_LENGTH('BILRG_AptServicePoint', 'DepoFarmasiId') IS NOT NULL
       AND COL_LENGTH('BILRG_AptServicePoint', 'LayananId') IS NULL
    BEGIN
        EXEC sp_executesql N'
            UPDATE BILRG_AptServicePoint
            SET DepoFarmasiId = ''''
            WHERE LEN(DepoFarmasiId) > 5 OR DepoFarmasiId LIKE ''DEPO-%'';
        ';

        EXEC sp_rename 'BILRG_AptServicePoint.DepoFarmasiId', 'LayananId', 'COLUMN';
    END;

    IF COL_LENGTH('BILRG_AptServicePoint', 'LayananId') IS NOT NULL
    BEGIN
        IF OBJECT_ID('DF_BILRG_AptServicePoint_LayananId', 'D') IS NOT NULL
        BEGIN
            ALTER TABLE BILRG_AptServicePoint
                DROP CONSTRAINT DF_BILRG_AptServicePoint_LayananId;
        END;

        EXEC sp_executesql N'
            UPDATE BILRG_AptServicePoint
            SET LayananId = ''''
            WHERE LEN(LayananId) > 5 OR LayananId LIKE ''DEPO-%'';

            ALTER TABLE BILRG_AptServicePoint
                ALTER COLUMN LayananId VARCHAR(5) NOT NULL;
        ';

        ALTER TABLE BILRG_AptServicePoint
            ADD CONSTRAINT DF_BILRG_AptServicePoint_LayananId DEFAULT('') FOR LayananId;
    END;

    IF NOT EXISTS (
        SELECT 1
        FROM sys.indexes
        WHERE object_id = OBJECT_ID('BILRG_AptServicePoint')
          AND name = 'IX_BILRG_AptServicePoint_Layanan'
    )
    BEGIN
        CREATE INDEX IX_BILRG_AptServicePoint_Layanan ON BILRG_AptServicePoint(LayananId, Active);
    END;
END;
GO
