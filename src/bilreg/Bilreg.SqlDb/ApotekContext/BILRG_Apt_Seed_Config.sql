-- Official seed script for Apotek Configuration (LAYANAN_APOTEK).
-- Idempotent.

SET NOCOUNT ON;

IF NOT EXISTS (
    SELECT 1
    FROM BILRG_AptConfig
    WHERE ConfigKey = 'LAYANAN_APOTEK'
      AND ConfigValue = 'LYAPT'
)
BEGIN
    INSERT INTO BILRG_AptConfig (
        ConfigKey, ConfigValue,
        CrtUser, CrtDate, UpdUser, UpdDate
    )
    VALUES (
        'LAYANAN_APOTEK', 'LYAPT',
        'SYSTEM', GETDATE(), '', '3000-01-01'
    );
END;
GO
