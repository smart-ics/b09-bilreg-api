IF OBJECT_ID(N'dbo.BILRG_GudangFarConfig', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.BILRG_GudangFarConfig (
        ConfigKey VARCHAR(50) NOT NULL CONSTRAINT DF_BILRG_GudangFarConfig_ConfigKey DEFAULT(''),
        ConfigValue VARCHAR(100) NOT NULL CONSTRAINT DF_BILRG_GudangFarConfig_ConfigValue DEFAULT(''),
        CrtUser VARCHAR(50) NOT NULL CONSTRAINT DF_BILRG_GudangFarConfig_CrtUser DEFAULT(''),
        CrtDate DATETIME NOT NULL CONSTRAINT DF_BILRG_GudangFarConfig_CrtDate DEFAULT('3000-01-01'),
        UpdUser VARCHAR(50) NOT NULL CONSTRAINT DF_BILRG_GudangFarConfig_UpdUser DEFAULT(''),
        UpdDate DATETIME NOT NULL CONSTRAINT DF_BILRG_GudangFarConfig_UpdDate DEFAULT('3000-01-01'),
        CONSTRAINT PK_BILRG_GudangFarConfig PRIMARY KEY CLUSTERED (ConfigKey, ConfigValue)
    );
END
GO
