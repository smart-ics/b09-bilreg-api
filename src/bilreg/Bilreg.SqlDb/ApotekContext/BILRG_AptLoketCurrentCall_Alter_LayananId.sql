SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;

IF OBJECT_ID('BILRG_AptLoketCurrentCall', 'U') IS NOT NULL
BEGIN
    IF EXISTS (
        SELECT 1
        FROM sys.indexes
        WHERE object_id = OBJECT_ID('BILRG_AptLoketCurrentCall')
          AND name = 'IX_BILRG_AptLoketCurrentCall_Depo_Type'
    )
    BEGIN
        DROP INDEX IX_BILRG_AptLoketCurrentCall_Depo_Type ON BILRG_AptLoketCurrentCall;
    END;

    IF OBJECT_ID('DF_BILRG_AptLoketCurrentCall_DepoFarmasiId', 'D') IS NOT NULL
    BEGIN
        ALTER TABLE BILRG_AptLoketCurrentCall
            DROP CONSTRAINT DF_BILRG_AptLoketCurrentCall_DepoFarmasiId;
    END;

    IF COL_LENGTH('BILRG_AptLoketCurrentCall', 'DepoFarmasiId') IS NOT NULL
       AND COL_LENGTH('BILRG_AptLoketCurrentCall', 'LayananId') IS NULL
    BEGIN
        EXEC sp_executesql N'
            UPDATE BILRG_AptLoketCurrentCall
            SET DepoFarmasiId = ''''
            WHERE LEN(DepoFarmasiId) > 5 OR DepoFarmasiId LIKE ''DEPO-%'';
        ';

        EXEC sp_rename 'BILRG_AptLoketCurrentCall.DepoFarmasiId', 'LayananId', 'COLUMN';
    END;

    IF COL_LENGTH('BILRG_AptLoketCurrentCall', 'LayananId') IS NOT NULL
    BEGIN
        IF OBJECT_ID('DF_BILRG_AptLoketCurrentCall_LayananId', 'D') IS NOT NULL
        BEGIN
            ALTER TABLE BILRG_AptLoketCurrentCall
                DROP CONSTRAINT DF_BILRG_AptLoketCurrentCall_LayananId;
        END;

        EXEC sp_executesql N'
            UPDATE BILRG_AptLoketCurrentCall
            SET LayananId = ''''
            WHERE LEN(LayananId) > 5 OR LayananId LIKE ''DEPO-%'';

            ALTER TABLE BILRG_AptLoketCurrentCall
                ALTER COLUMN LayananId VARCHAR(5) NOT NULL;
        ';

        ALTER TABLE BILRG_AptLoketCurrentCall
            ADD CONSTRAINT DF_BILRG_AptLoketCurrentCall_LayananId DEFAULT('') FOR LayananId;
    END;

    IF NOT EXISTS (
        SELECT 1
        FROM sys.indexes
        WHERE object_id = OBJECT_ID('BILRG_AptLoketCurrentCall')
          AND name = 'IX_BILRG_AptLoketCurrentCall_Layanan_Type'
    )
    BEGIN
        CREATE INDEX IX_BILRG_AptLoketCurrentCall_Layanan_Type ON BILRG_AptLoketCurrentCall(LayananId, LoketType);
    END;
END;
GO
