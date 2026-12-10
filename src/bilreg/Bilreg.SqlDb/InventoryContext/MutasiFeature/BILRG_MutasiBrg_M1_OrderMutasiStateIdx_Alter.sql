-- Migration: BILRG_MutasiBrg_M1_OrderMutasiStateIdx_Alter.sql
-- Add IX_BILRG_MutasiBrg_OrderMutasi_State for active draft lookup by OrderMutasiId

IF OBJECT_ID('BILRG_MutasiBrg', 'U') IS NOT NULL
   AND NOT EXISTS (
       SELECT 1 FROM sys.indexes
       WHERE name = 'IX_BILRG_MutasiBrg_OrderMutasi_State'
         AND object_id = OBJECT_ID('BILRG_MutasiBrg')
   )
BEGIN
    CREATE NONCLUSTERED INDEX IX_BILRG_MutasiBrg_OrderMutasi_State
        ON BILRG_MutasiBrg (OrderMutasiId, State)
        INCLUDE (MutasiBrgId, MutasiBrgDate, CrtDate);
END
GO
