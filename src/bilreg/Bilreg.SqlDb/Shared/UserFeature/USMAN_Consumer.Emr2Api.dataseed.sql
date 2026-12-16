-- USMAN_Consumer.Emr2Api.dataseed.sql
-- Registrasi consumer Emr2Api untuk autentikasi lintas layanan a005_emr2backend -> b09-bilreg-api
-- Ganti '<CHANGE_ME_SECRET_KEY>' dengan secret key yang sama pada BilregSecretKey di Emr2.Api/Web.config

IF NOT EXISTS (SELECT 1 FROM USMAN_Consumer WHERE ConsId = 'Emr2Api')
BEGIN
    INSERT INTO USMAN_Consumer (ConsId, SecretKey)
    VALUES (
        'Emr2Api',
        CONVERT(VARCHAR(64), HASHBYTES('SHA2_256', CAST('<CHANGE_ME_SECRET_KEY>' AS VARCHAR(128))), 2)
    );
END
GO
