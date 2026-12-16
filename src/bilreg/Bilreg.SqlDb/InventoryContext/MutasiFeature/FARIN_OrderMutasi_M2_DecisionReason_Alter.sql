-- Migration: FARIN_OrderMutasi_M2_DecisionReason_Alter.sql
-- Separate DecisionReason from OrderNote and add IX_FARIN_OrderMutasi_LayananTujuan

IF OBJECT_ID('FARIN_OrderMutasi', 'U') IS NOT NULL
BEGIN
    IF COL_LENGTH('FARIN_OrderMutasi', 'DecisionReason') IS NULL
    BEGIN
        ALTER TABLE FARIN_OrderMutasi
            ADD DecisionReason VARCHAR(200) NOT NULL
                CONSTRAINT DF_FARIN_OrderMutasi_DecisionReason DEFAULT('');
    END
END
GO

IF OBJECT_ID('FARIN_OrderMutasi', 'U') IS NOT NULL
   AND NOT EXISTS (
       SELECT 1 FROM sys.indexes
       WHERE name = 'IX_FARIN_OrderMutasi_LayananTujuan'
         AND object_id = OBJECT_ID('FARIN_OrderMutasi')
   )
BEGIN
    CREATE INDEX IX_FARIN_OrderMutasi_LayananTujuan
        ON FARIN_OrderMutasi (LayananTujuanId, State, OrderMutasiDate)
        WITH (FILLFACTOR = 95);
END
GO
