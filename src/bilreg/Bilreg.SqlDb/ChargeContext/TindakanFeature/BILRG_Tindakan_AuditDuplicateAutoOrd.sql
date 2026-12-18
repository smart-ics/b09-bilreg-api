-- Read-only audit script to detect duplicate active AUTO-ORD transactions in BILRG_Tindakan.
-- Safe to run on production: performs SELECT only and does not modify any table or data.
-- Active row definition: VodDate = '3000-01-01'.

WITH DuplicateAutoOrd AS
(
    SELECT
        RegId,
        LTRIM(RTRIM(OrderTdkId)) AS OrderTdkId,
        COUNT(*) AS ActiveRowCount
    FROM
        dbo.BILRG_Tindakan WITH (NOLOCK)
    WHERE
        CrtUser = 'AUTO-ORD'
        AND VodDate = '3000-01-01'
        AND LTRIM(RTRIM(ISNULL(OrderTdkId, ''))) <> ''
    GROUP BY
        RegId,
        LTRIM(RTRIM(OrderTdkId))
    HAVING
        COUNT(*) > 1
)
SELECT
    d.RegId,
    d.OrderTdkId,
    d.ActiveRowCount,
    t.TindakanId,
    t.CrtDate,
    t.LayananId,
    t.TarifId,
    t.TarifName,
    t.Total,
    t.CrtUser
FROM
    DuplicateAutoOrd d
    INNER JOIN dbo.BILRG_Tindakan t WITH (NOLOCK)
        ON t.RegId = d.RegId
        AND LTRIM(RTRIM(t.OrderTdkId)) = d.OrderTdkId
        AND t.CrtUser = 'AUTO-ORD'
        AND t.VodDate = '3000-01-01'
ORDER BY
    d.RegId,
    d.OrderTdkId,
    t.CrtDate,
    t.TindakanId;
