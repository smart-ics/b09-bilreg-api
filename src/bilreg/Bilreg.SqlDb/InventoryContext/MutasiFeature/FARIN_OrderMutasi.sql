CREATE TABLE FARIN_OrderMutasi
(
    OrderMutasiId VARCHAR(26) NOT NULL CONSTRAINT DF_FARIN_OrderMutasi_OrderMutasiId DEFAULT(''),
    OrderMutasiDate DATETIME NOT NULL CONSTRAINT DF_FARIN_OrderMutasi_OrderMutasiDate DEFAULT('3000-01-01'),
    State INT NOT NULL CONSTRAINT DF_FARIN_OrderMutasi_State DEFAULT(0),
    Priority INT NOT NULL CONSTRAINT DF_FARIN_OrderMutasi_Priority DEFAULT(0),

    LayananOrderId VARCHAR(5) NOT NULL CONSTRAINT DF_FARIN_OrderMutasi_LayananOrderId DEFAULT(''),
    LayananOrderName VARCHAR(50) NOT NULL CONSTRAINT DF_FARIN_OrderMutasi_LayananOrderName DEFAULT(''),
    LayananTujuanId VARCHAR(5) NOT NULL CONSTRAINT DF_FARIN_OrderMutasi_LayananTujuanId DEFAULT(''),
    LayananTujuanName VARCHAR(50) NOT NULL CONSTRAINT DF_FARIN_OrderMutasi_LayananTujuanName DEFAULT(''),

    ApprovalUserId VARCHAR(50) NOT NULL CONSTRAINT DF_FARIN_OrderMutasi_ApprovalUserId DEFAULT(''),
    ApprovalDate DATETIME NOT NULL CONSTRAINT DF_FARIN_OrderMutasi_ApprovalDate DEFAULT('3000-01-01'),
    RejectionUserId VARCHAR(50) NOT NULL CONSTRAINT DF_FARIN_OrderMutasi_RejectionUserId DEFAULT(''),
    RejectionDate DATETIME NOT NULL CONSTRAINT DF_FARIN_OrderMutasi_RejectionDate DEFAULT('3000-01-01'),
    OrderNote VARCHAR(200) NOT NULL CONSTRAINT DF_FARIN_OrderMutasi_OrderNote DEFAULT(''),
    DecisionReason VARCHAR(200) NOT NULL CONSTRAINT DF_FARIN_OrderMutasi_DecisionReason DEFAULT(''),

    CrtUser VARCHAR(50) NOT NULL CONSTRAINT DF_FARIN_OrderMutasi_CrtUser DEFAULT(''),
    CrtDate DATETIME NOT NULL CONSTRAINT DF_FARIN_OrderMutasi_CrtDate DEFAULT('3000-01-01'),
    UpdUser VARCHAR(50) NOT NULL CONSTRAINT DF_FARIN_OrderMutasi_UpdUser DEFAULT(''),
    UpdDate DATETIME NOT NULL CONSTRAINT DF_FARIN_OrderMutasi_UpdDate DEFAULT('3000-01-01'),
    VodUser VARCHAR(50) NOT NULL CONSTRAINT DF_FARIN_OrderMutasi_VodUser DEFAULT(''),
    VodDate DATETIME NOT NULL CONSTRAINT DF_FARIN_OrderMutasi_VodDate DEFAULT('3000-01-01'),

    CONSTRAINT PK_FARIN_OrderMutasi PRIMARY KEY CLUSTERED(OrderMutasiId)
)
GO

CREATE INDEX IX_FARIN_OrderMutasi_OrderMutasiDate
    ON FARIN_OrderMutasi (OrderMutasiDate, OrderMutasiId)
    WITH (FILLFACTOR = 95)
GO

CREATE INDEX IX_FARIN_OrderMutasi_LayananOrder
    ON FARIN_OrderMutasi (LayananOrderId, OrderMutasiDate)
    WITH (FILLFACTOR = 95)
GO

CREATE INDEX IX_FARIN_OrderMutasi_LayananTujuan
    ON FARIN_OrderMutasi (LayananTujuanId, State, OrderMutasiDate)
    WITH (FILLFACTOR = 95)
GO

CREATE INDEX IX_FARIN_OrderMutasi_State_LayananOrder
    ON FARIN_OrderMutasi (State, LayananOrderId)
    WITH (FILLFACTOR = 95)
GO
