-- Migration: FARIN_OrderMutasi_M3_StateLayananOrderIdx_Alter.sql
-- Add IX_FARIN_OrderMutasi_State_LayananOrder for RequestStok in-flight aggregation and close blocker checks

IF OBJECT_ID('FARIN_OrderMutasi', 'U') IS NOT NULL
   AND NOT EXISTS (
       SELECT 1 FROM sys.indexes
       WHERE name = 'IX_FARIN_OrderMutasi_State_LayananOrder'
         AND object_id = OBJECT_ID('FARIN_OrderMutasi')
   )
BEGIN
    CREATE INDEX IX_FARIN_OrderMutasi_State_LayananOrder
        ON FARIN_OrderMutasi (State, LayananOrderId)
        WITH (FILLFACTOR = 95);
END
GO
