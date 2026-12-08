SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;

IF OBJECT_ID('BILRG_AdmQueueKiosk', 'U') IS NOT NULL
BEGIN
    IF OBJECT_ID('DF_BILRG_AdmQueueKiosk_DepoFarmasiId', 'D') IS NOT NULL
    BEGIN
        ALTER TABLE BILRG_AdmQueueKiosk
            DROP CONSTRAINT DF_BILRG_AdmQueueKiosk_DepoFarmasiId;
    END;

    IF COL_LENGTH('BILRG_AdmQueueKiosk', 'DepoFarmasiId') IS NOT NULL
       AND COL_LENGTH('BILRG_AdmQueueKiosk', 'LayananId') IS NULL
    BEGIN
        EXEC sp_executesql N'
            UPDATE BILRG_AdmQueueKiosk
            SET DepoFarmasiId = ''''
            WHERE LEN(DepoFarmasiId) > 5 OR DepoFarmasiId LIKE ''DEPO-%'';
        ';

        EXEC sp_rename 'BILRG_AdmQueueKiosk.DepoFarmasiId', 'LayananId', 'COLUMN';
    END;

    IF COL_LENGTH('BILRG_AdmQueueKiosk', 'LayananId') IS NULL
    BEGIN
        ALTER TABLE BILRG_AdmQueueKiosk
            ADD LayananId VARCHAR(5) NOT NULL
                CONSTRAINT DF_BILRG_AdmQueueKiosk_LayananId DEFAULT('');
    END
    ELSE
    BEGIN
        IF OBJECT_ID('DF_BILRG_AdmQueueKiosk_LayananId', 'D') IS NOT NULL
        BEGIN
            ALTER TABLE BILRG_AdmQueueKiosk
                DROP CONSTRAINT DF_BILRG_AdmQueueKiosk_LayananId;
        END;

        EXEC sp_executesql N'
            UPDATE BILRG_AdmQueueKiosk
            SET LayananId = ''''
            WHERE LEN(LayananId) > 5 OR LayananId LIKE ''DEPO-%'';

            ALTER TABLE BILRG_AdmQueueKiosk
                ALTER COLUMN LayananId VARCHAR(5) NOT NULL;
        ';

        ALTER TABLE BILRG_AdmQueueKiosk
            ADD CONSTRAINT DF_BILRG_AdmQueueKiosk_LayananId DEFAULT('') FOR LayananId;
    END;
END;
GO
