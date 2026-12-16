CREATE TABLE [dbo].[BILRG_ReturBeli] (
    [ReturBeliId]       VARCHAR(10)     NOT NULL,
    [ReturBeliDate]     DATETIME        NOT NULL CONSTRAINT [DF_BILRG_ReturBeli_ReturBeliDate] DEFAULT ('3000-01-01'),
    [SupplierId]        VARCHAR(10)     NOT NULL CONSTRAINT [DF_BILRG_ReturBeli_SupplierId] DEFAULT (''),
    [GudangId]          VARCHAR(5)      NOT NULL CONSTRAINT [DF_BILRG_ReturBeli_GudangId] DEFAULT (''),
    [DoReffId]          VARCHAR(10)     NOT NULL CONSTRAINT [DF_BILRG_ReturBeli_DoReffId] DEFAULT (''),
    [AlasanRetur]       VARCHAR(500)    NOT NULL CONSTRAINT [DF_BILRG_ReturBeli_AlasanRetur] DEFAULT (''),
    [Kompensasi]        VARCHAR(30)     NOT NULL CONSTRAINT [DF_BILRG_ReturBeli_Kompensasi] DEFAULT (''),
    [Status]            VARCHAR(20)     NOT NULL CONSTRAINT [DF_BILRG_ReturBeli_Status] DEFAULT ('Draft'),
    [SubTotal]          DECIMAL(18, 2)  NOT NULL CONSTRAINT [DF_BILRG_ReturBeli_SubTotal] DEFAULT (0),
    [TaxTotal]          DECIMAL(18, 2)  NOT NULL CONSTRAINT [DF_BILRG_ReturBeli_TaxTotal] DEFAULT (0),
    [Pembulatan]        DECIMAL(18, 2)  NOT NULL CONSTRAINT [DF_BILRG_ReturBeli_Pembulatan] DEFAULT (0),
    [GrandTotal]        DECIMAL(18, 2)  NOT NULL CONSTRAINT [DF_BILRG_ReturBeli_GrandTotal] DEFAULT (0),
    [CreatedBy]         VARCHAR(50)     NOT NULL CONSTRAINT [DF_BILRG_ReturBeli_CreatedBy] DEFAULT (''),
    [CreatedAt]         DATETIME        NOT NULL CONSTRAINT [DF_BILRG_ReturBeli_CreatedAt] DEFAULT ('3000-01-01'),
    [ModifiedBy]        VARCHAR(50)     NOT NULL CONSTRAINT [DF_BILRG_ReturBeli_ModifiedBy] DEFAULT (''),
    [ModifiedAt]        DATETIME        NOT NULL CONSTRAINT [DF_BILRG_ReturBeli_ModifiedAt] DEFAULT ('3000-01-01'),
    [ConfirmedBy]       VARCHAR(50)     NOT NULL CONSTRAINT [DF_BILRG_ReturBeli_ConfirmedBy] DEFAULT (''),
    [ConfirmedAt]       DATETIME        NULL,
    [VoidedBy]          VARCHAR(50)     NOT NULL CONSTRAINT [DF_BILRG_ReturBeli_VoidedBy] DEFAULT (''),
    [VoidedAt]          DATETIME        NULL,
    [VoidReason]        VARCHAR(500)    NOT NULL CONSTRAINT [DF_BILRG_ReturBeli_VoidReason] DEFAULT (''),

    CONSTRAINT [PK_BILRG_ReturBeli] PRIMARY KEY CLUSTERED ([ReturBeliId] ASC)
);
GO

CREATE NONCLUSTERED INDEX [IX_BILRG_ReturBeli_ReturBeliDate]
    ON [dbo].[BILRG_ReturBeli] ([ReturBeliDate] ASC);
GO

CREATE NONCLUSTERED INDEX [IX_BILRG_ReturBeli_SupplierId]
    ON [dbo].[BILRG_ReturBeli] ([SupplierId] ASC);
GO

CREATE NONCLUSTERED INDEX [IX_BILRG_ReturBeli_GudangId]
    ON [dbo].[BILRG_ReturBeli] ([GudangId] ASC);
GO
