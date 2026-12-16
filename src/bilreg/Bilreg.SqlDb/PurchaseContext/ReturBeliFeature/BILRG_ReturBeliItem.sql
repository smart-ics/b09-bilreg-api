CREATE TABLE [dbo].[BILRG_ReturBeliItem] (
    [ReturBeliId]       VARCHAR(10)     NOT NULL,
    [NoUrut]            INT             NOT NULL,
    [BrgId]             VARCHAR(13)     NOT NULL CONSTRAINT [DF_BILRG_ReturBeliItem_BrgId] DEFAULT (''),
    [SatuanId]          VARCHAR(3)      NOT NULL CONSTRAINT [DF_BILRG_ReturBeliItem_SatuanId] DEFAULT (''),
    [Konversi]          INT             NOT NULL CONSTRAINT [DF_BILRG_ReturBeliItem_Konversi] DEFAULT (1),
    [Qty]               DECIMAL(18, 2)  NOT NULL CONSTRAINT [DF_BILRG_ReturBeliItem_Qty] DEFAULT (0),
    [QtyDasar]          DECIMAL(18, 2)  NOT NULL CONSTRAINT [DF_BILRG_ReturBeliItem_QtyDasar] DEFAULT (0),
    [NoBatch]           VARCHAR(15)     NOT NULL CONSTRAINT [DF_BILRG_ReturBeliItem_NoBatch] DEFAULT (''),
    [TglEd]             DATETIME        NOT NULL CONSTRAINT [DF_BILRG_ReturBeliItem_TglEd] DEFAULT ('3000-01-01'),
    [HargaRetur]        DECIMAL(18, 2)  NOT NULL CONSTRAINT [DF_BILRG_ReturBeliItem_HargaRetur] DEFAULT (0),
    [SubTotal]          DECIMAL(18, 2)  NOT NULL CONSTRAINT [DF_BILRG_ReturBeliItem_SubTotal] DEFAULT (0),
    [TaxPercentage]     DECIMAL(18, 2)  NOT NULL CONSTRAINT [DF_BILRG_ReturBeliItem_TaxPercentage] DEFAULT (0),
    [Tax]               DECIMAL(18, 2)  NOT NULL CONSTRAINT [DF_BILRG_ReturBeliItem_Tax] DEFAULT (0),
    [Total]             DECIMAL(18, 2)  NOT NULL CONSTRAINT [DF_BILRG_ReturBeliItem_Total] DEFAULT (0),

    CONSTRAINT [PK_BILRG_ReturBeliItem] PRIMARY KEY CLUSTERED ([ReturBeliId] ASC, [NoUrut] ASC),
    CONSTRAINT [FK_BILRG_ReturBeliItem_BILRG_ReturBeli] FOREIGN KEY ([ReturBeliId]) REFERENCES [dbo].[BILRG_ReturBeli] ([ReturBeliId]) ON DELETE CASCADE
);
GO

CREATE NONCLUSTERED INDEX [IX_BILRG_ReturBeliItem_BrgId]
    ON [dbo].[BILRG_ReturBeliItem] ([BrgId] ASC);
GO
