# ISSUE

## Metadata

ID: ISSUE-BILREG-ADMISI-RAJAL-WALKIN-DOUBLE-ANTRIAN-BUG-001
Type: BUG
Status: OPEN
Title: Nomor Antrian Bentrok (T1) di MyHospital Web dan Antrian Ganda di EMR pada Registrasi Langsung Rawat Jalan (Tanpa Booking)

## Source

Reported By: Arf (Laporan Operasional Admisi Rawat Jalan - MyHospital Web & EMR)
Reported Date: 2026-12-03

## Description

Pada proses registrasi langsung Rawat Jalan (walk-in, tanpa booking) melalui MyHospital Web untuk pasien **AROFIQ, TN** (`MR 00-22-67-48`, `RegID: RG00891618`, tujuan `RUANG POLI DR. INDRA`, dokter `DR. MUH. INDRA M I H, SP.M., M.KED.KLIN`, jadwal `2026-12-03` pukul `10:00 - 14:00`), registrasi berhasil tersimpan dan data antrian terkirim ke EMR, namun terjadi anomali nomor antrian bentrok dan antrian ganda:

1. Di MyHospital Web, nomor antrian yang diberikan dan ditampilkan adalah **`1` (`T1`)**, padahal nomor antrian `1` sampai `4` pada jadwal dokter dan layanan tersebut sudah digunakan oleh pasien lain (`TARMI, NY`, `SADINEM, NY`, `SASTRO KLIWON, TN`, `MARTO IKROMO KEMIS`).
2. Di EMR 2.0, terbentuk **2 nomor antrian** untuk pasien yang sama pada layanan poliklinik (`RUANG POLI DR. INDRA`) maupun layanan `PERIKSA AWAL`:
   - Antrian **`T1`** (`NoAntrianLain = 1`) tanpa `RegID` dan dengan label `Booking` (nilai kolom `BookingID = '-'`), padahal telah diverifikasi tidak ada data booking atas pasien tersebut.
   - Antrian **`T5`** (`NoAntrianLain = 5`) dengan `RegID = RG00891618` dan `BookingID` kosong, yang merupakan nomor antrian sesuai urutan.

## Desired Outcome

1. Registrasi langsung Rawat Jalan (tanpa booking) di MyHospital Web selalu menghasilkan nomor antrian yang belum digunakan pada kombinasi tanggal, jam jadwal, dokter, dan layanan yang sama, selaras dengan antrian yang sudah terbentuk baik dari MyHospital Web maupun FO.
2. Untuk satu registrasi langsung Rawat Jalan (tanpa booking), hanya terbentuk tepat satu entri antrian pada poliklinik tujuan dan satu entri pada layanan Periksa Awal di EMR, dengan nomor antrian yang konsisten antara MyHospital Web dan EMR serta tidak berstatus atau bertanda `Booking`.

## Current Situation

1. **MyHospital Web (`Registrasi Rajal & IGD`)**:
   - Registrasi `RG00891618` atas nama `AROFIQ, TN` (`03 Dec 2026 09:54`) menampilkan status `RG00891618 (Antrian: T1)` dengan nomor antrian `1`.
   - Nomor antrian `T1` tersebut telah digunakan sebelumnya oleh pasien lain (`TARMI, NY`, `RG00891582`, `BO0163332A`).
2. **EMR 2.0 (`Dashboard Pasien - RUANG POLI DR. INDRA` dan `PERIKSA AWAL`)**:
   - Pada daftar antrian `RUANG POLI DR. INDRA` (`AntrianID: 01M8TEN3MP4DX98S27BWBFS3KA`), pasien `AROFIQ, TN` muncul dua kali:
     - `NoAntrian = 5`, `NoAntrianLain = 1`, `StatusAntrian = 1`, `RegID = ''`, `BookingID = '-'`, `PrefixAntrian = 'T'` (tampil sebagai kartu `T1` berlabel `Booking`).
     - `NoAntrian = 6`, `NoAntrianLain = 5`, `StatusAntrian = 2`, `RegID = 'RG00891618'`, `BookingID = ''`, `PrefixAntrian = 'T'` (tampil sebagai kartu `T5`).
   - Pada daftar antrian `PERIKSA AWAL` (`AntrianID: 01M8D78FHSK7HYH38SAF3W4B9E`, `DokterID: DR00000040`), pasien `AROFIQ, TN` juga muncul dua kali:
     - `NoAntrian = 147`, `NoAntrianLain = 1`, `StatusAntrian = 2`, `RegID = ''`, `BookingID = '-'`, `PrefixAntrian = 'T'`.
     - `NoAntrian = 148`, `NoAntrianLain = 5`, `StatusAntrian = 4`, `RegID = 'RG00891618'`, `BookingID = ''`, `PrefixAntrian = 'T'`.
