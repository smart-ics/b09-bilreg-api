-- BILRG_Shift.dataseed.sql
-- Seeding data master shift global rumah sakit

IF NOT EXISTS (SELECT 1 FROM BILRG_Shift WHERE KodeShift = '1')
BEGIN
    INSERT INTO BILRG_Shift (KodeShift, NamaShift, JamMulai, JamSelesai, Urutan, IsAktif, Keterangan)
    VALUES ('1', 'Shift 1 - Pagi', '07:00', '14:00', 1, 1, 'Shift Pagi (07:00 - 14:00)');
END
GO

IF NOT EXISTS (SELECT 1 FROM BILRG_Shift WHERE KodeShift = '2')
BEGIN
    INSERT INTO BILRG_Shift (KodeShift, NamaShift, JamMulai, JamSelesai, Urutan, IsAktif, Keterangan)
    VALUES ('2', 'Shift 2 - Siang', '14:00', '21:00', 2, 1, 'Shift Siang (14:00 - 21:00)');
END
GO

IF NOT EXISTS (SELECT 1 FROM BILRG_Shift WHERE KodeShift = '3')
BEGIN
    INSERT INTO BILRG_Shift (KodeShift, NamaShift, JamMulai, JamSelesai, Urutan, IsAktif, Keterangan)
    VALUES ('3', 'Shift 3 - Malam', '21:00', '07:00', 3, 1, 'Shift Malam (21:00 - 07:00)');
END
GO
