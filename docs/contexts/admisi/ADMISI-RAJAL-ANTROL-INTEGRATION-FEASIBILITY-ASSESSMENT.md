---
Title: Feasibility Assessment - Integrasi Antrol pada Simpan Registrasi Langsung & Void Registrasi Rawat Jalan
Code: ADMISI-RAJAL-ANTROL-INTEGRATION
Artifact: FEASIBILITY-ASSESSMENT
Version: 1.1
LastUpdated: 2026-12-09
Status: READY-FOR-PLANNING
---

# 1. Request Summary

Penilaian kelayakan terhadap permintaan perubahan (`CHANGE-REQUEST`) untuk mengintegrasikan layanan **Antrean Online BPJS (Antrol)** melalui Jetli API (`b12-Jetli-JknTrustedLinkApi`) pada proses **simpan registrasi langsung Rawat Jalan** dan **void registrasi Rawat Jalan** di `b09-bilreg-api`.

Referenced artifacts:

- ISSUE: [ADMISI-RAJAL-ANTROL-INTEGRATION-ISSUE.md](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/docs/contexts/admisi/ADMISI-RAJAL-ANTROL-INTEGRATION-ISSUE.md) (`ISSUE-BILREG-ADMISI-ANTROL-001`)
- DOMAIN: [admisi-rajal-domain.md](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/docs/contexts/admisi-rajal/admisi-rajal-domain.md)

## Objective

Menilai kelayakan teknis, operasional, dan bisnis dari integrasi Antrol pada alur registrasi langsung dan pembatalan Rawat Jalan; memetakan kondisi sistem saat ini, mengidentifikasi kesenjangan (*gaps*), pertanyaan terbuka (*open questions*), asumsi, risiko, serta merekomendasikan opsi dan keputusan yang telah disepakati sebelum perancangan arsitektur teknis difinalisasi.

---

# 2. Current State

Fakta kondisi sistem saat ini berdasarkan investigasi artefak dan kode sumber:

## Existing Behavior

