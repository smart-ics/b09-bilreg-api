IF COL_LENGTH('BILRG_LabResultItem', 'IsValueFilled') IS NULL
BEGIN
    ALTER TABLE BILRG_LabResultItem
        ADD IsValueFilled BIT NOT NULL
            CONSTRAINT DF_BILRG_LabResultItem_IsValueFilled DEFAULT(1);
END
GO
