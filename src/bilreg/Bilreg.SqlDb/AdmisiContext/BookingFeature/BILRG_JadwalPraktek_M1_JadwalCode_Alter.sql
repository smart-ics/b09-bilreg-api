IF COL_LENGTH('BILRG_JadwalPraktek', 'JadwalCode') IS NULL
BEGIN
    ALTER TABLE BILRG_JadwalPraktek
        ADD JadwalCode VARCHAR(20) NOT NULL
            CONSTRAINT DF_BILRG_JadwalPraktek_JadwalCode DEFAULT ('');
END
GO
