CREATE TABLE BILRG_RadExpertiseTemplate (
    TemplateId VARCHAR(20) NOT NULL CONSTRAINT DF_BILRG_RadExpertiseTemplate_TemplateId DEFAULT(''),
    TemplateName VARCHAR(100) NOT NULL CONSTRAINT DF_BILRG_RadExpertiseTemplate_TemplateName DEFAULT(''),
    Modality VARCHAR(20) NOT NULL CONSTRAINT DF_BILRG_RadExpertiseTemplate_Modality DEFAULT(''),
    TarifId VARCHAR(12) NOT NULL CONSTRAINT DF_BILRG_RadExpertiseTemplate_TarifId DEFAULT(''),
    TarifName VARCHAR(100) NOT NULL CONSTRAINT DF_BILRG_RadExpertiseTemplate_TarifName DEFAULT(''),
    FindingsTemplate NVARCHAR(MAX) NOT NULL CONSTRAINT DF_BILRG_RadExpertiseTemplate_FindingsTemplate DEFAULT(''),
    ImpressionTemplate NVARCHAR(MAX) NOT NULL CONSTRAINT DF_BILRG_RadExpertiseTemplate_ImpressionTemplate DEFAULT(''),
    RecommendationTemplate NVARCHAR(MAX) NOT NULL CONSTRAINT DF_BILRG_RadExpertiseTemplate_RecommendationTemplate DEFAULT(''),
    IsActive BIT NOT NULL CONSTRAINT DF_BILRG_RadExpertiseTemplate_IsActive DEFAULT(1),

    CrtUser VARCHAR(50) NOT NULL CONSTRAINT DF_BILRG_RadExpertiseTemplate_CrtUser DEFAULT(''),
    CrtDate DATETIME NOT NULL CONSTRAINT DF_BILRG_RadExpertiseTemplate_CrtDate DEFAULT('3000-01-01'),
    UpdUser VARCHAR(50) NOT NULL CONSTRAINT DF_BILRG_RadExpertiseTemplate_UpdUser DEFAULT(''),
    UpdDate DATETIME NOT NULL CONSTRAINT DF_BILRG_RadExpertiseTemplate_UpdDate DEFAULT('3000-01-01'),

    CONSTRAINT PK_BILRG_RadExpertiseTemplate PRIMARY KEY CLUSTERED (TemplateId)
);
GO

CREATE NONCLUSTERED INDEX IX_BILRG_RadExpertiseTemplate_Modality_Tarif
    ON BILRG_RadExpertiseTemplate(Modality, TarifId, IsActive);
GO