3. **Verifikasi Booking**:
   - Hasil pengecekan operasional memastikan tidak terdapat data booking untuk pasien `AROFIQ, TN` (`337223500226748`) pada tanggal `2026-12-03`.

## Evidence

1. **Tangkapan layar MyHospital Web (`app/admisi/registrasi_rajal`)**:
   - Menampilkan `RG00891618` (`AROFIQ, TN`, `MR 00-22-67-48`, `RUANG POLI DR. INDRA`, `DR. MUH. INDRA M I H, SP.M., M.KED.KLIN`, jadwal `10:00 - 14:00`) dengan status `RG00891618 (Antrian: T1)` dan badge nomor `1`.
2. **Tangkapan layar EMR 2.0 (`Dashboard Pasien - RUANG POLI DR. INDRA`, tanggal `03-12-2026`)**:
   - Menampilkan kartu `T1` (`TARMI, NY`, `RG00891582`) pada kolom `Selesai + Transfer`, serta dua kartu untuk `AROFIQ, TN` pada kolom `Daftar / Hadir`: `T5` (`00-22-67-48 RG00891618`) dan `T1` (`00-22-67-48 -`, badge `Booking`).
3. **Hasil query database `EMREC_AntrianDetil`**:
   - Query 1: `SELECT * FROM EMREC_AntrianDetil WHERE AntrianID = '01M8TEN3MP4DX98S27BWBFS3KA' ORDER BY NoAntrianLain ASC`
     - Baris 1: `NoAntrian = 1`, `NoAntrianLain = 1`, `TARMI, NY`, `StatusAntrian = 4`, `RegID = RG00891582`, `BookingID = BO0163332A`, `PrefixAntrian = T`
     - Baris 2: `NoAntrian = 5`, `NoAntrianLain = 1`, `AROFIQ, TN`, `StatusAntrian = 1`, `PasienID = 337223500226748`, `RegID = ''`, `BookingID = '-'`, `DokterID = DR00000040`, `PrefixAntrian = T`
     - Baris 3–5: `NoAntrian = 2..4`, `NoAntrianLain = 2..4` (`SADINEM, NY`, `SASTRO KLIWON, TN`, `MARTO IKROMO KEMIS`, masing-masing dengan `BookingID` `BO0163336A`, `BO0163338A`, `BO0163356A`)
     - Baris 6: `NoAntrian = 6`, `NoAntrianLain = 5`, `AROFIQ, TN`, `StatusAntrian = 2`, `PasienID = 337223500226748`, `RegID = RG00891618`, `BookingID = ''`, `DokterID = DR00000040`, `PrefixAntrian = T`
   - Query 2: `SELECT * FROM EMREC_AntrianDetil WHERE AntrianID = '01M8D78FHSK7HYH38SAF3W4B9E' AND DokterID = 'DR00000040' ORDER BY NoAntrianLain ASC`
     - Baris 3: `NoAntrian = 147`, `NoAntrianLain = 1`, `AROFIQ, TN`, `StatusAntrian = 2`, `PasienID = 337223500226748`, `RegID = ''`, `BookingID = '-'`, `PrefixAntrian = T`
     - Baris 7: `NoAntrian = 148`, `NoAntrianLain = 5`, `AROFIQ, TN`, `StatusAntrian = 4`, `PasienID = 337223500226748`, `RegID = RG00891618`, `BookingID = ''`, `PrefixAntrian = T`

## Notes

- Registrasi yang dibuat melalui MyHospital Web tidak diedit melalui FO desktop.
- Pengiriman data antrian dari `BilregApi` ke EMR dilakukan melalui `Emr25`, sedangkan pengolahan antrian setelah masuk ke EMR dilakukan oleh `Emr20`.
- Sumber utama alokasi nomor antrian bersama antara MyHospital Web dan FO adalah tabel `ta_no_antrian_map`.
- Investigasi teknis menyeluruh mencakup seluruh komponen terkait pada lintas layanan (`b09-bilreg-api`, `a054_emr25_api`, dan `a005_emr2backend`).
