IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_BILRG_AptQueueEntry_QueueLabel' AND object_id = OBJECT_ID('BILRG_AptQueueEntry'))
BEGIN
    CREATE NONCLUSTERED INDEX IX_BILRG_AptQueueEntry_QueueLabel
        ON BILRG_AptQueueEntry(QueueLabel, TakenAt DESC)
        INCLUDE (RegId)
        WHERE RegId <> '';
END
GO