1. **Simpan Registrasi Langsung Rawat Jalan (Walk-In)**:
   - Endpoint `POST api/Reg/rajalWalkIn` dan `POST api/Reg/rajalWalkIn/direct` pada [RegController.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Api/Controllers/AdmisiContext/RegFeature/RegController.cs#L30-L46) ditangani oleh `RegJalanCreateHandler` ([RegJalanWalkInCommand.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/RegFeature/UseCases/RegJalanWalkInCommand.cs#L60)).
   - Setelah `TransHelper.NewScope()` selesai (`trans.Complete()`), handler menerbitkan event RabbitMQ (`_publisher.PublishRajalCreatedAsync`) dan refresh SignalR.
   - Handler sudah memiliki data: `dokter.PpaId`, `reg.RegDate`, `schedule.LegacyJadwal.JamMulai`, `antrian.FormatClinicQueueLabel(antEntry.NoUrut)`, `reg.RegId`, `reg.Pasien.PasienId`, `tipeJaminan`, `polis`, `caraMasuk`, `rujukan`, `request.PesertaJaminanId`, dan `occurredAt`.
   - Belum ada pemanggilan ke endpoint Antrol (`/api/Antrol/Status/{generateId}`, `/api/Antrol/Add`, `/api/Antrol/Task`).

2. **Void Registrasi Rawat Jalan**:
   - Endpoint `PATCH api/Reg/rajalBatal` pada [RegController.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Api/Controllers/AdmisiContext/RegFeature/RegController.cs#L90-L100) ditangani oleh `RegJalanBatalHandler` ([RegJalanBatalCmd.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/RegFeature/UseCases/RegJalanBatalCmd.cs#L32)).
   - Handler sudah memuat `reg` (`RegModel` dengan `reg.JenisReg`) dan memeriksa apakah registrasi terhubung dengan booking melalui `_bookingRepo.ListDataTglBerobat(...)` (`book.BookingId != "-"`).
   - Setelah `trans.Complete()`, handler memanggil `_dashboardEmrRemoveRegService.Execute(...)`, menyimpan audit log, dan menerbitkan refresh SignalR. Belum ada pemanggilan ke `/api/Antrol/BatalPasien`.

3. **Alur Registrasi dan Eligibility (SEP) Pasien BPJS**:
   - Di frontend admisi Rawat Jalan ([useRegistrasiActions.ts](file:///d:/project_aktif/project_MyHospitalWeb/c012_myhospital_web/src/modules/Admisi/composables/useRegistrasiActions.ts)), `eligibilityDataCurrent` (`registrationEligibilitySchema` di [jaminan.ts](file:///d:/project_aktif/project_MyHospitalWeb/c012_myhospital_web/src/modules/BillingBase/types/jaminan.ts#L256-L281)) **sudah terisi sebelum `rajalWalkIn` dipanggil**, memuat `noPeserta`, `noRujukan`, `noSKDP`, `sepId`, dan `kondisiPasien` (`'baru' | 'kontrol' | 'igd' | 'beda_poli' | 'ranap' | 'pasca_ranap'`).
   - Setelah `rajalWalkIn` mengembalikan `regId`, frontend menjalankan `uploadSep` lalu `PATCH api/Reg/setDataEligibility` ([RegSetDataEligibilityCmd.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/RegFeature/UseCases/RegSetDataEligibilityCmd.cs)).
   - `RegJalanWalkInCommand` saat ini belum memiliki field opsional untuk meneruskan `jenisKunjungan`, `noRujukanBpjs`, dan `noKartuBpjs` dari `eligibilityDataCurrent`.
   - Pada domain pasien ([PasienModel.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Domain/PasienContext/PasienFeature/PasienModel.cs)), tersedia properti `TglMedRec` yang dapat digunakan untuk mengidentifikasi pasien baru (`DateOnly.FromDateTime(pasien.TglMedRec) == reg.RegDate`).

4. **Registrasi Non-Rajal (IGD & Ranap)**:
   - Registrasi IGD ditangani terpisah oleh `RegDaruratCreateCmd` (`POST api/Reg/darurat`).
   - Registrasi Ranap ditangani terpisah di konteks `AdmisiRanapContext`.

5. **Klasifikasi Jaminan & Koneksi Jetli di Bilreg**:
   - `JetliOptions` (`Jetli:BaseApiUrl`) sudah tersedia di [JetliOptions.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Infrastructure/Shared/Helpers/JetliOptions.cs) dan [appsettings.json](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Api/appsettings.json#L97-L99).
   - Penentuan jaminan BPJS vs Non-BPJS di Bilreg sudah menggunakan `IGetGrupJaminanJetliService` (seperti pada [AntrianMapWiithRegResolver.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/AntrianFeature/AntrianMapWiithRegResolver.cs#L84-L86)), di mana `GroupJaminanId == "JKN"` diklasifikasikan sebagai BPJS.

## Existing Constraints

1. Integrasi Antrol **hanya berlaku untuk Rawat Jalan** dan tidak boleh dijalankan untuk IGD maupun Rawat Inap.
2. Pada `POST /api/Antrol/Task`, pengiriman `taskId = 3` mensyaratkan `generateId` sudah terdaftar terlebih dahulu di Antrol (`Add` berhasil atau `GET /api/Antrol/Status/{generateId}` mengembalikan `isSent == true`).
3. Pada `POST /api/Antrol/BatalPasien`, field `generateId` dan `keterangan` bersifat wajib; `generateId` harus konsisten dengan kunci yang dipakai saat pendaftaran antrean (`BookingId` untuk registrasi dari booking, `RegId` untuk registrasi langsung).
4. Kegagalan/timeout ke API Antrol tidak boleh menggagalkan transaksi simpan registrasi atau void registrasi lokal di Bilreg (**non-blocking**).

---

# 3. Gap Analysis

| ID | Severity | Gap |
|---|---|---|
| GAP-001 | MAJOR | Belum ada layanan integrasi HTTP di `b09-bilreg-api` untuk memanggil endpoint Jetli Antrol (`GET /api/Antrol/Status/{generateId}`, `POST /api/Antrol/Add`, `POST /api/Antrol/Task`, dan `POST /api/Antrol/BatalPasien`). |
| GAP-002 | CRITICAL | `RegJalanCreateHandler` belum memiliki alur pengecekan `Status/{generateId}` → kondisional `Add` → `Task 3`, serta aturan pemetaan field wajib (`jenisPasien`, `jenisKunjungan`, `noRujukanBpjs`, `noKartuBpjs`). |
| GAP-003 | CRITICAL | Untuk pasien BPJS (`jenisPasien = 1`), `RegJalanWalkInCommand` dieksekusi sebelum proses `uploadSep` & `setDataEligibility`, sehingga data `jenisKunjungan` (`1`–`4`) dan `noRujukanBpjs` belum tersedia pada saat `rajalWalkIn` dipanggil. |
| GAP-004 | MAJOR | `RegJalanBatalHandler` belum memanggil `POST /api/Antrol/BatalPasien` dengan resolusi `generateId` (`BookingId` vs `RegId`) dan guard `JenisReg == JenisRegEnum.RegJalan`. |
| GAP-005 | MINOR | `RegJalanBatalCmd` perlu memastikan nilai `keterangan` selalu non-kosong (fallback jika `VoidReason` kosong) agar tidak ditolak `400 Bad Request` oleh `POST /api/Antrol/BatalPasien`. |

---

# 4. Open Questions

| ID | Question | Impact |
|---|---|---|
| OQ-001 | Untuk pasien BPJS (`jenisPasien = 1`) pada registrasi langsung Rawat Jalan, apakah pemanggilan `Status` → `Add` → `Task 3` akan dipicu setelah `setDataEligibility` (SEP selesai), atau data `jenisKunjungan` dan `noRujukanBpjs` dikirim bersama payload `rajalWalkIn`? | Menentukan di use case mana integrasi BPJS dijalankan, apakah kontrak `RegJalanWalkInCommand` / `RegSetDataEligibilityCmd` dan frontend (`useProsesAdmisi.ts`) perlu diubah, serta skenario jika pembuatan SEP gagal/tertunda. |
| OQ-002 | Jika pasien BPJS gagal atau tidak melakukan `setDataEligibility` saat registrasi (mis. retry SEP manual belakangan), apakah Antrol tetap dikirim dengan data minimal atau menunggu eligibility selesai? | Menentukan kepatuhan terhadap validasi `noRujukanBpjs` dan `jenisKunjungan` pada BPJS/Antrol. |
| OQ-003 | Apakah `isPasienBaru` pada `POST /api/Antrol/Add` cukup diisi `false` untuk registrasi langsung atau perlu diturunkan dari tanggal daftar pasien (`PasienModel`)? | Menentukan apakah perlu pembacaan field tambahan dari `PasienModel`. |
| OQ-004 | Apakah registrasi Rawat Jalan dari booking (`RegJalanByBookingCmd`) juga memerlukan pengiriman `Task 3` pada tahap ini, atau dibiarkan di luar cakupan perubahan saat ini? | Menentukan apakah `RegJalanByBookingHandler` ikut disentuh atau tetap terpisah. |

---

# 5. Assumptions

| ID | Assumption |
|---|---|
| ASM-001 | `JetliOptions:BaseApiUrl` pada konfigurasi lingkungan Bilreg mengarah ke instance `b12-Jetli-JknTrustedLinkApi` yang menyediakan seluruh endpoint pada `ANTROL-API-DOCS.md`. |
| ASM-002 | Penentuan `TipeJaminan` BPJS menggunakan mekanisme yang sudah ada di Bilreg (`IGetGrupJaminanJetliService` dengan `GroupJaminanId == "JKN"`). |
| ASM-003 | Untuk pasien BPJS, nomor kartu BPJS (`noKartuBpjs`) tersedia di `PesertaJaminanId` / `polis.NoPolis`. |
| ASM-004 | Pada jaringan internal, endpoint `/api/Antrol/*` di Jetli tidak memerlukan header otorisasi tambahan sebagaimana tercantum pada dokumentasi API. |

---

# 6. Risks

| ID | Risk | Impact | Mitigation |
|---|---|---|---|
| RISK-001 | Endpoint Antrol gagal (`400`/`500`) atau timeout ke middleware BPJS saat simpan/void registrasi. | Sinkronisasi Antrol tertinggal sementara proses di Bilreg tetap berjalan (karena sifat non-blocking). | Catat log error terstruktur (termasuk `RegId`/`generateId` dan payload/response error) dan manfaatkan endpoint `GET /api/Antrol/Status/{generateId}` atau mekanisme retry jika dibutuhkan di arsitektur. |
| RISK-002 | Ketidakcocokan `generateId` saat `BatalPasien` untuk registrasi yang berasal dari booking (mis. `RegId` terkirim padahal Antrol memakai `BookingId`). | Pembatalan di Antrol gagal dengan `400` / data antrean tetap aktif di BPJS. | Terapkan aturan resolusi eksplisit: gunakan `book.BookingId` jika `book.BookingId != "-"`, selain itu `reg.RegId`. |
| RISK-003 | Pengiriman `POST /api/Antrol/Add` untuk pasien BPJS sebelum eligibility/SEP selesai menyebabkan `noRujukanBpjs` kosong atau `jenisKunjungan` tidak akurat. | Penolakan oleh middleware Antrol/BPJS (`400 Bad Request`). | Selesaikan `OQ-001` & `OQ-002` sebelum implementasi untuk memastikan urutan eksekusi dan kelengkapan data BPJS. |
| RISK-004 | Perubahan `rajalWalkIn` secara tidak sengaja berdampak ke alur IGD atau Ranap. | Antrean IGD/Ranap terkirim ke Antrol BPJS. | Pastikan integrasi hanya ditempatkan pada handler Rajal dan divalidasi dengan `reg.JenisReg == JenisRegEnum.RegJalan` (serta unit test regresi). |

---

# 7. Recommendations

Khusus untuk penyelesaian `GAP-003` / `OQ-001` (kelengkapan data BPJS `jenisKunjungan` dan `noRujukanBpjs`):

## Option A

Memisahkan pemicu Antrol berdasarkan `jenisPasien`:
- **Non-BPJS (`jenisPasien = 0`)**: dipicu langsung setelah `trans.Complete()` pada `RegJalanCreateHandler` (`Status` → `Add` → `Task 3`) dengan `jenisKunjungan = 0`, `noRujukanBpjs = ""`, `noKartuBpjs = ""`.
- **BPJS (`jenisPasien = 1`)**: dipicu setelah proses eligibility (`setDataEligibility` / `uploadSep`), ketika `noRujukanBpjs` dan `jenisKunjungan` sudah tersedia.

### Advantages

- Menjamin `noRujukanBpjs`, `noKartuBpjs`, dan `jenisKunjungan` pasien BPJS terisi akurat tanpa menebak sebelum SEP dibuat.
- Tidak mengubah alur UX registrasi walk-in yang sudah berjalan untuk pasien Non-BPJS.

### Disadvantages

- Jika `setDataEligibility` gagal atau ditunda, `Add` & `Task 3` untuk pasien BPJS ikut tertunda sampai eligibility berhasil.
- Memerlukan perluasan kontrak `RegSetDataEligibilityCmd` (atau pengambilan data SEP dari Jetli) dan penyesuaian di `useProsesAdmisi.ts` bila data dikirim dari frontend.

## Option B

Mengirimkan `jenisKunjungan` dan `noRujukanBpjs` (jika sudah dipilih/tersedia di tahap pra-SEP) langsung pada `RegJalanWalkInCommand`, sehingga seluruh pasien (BPJS maupun Non-BPJS) dipicu di satu titik pada `RegJalanCreateHandler`.

### Advantages

- Satu titik pemicu yang seragam di `RegJalanCreateHandler`.

### Disadvantages

- Mengubah kontrak `RegJalanWalkInCommand` dan alur form frontend jika data rujukan belum dikumpulkan sebelum simpan registrasi.
- Berisiko `noRujukanBpjs` belum final sebelum SEP berhasil diterbitkan.

---

# 8. Gap Closure

## GAP-001
Status: CLOSED

### Decision
Integrasi dilakukan melalui layanan klien Jetli Antrol di `b09-bilreg-api` menggunakan konfigurasi `JetliOptions` (`Jetli:BaseApiUrl`) untuk endpoint `Status`, `Add`, `Task`, dan `BatalPasien`.

### Rationale
`b09-bilreg-api` sudah memiliki `JetliOptions` dan pola integrasi `IRestClientFactory` ke `b12-Jetli-JknTrustedLinkApi`.

### Impact
Memerlukan penambahan kontrak interface di `Bilreg.Application` dan implementasi HTTP client di `Bilreg.Infrastructure`.

### Architecture Impact
Memerlukan definisi batas integrasi (interface, DTO, timeout, dan error logging) di dokumen `ARCHITECTURE`.

### Resolved By
User

### Resolved Date
2026-12-09

---

## GAP-002
Status: CLOSED

### Decision
1. Integrasi hanya berlaku untuk Rawat Jalan (tidak untuk IGD dan Ranap).
2. Alur pada simpan registrasi langsung Rawat Jalan: cek `GET /api/Antrol/Status/{generateId}` terlebih dahulu; jika `isSent == true` langsung kirim `POST /api/Antrol/Task` (`taskId = 3`), jika `isSent == false` kirim `POST /api/Antrol/Add` lalu `POST /api/Antrol/Task` (`taskId = 3`).
3. Klasifikasi `jenisPasien`: `1` jika `TipeJaminan` adalah BPJS (`GroupJaminanId == "JKN"`), `0` selain itu. Untuk non-BPJS: `jenisKunjungan = 0`, `noRujukanBpjs = ""`, `noKartuBpjs = ""`.
4. Penanganan error bersifat **non-blocking** (kegagalan Antrol tidak menggagalkan transaksi registrasi).

### Rationale
Mengikuti spesifikasi `ANTROL-API-DOCS.md` untuk mencegah duplikasi pengiriman `Add`, memastikan klasifikasi BPJS/Non-BPJS konsisten dengan aturan Bilreg, dan menjaga keandalan transaksi admisi lokal.

### Impact
`RegJalanCreateHandler` perlu memanggil alur Antrol secara non-blocking setelah transaksi database commit.

### Architecture Impact
Menentukan perilaku non-blocking dan urutan panggilan `Status` → `Add` → `Task 3` dalam target arsitektur.

### Resolved By
User

### Resolved Date
2026-12-09

---

## GAP-003
Status: CLOSED

### Decision
Menambahkan field opsional (`JenisKunjungan`, `NoRujukanBpjs`, `NoKartuBpjs`) pada `RegJalanWalkInCommand` yang dikirim oleh frontend (`useRegistrasiActions.ts`) dari `eligibilityDataCurrent` saat simpan registrasi langsung Rawat Jalan, sehingga seluruh alur Antrol (`Status` → `Add` → `Task 3`) dieksekusi di satu titik (`RegJalanCreateHandler`) untuk pasien BPJS maupun Non-BPJS.

### Rationale
Hasil inspeksi kode menunjukkan `eligibilityDataCurrent` di frontend Rajal (`useRegistrasiActions.ts`) sudah memiliki `noPeserta`, `noRujukan`, `noSKDP`, dan `kondisiPasien` sebelum `rajalWalkIn` dipanggil. Mengirim field opsional ini pada `rajalWalkIn` menjaga backward compatibility bagi consumer lain sekaligus menghindari pemecahan pemicu Antrol ke dua endpoint berbeda.

### Impact
Memerlukan penambahan properti opsional pada `RegJalanWalkInCommand` di `b09-bilreg-api` dan pemetaan field dari `eligibilityDataCurrent` pada payload `rajalWalkIn` di `c012_myhospital_web`.

### Architecture Impact
Menetapkan `RegJalanCreateHandler` sebagai satu-satunya titik orkestrasi Antrol untuk registrasi langsung Rajal (BPJS & Non-BPJS) serta mendefinisikan kontrak opsional baru pada `POST api/Reg/rajalWalkIn` dan `POST api/Reg/rajalWalkIn/direct`.

### Resolved By
User

### Resolved Date
2026-12-09

---

## GAP-004
Status: CLOSED

### Decision
Pada void registrasi Rawat Jalan (`RegJalanBatalHandler`), setelah validasi `reg.JenisReg == JenisRegEnum.RegJalan` dan transaksi database commit, sistem memeriksa apakah registrasi terkait booking (`book.BookingId != "-"`): jika dengan booking maka `generateId = book.BookingId`, jika registrasi langsung maka `generateId = reg.RegId`, lalu memanggil `POST /api/Antrol/BatalPasien` secara **non-blocking**.

### Rationale
Menjaga konsistensi `generateId` antara pendaftaran antrean (booking vs walk-in) dan pembatalannya di Antrol, serta menjaga transaksi void lokal tetap berhasil bila layanan eksternal bermasalah.

### Impact
`RegJalanBatalHandler` perlu meneruskan hasil resolusi `BookingId` vs `RegId` ke layanan Antrol setelah `trans.Complete()`.

### Architecture Impact
Menentukan aturan resolusi `generateId` dan eksekusi non-blocking pada alur void Rawat Jalan.

### Resolved By
User

### Resolved Date
2026-12-09

---

## GAP-005
Status: CLOSED

### Decision
Menyediakan nilai fallback non-kosong untuk `keterangan` pada `POST /api/Antrol/BatalPasien` apabila `VoidReason` kosong/whitespace.

### Rationale
Endpoint `POST /api/Antrol/BatalPasien` mewajibkan field `keterangan` terisi.

### Impact
Mencegah penolakan `400 Bad Request` akibat alasan void kosong.

### Architecture Impact
Tidak berdampak signifikan pada struktur arsitektur.

### Resolved By
User

### Resolved Date
2026-12-09

---

## OQ-001
Status: CLOSED

### Decision
Dipilih **Option B** yang disempurnakan: frontend (`useRegistrasiActions.ts`) mengirim field opsional `jenisKunjungan`, `noRujukanBpjs`, dan `noKartuBpjs` dari `eligibilityDataCurrent` pada payload `rajalWalkIn`, dan `RegJalanCreateHandler` menjalankan `Status` → `Add` → `Task 3` untuk BPJS maupun Non-BPJS.

### Rationale
Data eligibility (`noPeserta`, `noRujukan`, `noSKDP`, `kondisiPasien`) sudah tersedia di frontend sebelum simpan registrasi, sehingga seluruh alur Antrol walk-in dapat dieksekusi konsisten di `RegJalanCreateHandler` tanpa bergantung pada keberhasilan `setDataEligibility`.

### Impact
Perlu penyesuaian minor di `RegJalanWalkInCommand` (`b09-bilreg-api`) dan pemetaan payload `rajalWalkIn` (`c012_myhospital_web`).

### Architecture Impact
Memerlukan definisi aturan pemetaan `kondisiPasien` + `caraMasukDkId` ke `jenisKunjungan` (`1`–`4`) dan pemilihan `noRujukan` vs `noSKDP` di dokumen `ARCHITECTURE`.

### Resolved By
User

### Resolved Date
2026-12-09

---

## OQ-002
Status: CLOSED

### Decision
Jika pasien BPJS melakukan `rajalWalkIn` tanpa data eligibility (mis. mode kontingensi offline atau client tidak mengirim field opsional), sistem tetap menjalankan `Status` → `Add` → `Task 3` dengan nilai fallback (`jenisKunjungan = 1`, `noRujukanBpjs = ""`, `noKartuBpjs` dari `PesertaJaminanId` / `polis.NoPolis`). Apabila Antrol menolak (`400 Bad Request`), error ditangani secara **non-blocking** dan dicatat di log.

### Rationale
Menjaga konsistensi eksekusi tanpa memblokir operasional registrasi saat mode kontingensi offline atau ketika consumer lain belum mengirimkan field opsional.

### Impact
`RegJalanCreateHandler` menerapkan nilai fallback untuk pasien BPJS bila field opsional tidak terisi, dan menangkap seluruh kegagalan Antrol secara non-blocking.

### Architecture Impact
Menentukan aturan fallback payload BPJS dan kebijakan error logging pada layanan Antrol di `ARCHITECTURE`.

### Resolved By
User

### Resolved Date
2026-12-09

---

## OQ-003
Status: CLOSED

### Decision
Nilai `isPasienBaru` diturunkan dari `PasienModel.TglMedRec`: bernilai `true` apabila `DateOnly.FromDateTime(pasien.TglMedRec) == reg.RegDate`, dan `false` selain itu.

### Rationale
`PasienModel` sudah dimuat di `RegJalanCreateHandler` dan memiliki `TglMedRec`, sehingga status pasien baru/lama dapat dilaporkan secara akurat ke Antrol tanpa query tambahan.

### Impact
Tidak memerlukan perubahan skema database maupun kontrak API; cukup perbandingan tanggal di handler.

### Architecture Impact
Dicatat sebagai aturan pemetaan field `isPasienBaru` pada spesifikasi integrasi `ARCHITECTURE`.

### Resolved By
User

### Resolved Date
2026-12-09

---

## OQ-004
Status: CLOSED

### Decision
Registrasi Rawat Jalan dari booking (`RegJalanByBookingCmd`) tetap berada **di luar cakupan** perubahan ini dan akan ditangani secara terpisah. Perubahan saat ini fokus pada registrasi langsung (`rajalWalkIn` & `rajalWalkIn/direct`) dan void (`rajalBatal`).

### Rationale
Mematuhi batasan cakupan awal permintaan agar perubahan tetap terisolasi dan risiko regresi minimal.

### Impact
`RegJalanByBookingHandler` tidak dimodifikasi pada perubahan ini.

### Architecture Impact
Membatasi target arsitektur hanya pada alur `RegJalanWalkInCommand` dan `RegJalanBatalCmd`.

### Resolved By
User

### Resolved Date
2026-12-09

---

# 9. Architecture Applicability

## Decision

ARCHITECTURE-REQUIRED

## Rationale

Perubahan ini memperkenalkan batas integrasi eksternal baru ke endpoint `/api/Antrol/*` pada Jetli API, memerlukan mekanisme eksekusi non-blocking serta ketahanan terhadap error/timeout, dan membutuhkan kejelasan orkestrasi antara simpan registrasi (`rajalWalkIn`) dengan tahap eligibility/SEP (`setDataEligibility`) untuk pasien BPJS.

---

# 10. Planning Readiness

## Readiness Checklist

- [x] All critical gaps resolved (`GAP-001`–`GAP-005` `CLOSED`)
- [x] All required decisions recorded
- [x] All blocking open questions resolved (`OQ-001`–`OQ-004` `CLOSED`)
- [x] Architecture can be finalized or updated

## Status

READY-FOR-PLANNING

## Notes

Seluruh gap (`GAP-001`–`GAP-005`) dan pertanyaan terbuka (`OQ-001`–`OQ-004`) telah berstatus `CLOSED` dengan keputusan lengkap. Status artefak tetap `NOT-READY` sesuai aturan peran Analyst; menunggu tinjauan **`ica-architect`** untuk menetapkan gate `READY-FOR-PLANNING` dan melanjutkan ke tahap `ARCHITECTURE`.

---

# 11. References

Referenced artifacts:

- [ADMISI-RAJAL-ANTROL-INTEGRATION-ISSUE.md](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/docs/contexts/admisi/ADMISI-RAJAL-ANTROL-INTEGRATION-ISSUE.md)
- [admisi-rajal-domain.md](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/docs/contexts/admisi-rajal/admisi-rajal-domain.md)

Referenced codebase locations:

- [RegController.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Api/Controllers/AdmisiContext/RegFeature/RegController.cs)
- [RegJalanWalkInCommand.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/RegFeature/UseCases/RegJalanWalkInCommand.cs)
- [RegJalanBatalCmd.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/RegFeature/UseCases/RegJalanBatalCmd.cs)
- [RegSetDataEligibilityCmd.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/RegFeature/UseCases/RegSetDataEligibilityCmd.cs)
- [AntrianMapWiithRegResolver.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/AntrianFeature/AntrianMapWiithRegResolver.cs)
- [JetliOptions.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Infrastructure/Shared/Helpers/JetliOptions.cs)
- [useRegistrasiActions.ts](file:///d:/project_aktif/project_MyHospitalWeb/c012_myhospital_web/src/modules/Admisi/composables/useRegistrasiActions.ts)
- [jaminan.ts](file:///d:/project_aktif/project_MyHospitalWeb/c012_myhospital_web/src/modules/BillingBase/types/jaminan.ts)
- [PasienModel.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Domain/PasienContext/PasienFeature/PasienModel.cs)

Referenced documents:

- [ANTROL-API-DOCS.md](file:///c:/Users/Arf/Downloads/Telegram%20Desktop/ANTROL-API-DOCS.md)
