IF OBJECT_ID('BILRG_RequestStok', 'U') IS NULL
BEGIN
    CREATE TABLE BILRG_RequestStok
    (
        RequestStokId   VARCHAR(26)     NOT NULL CONSTRAINT DF_BILRG_RequestStok_RequestStokId DEFAULT(''),
        BrgId           VARCHAR(13)     NOT NULL CONSTRAINT DF_BILRG_RequestStok_BrgId DEFAULT(''),
        BrgName         VARCHAR(100)    NOT NULL CONSTRAINT DF_BILRG_RequestStok_BrgName DEFAULT(''),
        LayananId       VARCHAR(10)     NOT NULL CONSTRAINT DF_BILRG_RequestStok_LayananId DEFAULT(''),
        LayananName     VARCHAR(100)    NOT NULL CONSTRAINT DF_BILRG_RequestStok_LayananName DEFAULT(''),
        RequestQty      DECIMAL(18, 4)  NOT NULL CONSTRAINT DF_BILRG_RequestStok_RequestQty DEFAULT(0),
        ReceivedQty     DECIMAL(18, 4)  NOT NULL CONSTRAINT DF_BILRG_RequestStok_ReceivedQty DEFAULT(0),
        IsClosed        BIT             NOT NULL CONSTRAINT DF_BILRG_RequestStok_IsClosed DEFAULT(0),
        SatuanId        VARCHAR(10)     NOT NULL CONSTRAINT DF_BILRG_RequestStok_SatuanId DEFAULT(''),
        SatuanName      VARCHAR(50)     NOT NULL CONSTRAINT DF_BILRG_RequestStok_SatuanName DEFAULT(''),
        GroupRekDkId    VARCHAR(10)     NOT NULL CONSTRAINT DF_BILRG_RequestStok_GroupRekDkId DEFAULT(''),
        GroupRekDkName  VARCHAR(50)     NOT NULL CONSTRAINT DF_BILRG_RequestStok_GroupRekDkName DEFAULT(''),
        LastRequestDate DATETIME        NOT NULL CONSTRAINT DF_BILRG_RequestStok_LastRequestDate DEFAULT('3000-01-01'),
        CrtUser         VARCHAR(50)     NOT NULL CONSTRAINT DF_BILRG_RequestStok_CrtUser DEFAULT(''),
        CrtDate         DATETIME        NOT NULL CONSTRAINT DF_BILRG_RequestStok_CrtDate DEFAULT('3000-01-01'),
        UpdUser         VARCHAR(50)     NOT NULL CONSTRAINT DF_BILRG_RequestStok_UpdUser DEFAULT(''),
        UpdDate         DATETIME        NOT NULL CONSTRAINT DF_BILRG_RequestStok_UpdDate DEFAULT('3000-01-01'),
        VodUser         VARCHAR(50)     NOT NULL CONSTRAINT DF_BILRG_RequestStok_VodUser DEFAULT(''),
        VodDate         DATETIME        NOT NULL CONSTRAINT DF_BILRG_RequestStok_VodDate DEFAULT('3000-01-01'),
        Priority        INT             NOT NULL CONSTRAINT DF_BILRG_RequestStok_Priority DEFAULT(1),

        CONSTRAINT PK_BILRG_RequestStok PRIMARY KEY CLUSTERED (RequestStokId),
        CONSTRAINT UQ_BILRG_RequestStok_Layanan_Brg UNIQUE (LayananId, BrgId)
    );
END;
GO

IF COL_LENGTH('BILRG_RequestStok', 'Priority') IS NULL
BEGIN
    ALTER TABLE BILRG_RequestStok
        ADD Priority INT NOT NULL CONSTRAINT DF_BILRG_RequestStok_Priority DEFAULT(1);
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = 'IX_BILRG_RequestStok_IsClosed_Layanan'
      AND object_id = OBJECT_ID('BILRG_RequestStok')
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_BILRG_RequestStok_IsClosed_Layanan
        ON BILRG_RequestStok (IsClosed, LayananId)
        INCLUDE (BrgId, RequestQty, ReceivedQty);
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = 'IX_BILRG_RequestStok_IsClosed_LastRequestDate'
      AND object_id = OBJECT_ID('BILRG_RequestStok')
)
BEGIN
    CREATE NONCLUSTERED INDEX IX_BILRG_RequestStok_IsClosed_LastRequestDate
        ON BILRG_RequestStok (IsClosed, LastRequestDate);
END;
GO
