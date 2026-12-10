# ISSUE

## Metadata

ID: ISSUE-BILREG-ADMISI-ANTROL-001
Type: CHANGE-REQUEST
Status: OPEN
Title: Integrasi Antrean Online BPJS (Antrol) pada Simpan Registrasi Langsung dan Void Registrasi Rawat Jalan

## Source

Reported By: User
Reported Date: 2026-12-09

## Description

Pada proses penyimpanan registrasi langsung (walk-in) Rawat Jalan dan pembatalan (void) registrasi Rawat Jalan di sistem Bilreg, sistem belum terintegrasi dengan layanan **Antrean Online BPJS (Antrol)** melalui Jetli API (`b12-Jetli-JknTrustedLinkApi`). Diperlukan integrasi agar sistem secara otomatis melakukan pelaporan antrean dan Task ID 3 saat registrasi langsung Rawat Jalan, serta pembatalan antrean (`BatalPasien`) saat registrasi Rawat Jalan di-void.

Integrasi ini **hanya berlaku untuk Rawat Jalan** dan **tidak berlaku untuk IGD maupun Rawat Inap**.

## Desired Outcome

1. **Simpan Registrasi Langsung Rawat Jalan** (berlaku khusus Rawat Jalan; tidak untuk IGD dan Rawat Inap):
   - Sebelum melakukan pendaftaran antrean (`Add`), sistem terlebih dahulu memeriksa status pengiriman lokal (`GET /api/Antrol/Status/{generateId}`).
   - Jika `isSent` bernilai `true`, sistem langsung mengirimkan pembaruan `Task` dengan `taskId = 3` (`POST /api/Antrol/Task`).
   - Jika `isSent` bernilai `false`, sistem mengirimkan pendaftaran antrean (`POST /api/Antrol/Add`) terlebih dahulu, lalu mengirimkan `Task` dengan `taskId = 3` (`POST /api/Antrol/Task`).
   - Klasifikasi `jenisPasien`: bernilai `1` apabila `TipeJaminan` adalah BPJS, dan `0` untuk selain BPJS.
   - Untuk pasien non-BPJS (`jenisPasien = 0`), `jenisKunjungan` bernilai `0`, serta `noRujukanBpjs` dan `noKartuBpjs` kosong.
   - Untuk pasien BPJS (`jenisPasien = 1`), `jenisKunjungan`, `noRujukanBpjs`, dan `noKartuBpjs` harus terisi sesuai data rujukan/kepesertaan dari proses eligibility (SEP).
2. **Void Registrasi Rawat Jalan**:
   - Ketika registrasi Rawat Jalan dibatalkan (void), sistem memeriksa apakah registrasi tersebut berasal dari booking atau registrasi langsung:
     - Jika berasal dari booking, `generateId` menggunakan `BookingId`.
     - Jika berasal dari registrasi langsung, `generateId` menggunakan `RegId`.
   - Sistem mengirimkan pembatalan antrean melalui `POST /api/Antrol/BatalPasien` beserta alasan pembatalan (`keterangan`).
3. **Ketahanan Proses (Non-Blocking)**:
   - Kegagalan atau timeout pada pemanggilan layanan Antrol bersifat non-blocking sehingga tidak menggagalkan penyimpanan maupun pembatalan registrasi di sistem Bilreg.

## Current Situation

1. Pada alur simpan registrasi langsung Rawat Jalan (`RegJalanWalkInCommand` di [RegJalanWalkInCommand.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/RegFeature/UseCases/RegJalanWalkInCommand.cs)), sistem telah menyimpan data registrasi, antrian, billing, jurnal, dan outbox EMR, namun belum memanggil endpoint Antrol (`Status`, `Add`, `Task`).
2. Pada alur void registrasi Rawat Jalan (`RegJalanBatalCmd` di [RegJalanBatalCmd.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/RegFeature/UseCases/RegJalanBatalCmd.cs)), sistem telah membatalkan registrasi, booking terkait, antrian, tindakan, billing, dan EMR, namun belum memanggil endpoint `BatalPasien`.
3. Pada alur frontend pasien BPJS ([useProsesAdmisi.ts](file:///d:/project_aktif/project_MyHospitalWeb/c012_myhospital_web/src/modules/Admisi/composables/useProsesAdmisi.ts)), pemanggilan `rajalWalkIn` dilakukan terlebih dahulu sebelum `uploadSep` dan `PATCH api/Reg/setDataEligibility` ([RegSetDataEligibilityCmd.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/RegFeature/UseCases/RegSetDataEligibilityCmd.cs)), sedangkan command registrasi maupun eligibility saat ini belum membawa field `noRujukanBpjs` dan `jenisKunjungan`.

## Evidence

- Spesifikasi API Antrol Jetli: `c:\Users\Arf\Downloads\Telegram Desktop\ANTROL-API-DOCS.md`
  - `GET /api/Antrol/Status/{generateId}`
  - `POST /api/Antrol/Add`
  - `POST /api/Antrol/Task` (`taskId = 3`)
  - `POST /api/Antrol/BatalPasien`
- Endpoint & Use Case Registrasi di Bilreg:
  - [RegController.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Api/Controllers/AdmisiContext/RegFeature/RegController.cs) (`rajalWalkIn`, `rajalWalkIn/direct`, `rajalBatal`, `setDataEligibility`)
  - [RegJalanWalkInCommand.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/RegFeature/UseCases/RegJalanWalkInCommand.cs)
  - [RegJalanBatalCmd.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/RegFeature/UseCases/RegJalanBatalCmd.cs)
  - [RegSetDataEligibilityCmd.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/RegFeature/UseCases/RegSetDataEligibilityCmd.cs)
- Alur Registrasi + Eligibility di Frontend:
  - [useProsesAdmisi.ts](file:///d:/project_aktif/project_MyHospitalWeb/c012_myhospital_web/src/modules/Admisi/composables/useProsesAdmisi.ts)

## Notes

- Konfigurasi `Jetli:BaseApiUrl` sudah tersedia di [appsettings.json](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Api/appsettings.json).
- Dokumen ini murni intake kebutuhan (solution-neutral). Analisis kelayakan (termasuk penanganan waktu ketersediaan data rujukan/eligibility BPJS antara `rajalWalkIn` dan `setDataEligibility`), keputusan arsitektur, dan rencana implementasi diserahkan ke tahap berikutnya (`FEASIBILITY-ASSESSMENT` dan `ARCHITECTURE`).
