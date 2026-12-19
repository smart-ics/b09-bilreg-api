-- Idempotent migration script: EMREC_Template (ChartTypeID = 'TT6') -> BILRG_RadExpertiseTemplate
-- Maps single JSON expertise text into FindingsTemplate, UserrID into OwnerUserId,
-- and heuristically infers Modality from Deskripsi/TemplateData (CR default).

IF EXISTS (SELECT 1 FROM sys.tables WHERE name = 'EMREC_Template')
   AND EXISTS (SELECT 1 FROM sys.tables WHERE name = 'BILRG_RadExpertiseTemplate')
BEGIN
    INSERT INTO BILRG_RadExpertiseTemplate (
        TemplateId,
        TemplateName,
        Modality,
        TarifId,
        TarifName,
        FindingsTemplate,
        ImpressionTemplate,
        RecommendationTemplate,
        OwnerUserId,
        IsActive,
        CrtUser,
        CrtDate,
        UpdUser,
        UpdDate
    )
    SELECT
        LEFT(LTRIM(RTRIM(t.TemplateID)), 20) AS TemplateId,
        LEFT(LTRIM(RTRIM(t.Deskripsi)), 100) AS TemplateName,
        CASE
            WHEN UPPER(t.Deskripsi + ' ' + ISNULL(JSON_VALUE(t.TemplateData, '$.expertise'), '')) LIKE '%USG%' THEN 'US'
            WHEN UPPER(t.Deskripsi + ' ' + ISNULL(JSON_VALUE(t.TemplateData, '$.expertise'), '')) LIKE '%MRI%' THEN 'MR'
            WHEN UPPER(t.Deskripsi + ' ' + ISNULL(JSON_VALUE(t.TemplateData, '$.expertise'), '')) LIKE '%CT %'
              OR UPPER(t.Deskripsi + ' ' + ISNULL(JSON_VALUE(t.TemplateData, '$.expertise'), '')) LIKE '%CT-%'
              OR UPPER(t.Deskripsi + ' ' + ISNULL(JSON_VALUE(t.TemplateData, '$.expertise'), '')) LIKE '%CTSCAN%'
              OR UPPER(t.Deskripsi + ' ' + ISNULL(JSON_VALUE(t.TemplateData, '$.expertise'), '')) LIKE '%BASAL GANGLIA%' THEN 'CT'
            ELSE 'CR'
        END AS Modality,
        '' AS TarifId,
        '' AS TarifName,
        LTRIM(RTRIM(ISNULL(JSON_VALUE(t.TemplateData, '$.expertise'), ''))) AS FindingsTemplate,
        '' AS ImpressionTemplate,
        '' AS RecommendationTemplate,
        ISNULL(LTRIM(RTRIM(t.UserrID)), '') AS OwnerUserId,
        1 AS IsActive,
        ISNULL(NULLIF(LTRIM(RTRIM(t.UserrID)), ''), 'MIGRATION') AS CrtUser,
        ISNULL(t.TglJam, GETDATE()) AS CrtDate,
        '' AS UpdUser,
        '3000-01-01' AS UpdDate
    FROM EMREC_Template t
    WHERE t.ChartTypeID = 'TT6'
      AND ISJSON(t.TemplateData) = 1
      AND NOT EXISTS (
          SELECT 1
          FROM BILRG_RadExpertiseTemplate x
          WHERE x.TemplateId = LEFT(LTRIM(RTRIM(t.TemplateID)), 20)
      );
END
GO
