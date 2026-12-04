IF COL_LENGTH('BILRG_RedirectRajal', 'BookingId') IS NULL
BEGIN
    ALTER TABLE BILRG_RedirectRajal
        ADD BookingId VARCHAR(12) NOT NULL CONSTRAINT DF_BILRG_RedirectRajal_BookingId DEFAULT('');
END
GO
