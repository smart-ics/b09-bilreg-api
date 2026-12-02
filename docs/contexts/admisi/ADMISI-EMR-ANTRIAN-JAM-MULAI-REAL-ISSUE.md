# ISSUE

## Metadata

ID: ISSUE-BILREG-EMR-ANTRIAN-JAM-MULAI-REAL-001
Type: CHANGE-REQUEST
Status: OPEN
Title: Penggunaan Jam Mulai Praktek Real (fs_jam_mulai_real) pada Pembentukan Payload EmrAntrianOutbound

## Source

Reported By: User
Reported Date: 2026-12-01

## Description

Pada proses registrasi Rawat Jalan (Walk-In maupun By Booking) di Bilreg (`b09-bilreg-api`), sistem membentuk payload antrian outbound EMR (`EmrAntrianOutbound`) untuk dikirim ke dashboard EMR. Saat ini, nilai jam jadwal praktek dokter (`JamJadwal`) pada payload tersebut menggunakan jam mulai formal (`fs_jam_mulai`) yang menjadi kunci jadwal pada proses registrasi/booking.

Pengguna meminta agar **khusus pada saat pembentukan `EmrAntrianOutbound` untuk disimpan ke tabel antrian outbound**, jam mulai praktek dokter (`JamJadwal`) mengambil nilai jam mulai real (`fs_jam_mulai_real`) dari master jadwal dokter (`ta_jadwal_dokter`) berdasarkan jam mulai kunci (`fs_jam_mulai`) yang digunakan saat registrasi. Proses dan data transaksi registrasi, booking, maupun antrian utama tidak berubah dan tetap menggunakan jam mulai kunci.

## Desired Outcome

1. Khusus saat membentuk data `EmrAntrianOutbound` untuk disimpan ke tabel `BILRG_EmrAntrianOutboundQueue`, nilai `JamJadwal` pada payload menggunakan `fs_jam_mulai_real` dari `ta_jadwal_dokter` yang berpadanan dengan dokter, hari berobat, dan `fs_jam_mulai` dari proses registrasi (baik Walk-In maupun By Booking).
2. Apabila `fs_jam_mulai_real` belum terisi atau tidak ditemukan pada `ta_jadwal_dokter`, nilai `JamJadwal` tetap menggunakan jam mulai dari proses registrasi sebagai fallback.
3. Data transaksi registrasi, booking, dan antrian internal Bilreg tetap tidak berubah dan tetap menggunakan jam mulai kunci (`fs_jam_mulai`).
4. Perubahan hanya berdampak pada repository `b09-bilreg-api`.

## Current Situation

1. Pada registrasi Rawat Jalan Walk-In ([RegJalanWalkInCommand.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/RegFeature/UseCases/RegJalanWalkInCommand.cs#L365-L372)), nilai `JamJadwal` pada `AddAntrianEmrByRegCommand` diisi dari `schedule.LegacyJadwal.JamMulai`.
2. Pada registrasi Rawat Jalan By Booking ([RegJalanByBookingCmd.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/RegFeature/UseCases/RegJalanByBookingCmd.cs#L354-L361)), nilai `JamJadwal` pada `AddAntrianEmrByRegCommand` diisi dari `booking.JamPraktek`.
3. Pada proses masuk booking dari HiDok ([BookingCreateFromHidokCommand.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/BookingFeature/UseCases/BookingCreateFromHidokCommand.cs#L76-L80)), sudah terdapat mekanisme translasi ke arah sebaliknya (dari `fs_jam_mulai_real` ke `fs_jam_mulai`) melalui `GetJamMulaiFromReal` di [JadwalFoDal.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Infrastructure/AdmisiContext/JadwalPraktekFeature/JadwalFoDal.cs#L25-L43), sehingga booking dari HiDok tersimpan menggunakan `fs_jam_mulai`.
4. Pada layanan enqueue outbound ([EmrAntrianOutboundEnqueueService.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/EmrAntrianOutboundFeature/EmrAntrianOutboundEnqueueService.cs#L37-L60)), `AddAntrianEmrByRegCommand` langsung diserialisasi menjadi `PayloadJson` tanpa menerjemahkan `JamJadwal` ke `fs_jam_mulai_real`.

## Evidence

- [RegJalanWalkInCommand.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/RegFeature/UseCases/RegJalanWalkInCommand.cs#L365-L372)
- [RegJalanByBookingCmd.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/RegFeature/UseCases/RegJalanByBookingCmd.cs#L354-L361)
- [EmrAntrianOutboundEnqueueService.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/EmrAntrianOutboundFeature/EmrAntrianOutboundEnqueueService.cs#L37-L60)
- [JadwalFoDal.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Infrastructure/AdmisiContext/JadwalPraktekFeature/JadwalFoDal.cs#L25-L43)
- [BookingCreateFromHidokCommand.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/BookingFeature/UseCases/BookingCreateFromHidokCommand.cs#L76-L80)

## Notes

- Branch kerja aktif di `b09-bilreg-api`: `arf_admRajal`.
- Poin konfirmasi untuk tahap analisis/feasibility berikutnya:
  1. Apakah antrian outbound booking (`TryEnqueueAddBooking` / `AddAntrianEmrByBookingCmd`) juga perlu menggunakan `fs_jam_mulai_real`, atau khusus `AddReg` saja.
  2. Apakah pencarian di `ta_jadwal_dokter` perlu menyertakan filter `fs_kd_layanan` selain `fs_kd_dokter`, `fn_hari`, dan `fs_jam_mulai`.
