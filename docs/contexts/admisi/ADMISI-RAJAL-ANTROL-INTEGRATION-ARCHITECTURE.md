---
Title: Target Architecture - Integrasi Antrol pada Simpan Registrasi Langsung & Void Registrasi Rawat Jalan
Code: ADMISI-RAJAL-ANTROL-INTEGRATION
Artifact: ARCHITECTURE
Version: 1.0
LastUpdated: 2026-12-09
---

# 1. Overview

Dokumen ini mendefinisikan realisasi teknis (target architecture) untuk integrasi **Antrean Online BPJS (Antrol)** melalui Jetli API (`b12-Jetli-JknTrustedLinkApi`) pada proses **simpan registrasi langsung Rawat Jalan** (`rajalWalkIn` / `rajalWalkIn/direct`) dan **void registrasi Rawat Jalan** (`rajalBatal`) di `b09-bilreg-api`, serta penerusan metadata eligibility BPJS opsional dari `c012_myhospital_web`.

Referenced ISSUE:

- [ADMISI-RAJAL-ANTROL-INTEGRATION-ISSUE.md](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/docs/contexts/admisi/ADMISI-RAJAL-ANTROL-INTEGRATION-ISSUE.md) (`ISSUE-BILREG-ADMISI-ANTROL-001`)

# 2. Architectural Basis

## Business Context

- DOMAIN: [admisi-rajal-domain.md](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/docs/contexts/admisi-rajal/admisi-rajal-domain.md)
- ISSUE: [ADMISI-RAJAL-ANTROL-INTEGRATION-ISSUE.md](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/docs/contexts/admisi/ADMISI-RAJAL-ANTROL-INTEGRATION-ISSUE.md)

## Analysis Input

- FEASIBILITY-ASSESSMENT: [ADMISI-RAJAL-ANTROL-INTEGRATION-FEASIBILITY-ASSESSMENT.md](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/docs/contexts/admisi/ADMISI-RAJAL-ANTROL-INTEGRATION-FEASIBILITY-ASSESSMENT.md) (`Version: 1.1`, `Status: READY-FOR-PLANNING`, `Architecture Applicability: ARCHITECTURE-REQUIRED`)

Keputusan yang dikonsumsi dari `FEASIBILITY-ASSESSMENT`:
- `GAP-001`: Klien HTTP Antrol di `b09-bilreg-api` menggunakan `JetliOptions` (`Jetli:BaseApiUrl`).
- `GAP-002`: Khusus Rawat Jalan; alur `GET /api/Antrol/Status/{generateId}` → kondisional `POST /api/Antrol/Add` → `POST /api/Antrol/Task` (`taskId = 3`); klasifikasi `jenisPasien` (`0` jika `GroupJaminanId == "JKN"`, `1` selain itu); non-blocking.
- `GAP-003` & `OQ-001`: Field opsional (`JenisKunjungan`, `NoRujukanBpjs`, `NoKartuBpjs`) pada `RegJalanWalkInCommand` dikirim oleh frontend dari `eligibilityDataCurrent`.
- `GAP-004` & `GAP-005`: Pada void registrasi Rawat Jalan (`RegJalanBatalHandler`), validasi `JenisReg == JenisRegEnum.RegJalan`, resolusi `generateId` (`BookingId` jika dari booking, `RegId` jika registrasi langsung), fallback `keterangan` non-kosong, eksekusi `POST /api/Antrol/BatalPasien` secara non-blocking.
- `OQ-002`: Fallback pasien BPJS tanpa data eligibility (`jenisKunjungan = 1`, `noRujukanBpjs = ""`, `noKartuBpjs` dari `PesertaJaminanId`/`polis.NoPolis`), error Antrol non-blocking.
- `OQ-003`: `isPasienBaru = DateOnly.FromDateTime(pasien.TglMedRec) == reg.RegDate`.
- `OQ-004`: `RegJalanByBookingCmd` berada di luar cakupan perubahan ini.

# 3. Scope

## Included

1. **`b09-bilreg-api`**:
   - Kontrak layanan integrasi Antrol (`IAntrolJetliService`) dan implementasi HTTP client (`AntrolJetliService`) terhadap endpoint Jetli:
     - `GET /api/Antrol/Status/{generateId}`
     - `POST /api/Antrol/Add`
     - `POST /api/Antrol/Task`
     - `POST /api/Antrol/BatalPasien`
   - Orkestrator/helper non-blocking (`IRajalAntrolSyncService` / `RajalAntrolSyncService`) untuk sinkronisasi registrasi langsung (`Status` → kondisional `Add` → `Task 3`) dan pembatalan (`BatalPasien`).
   - Penambahan parameter opsional (`JenisKunjungan`, `NoRujukanBpjs`, `NoKartuBpjs`) pada `RegJalanWalkInCommand`.
   - Integrasi post-commit non-blocking pada `RegJalanCreateHandler` dan `RegJalanBatalHandler`.
   - Registrasi DI pada `InfrastructureService.cs` dan opsi timeout pada `JetliOptions`.
2. **`c012_myhospital_web`**:
   - Penambahan properti opsional (`jenisKunjungan`, `noRujukanBpjs`, `noKartuBpjs`) pada tipe payload walk-in di `src/modules/Admisi/types/registrasi.ts`.
   - Pemetaan deterministik dari `eligibilityDataCurrent` saat memanggil mutasi `rajalWalkIn` / `rajalWalkIn/direct` di `src/modules/Admisi/composables/useRegistrasiActions.ts`.

## Excluded

- Alur registrasi **IGD** (`RegDaruratCreateCmd`) dan **Rawat Inap** (`AdmisiRanapContext`).
- Alur registrasi Rawat Jalan dari **booking** (`RegJalanByBookingCmd`).
- Perubahan internal pada layanan `b12-Jetli-JknTrustedLinkApi` maupun skema database lokal `b09-bilreg-api`.
- Mekanisme background worker / transactional outbox retry (tidak diminta pada perubahan ini; retry manual/audit status tetap tersedia via endpoint Jetli `GET /api/Antrol/Status/{generateId}`).

# 4. Technical Decisions

1. **Pemisahan Klien HTTP & Orkestrasi Sinkronisasi**:
   - `IAntrolJetliService` (di `Bilreg.Application`) membungkus 4 operasi atomik HTTP ke Jetli (`GetStatusAsync`, `AddAsync`, `SendTaskAsync`, `BatalPasienAsync`).
   - `IRajalAntrolSyncService` (di `Bilreg.Application`) membungkus orkestrasi bisnis-teknis:
     - `SyncWalkInRegisteredAsync(RajalAntrolWalkInContext ctx, CancellationToken ct)`: menentukan `jenisPasien` via `IGetGrupJaminanJetliService`, menyusun payload `Add` & fallback BPJS, mengecek `GetStatusAsync(regId)`, memanggil `AddAsync` hanya bila `isSent == false`, dan memanggil `SendTaskAsync(regId, 3, occurredAt)` bila `isSent == true` atau `AddAsync` berhasil.
     - `SyncRajalVoidedAsync(RajalAntrolVoidContext ctx, CancellationToken ct)`: memvalidasi `JenisReg == JenisRegEnum.RegJalan`, memilih `generateId` (`BookingId` vs `RegId`), menerapkan fallback `keterangan` (`"Pembatalan registrasi"`), dan memanggil `BatalPasienAsync`.
   - Kedua handler (`RegJalanCreateHandler` dan `RegJalanBatalHandler`) menerima `IRajalAntrolSyncService?` dengan fallback `NullRajalAntrolSyncService` agar tidak mematahkan konstruktor unit test yang sudah ada (sejajar dengan pola `NullClinicQueueRefreshPublisher`).

2. **Eksekusi Post-Commit & Non-Blocking**:
   - Pemanggilan `SyncWalkInRegisteredAsync` di `RegJalanCreateHandler` dan `SyncRajalVoidedAsync` di `RegJalanBatalHandler` dilakukan **setelah `trans.Complete()`**, sejajar dengan `_publisher.PublishRajalCreatedAsync(...)` dan `_dashboardEmrRemoveRegService.Execute(...)`.
   - Seluruh pemanggilan di dalam `RajalAntrolSyncService` dibungkus `try/catch` sehingga kegagalan jaringan, timeout, HTTP `400`/`500`, atau `BaseApiUrl` kosong **tidak pernah melempar exception** ke caller.
   - `JetliOptions` diperluas dengan properti opsional `TimeoutSeconds` (default `10`) yang diterapkan pada `RestClientOptions.Timeout` (atau `CancellationTokenSource`) agar gangguan jaringan ke Jetli/BPJS tidak menahan respons HTTP admisi melebihi batas wajar.

3. **Aturan Pemetaan Payload `POST /api/Antrol/Add`**:
   - `dokterId`: `dokter.PpaId`
   - `tglPeriksa`: `reg.RegDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)`
   - `jamMulai`: `schedule.LegacyJadwal.JamMulai.ToString("HH:mm", CultureInfo.InvariantCulture)`
   - `noAntrian`: `antrian.FormatClinicQueueLabel(antEntry.NoUrut)`
   - `generateId`: `reg.RegId`
   - `pasienId`: `reg.Pasien.PasienId`
   - `jenisPasien`: `0` jika `IGetGrupJaminanJetliService.Execute(new GetGrupJaminanJetliRequest(tipeJaminan.ToReff())).GroupJaminanId == "JKN"`, selain itu `1`.
   - `isPasienBaru`: `DateOnly.FromDateTime(pasien.TglMedRec) == reg.RegDate`.
   - Jika `jenisPasien == 1` (Non-BPJS):
     - `jenisKunjungan = 1`, `noRujukanBpjs = ""`, `noKartuBpjs = ""`.
   - Jika `jenisPasien == 0` (BPJS):
     - `jenisKunjungan`: `request.JenisKunjungan` jika bernilai `1`–`4`, selain itu fallback `1` (Rujukan FKTP).
     - `noRujukanBpjs`: `request.NoRujukanBpjs?.Trim() ?? ""`.
     - `noKartuBpjs`: nilai non-kosong & bukan `"-"` pertama dari `[request.NoKartuBpjs, request.PesertaJaminanId, polis.NoPolis]`, fallback `""`.

4. **Aturan Pemetaan Frontend (`c012_myhospital_web`)**:
   - Helper murni pada `c012_myhospital_web` memetakan `eligibilityDataCurrent` (jika ada) + `caraMasukDkId` ke field opsional payload `rajalWalkIn`:
     - `jenisKunjungan`:
       - `kondisiPasien === 'kontrol' || kondisiPasien === 'pasca_ranap'` → `3` (Kontrol)
       - `kondisiPasien === 'beda_poli'` → `2` (Rujukan Internal)
       - `kondisiPasien === 'baru'` dan `caraMasukDkId === '1'` → `4` (Rujukan Antar RS)
       - selain itu → `1` (Rujukan FKTP)
     - `noRujukanBpjs`: untuk `'kontrol'` / `'pasca_ranap'` menggunakan `noSKDP || noRujukan || ''`; selain itu `noRujukan || ''`.
     - `noKartuBpjs`: `noPeserta || activePolisDetail?.noPolis || pesertaJaminanId || ''`.
   - Bila pasien Non-BPJS atau `eligibilityDataCurrent` belum tersedia, field opsional tidak wajib diisi (backend menerapkan aturan Non-BPJS / fallback BPJS secara deterministik).

5. **Aturan Resolusi `BatalPasien`**:
   - Guard: hanya dieksekusi bila `reg.JenisReg == JenisRegEnum.RegJalan`.
   - `generateId`: `!string.IsNullOrWhiteSpace(book.BookingId) && book.BookingId != "-"` → `book.BookingId`, selain itu `reg.RegId`.
   - `keterangan`: `!string.IsNullOrWhiteSpace(request.VoidReason)` → `request.VoidReason.Trim()`, selain itu `"Pembatalan registrasi"`.

# 5. Component Responsibilities

| Component | Responsibility |
|---|---|
| `RegJalanWalkInCommand` (`Bilreg.Application`) | Menerima input registrasi langsung Rawat Jalan termasuk field opsional `JenisKunjungan`, `NoRujukanBpjs`, dan `NoKartuBpjs`. |
| `RegJalanCreateHandler` (`Bilreg.Application`) | Menjalankan transaksi simpan registrasi Rawat Jalan dan memicu `IRajalAntrolSyncService.SyncWalkInRegisteredAsync` setelah `trans.Complete()`. |
| `RegJalanBatalHandler` (`Bilreg.Application`) | Menjalankan transaksi void registrasi Rawat Jalan dan memicu `IRajalAntrolSyncService.SyncRajalVoidedAsync` setelah `trans.Complete()` khusus bila `reg.JenisReg == JenisRegEnum.RegJalan`. |
| `IRajalAntrolSyncService` / `RajalAntrolSyncService` (`Bilreg.Application`) | Mengorkestrasi klasifikasi `jenisPasien`, pemetaan payload & fallback, pengecekan `Status` → kondisional `Add` → `Task 3`, resolusi `BookingId` vs `RegId` untuk `BatalPasien`, serta isolasi error non-blocking & logging. |
| `NullRajalAntrolSyncService` (`Bilreg.Application`) | Implementasi no-op default untuk kompatibilitas konstruktor test. |
| `IAntrolJetliService` (`Bilreg.Application`) | Kontrak port komunikasi ke 4 endpoint Jetli Antrol (`Status`, `Add`, `Task`, `BatalPasien`). |
| `AntrolJetliService` (`Bilreg.Infrastructure`) | Implementasi HTTP client berbasis `RestSharp` (`IRestClientFactory`) dan `IOptions<JetliOptions>` dengan serialisasi JSON `camelCase`, parsing `JSend`, dan kontrol timeout. |
| `JetliOptions` (`Bilreg.Infrastructure`) | Menyimpan konfigurasi `BaseApiUrl` dan `TimeoutSeconds` (default `10`). |
| `InfrastructureService` (`Bilreg.Api`) | Mendaftarkan `IAntrolJetliService` dan `IRajalAntrolSyncService` ke DI container. |
| `registrasi.ts` & `useRegistrasiActions.ts` (`c012_myhospital_web`) | Menambahkan field opsional pada kontrak request walk-in dan memetakan `eligibilityDataCurrent` saat submit `rajalWalkIn` / `rajalWalkIn/direct`. |

# 6. Integration Design

| Source | Target | Purpose |
|---|---|---|
| `useRegistrasiActions.ts` (`c012_myhospital_web`) | `POST api/Reg/rajalWalkIn` & `POST api/Reg/rajalWalkIn/direct` (`b09-bilreg-api`) | Mengirim payload registrasi langsung Rajal beserta field opsional `jenisKunjungan`, `noRujukanBpjs`, `noKartuBpjs` bila tersedia. |
| `RegJalanCreateHandler` | `IRajalAntrolSyncService` | Memicu sinkronisasi Antrol post-commit secara non-blocking untuk registrasi langsung Rawat Jalan. |
| `RegJalanBatalHandler` | `IRajalAntrolSyncService` | Memicu pembatalan Antrol post-commit secara non-blocking untuk void registrasi Rawat Jalan. |
| `RajalAntrolSyncService` | `IGetGrupJaminanJetliService` | Menentukan klasifikasi BPJS (`GroupJaminanId == "JKN"`) vs Non-BPJS dari `TipeJaminan`. |
| `RajalAntrolSyncService` | `IAntrolJetliService` | Memanggil operasi `GetStatusAsync`, `AddAsync`, `SendTaskAsync`, dan `BatalPasienAsync`. |
| `AntrolJetliService` | `GET {Jetli:BaseApiUrl}/api/Antrol/Status/{generateId}` | Mengecek status pengiriman `Add` lokal (`isSent`) di Jetli sebelum memutuskan memanggil `Add`. |
| `AntrolJetliService` | `POST {Jetli:BaseApiUrl}/api/Antrol/Add` | Mendaftarkan antrean pasien walk-in baru ke Antrol via Jetli bila `isSent == false`. |
| `AntrolJetliService` | `POST {Jetli:BaseApiUrl}/api/Antrol/Task` | Mengirimkan realisasi `taskId = 3` (Registrasi) ke Antrol via Jetli. |
| `AntrolJetliService` | `POST {Jetli:BaseApiUrl}/api/Antrol/BatalPasien` | Membatalkan antrean pasien di Antrol via Jetli saat void registrasi Rajal. |

# 7. Data Ownership

| Data | Owner |
|---|---|
| Data Registrasi (`RegModel`, `RegId`, `JenisReg`, `TipeJaminan`, `Polis`) | `b09-bilreg-api` (`AdmisiContext.RegFeature`) |
| Data Pasien (`PasienModel`, `TglMedRec`) | `b09-bilreg-api` (`PasienContext.PasienFeature`) |
| Data Booking (`BookingModel`, `BookingId`) | `b09-bilreg-api` (`AdmisiContext.BookingFeature`) |
| Data Eligibility Pra-SEP UI (`noPeserta`, `noRujukan`, `noSKDP`, `kondisiPasien`) | `c012_myhospital_web` (`Admisi` module) |
| Status Pengiriman Lokal Antrol (`isSent`, `antrianId`, `lastError`) & Data Antrean Antrol | `b12-Jetli-JknTrustedLinkApi` |

# 8. Database Design

## New Tables

| Table | Purpose |
|---|---|
| *(Tidak ada)* | Tidak ada tabel baru yang dibuat di `b09-bilreg-api`. |

## Modified Tables

| Table | Change |
|---|---|
| *(Tidak ada)* | Tidak ada perubahan skema tabel di `b09-bilreg-api`. |

## Relationships

Tidak ada perubahan relasi database di `b09-bilreg-api`.

## Migration Considerations

Tidak memerlukan migrasi database. Perubahan kontrak API `POST api/Reg/rajalWalkIn` dan `POST api/Reg/rajalWalkIn/direct` bersifat **additive & backward-compatible** karena ketiga field baru (`jenisKunjungan`, `noRujukanBpjs`, `noKartuBpjs`) opsional (`nullable`).

# 9. Cross-Cutting Concerns

- **Logging & Observability**:
  - Setiap kegagalan atau status non-200 dari `Status`, `Add`, `Task`, dan `BatalPasien` dicatat menggunakan `ILogger` (`LogWarning` / `LogError`) dengan konteks terstruktur: `RegId`, `GenerateId`, `Endpoint`, `HttpStatusCode`, dan pesan error dari body `JSend`.
  - Keberhasilan sinkronisasi dicatat pada level `LogInformation`.
- **Resilience & Performance**:
  - Timeout HTTP ke Jetli dibatasi melalui `JetliOptions.TimeoutSeconds` (default `10` detik) agar gangguan upstream tidak memperlambat respons admisi secara berkepanjangan.
  - Seluruh error Antrol bersifat **non-blocking** dan tidak memicu rollback transaksi database lokal.
- **Security**:
  - Endpoint `/api/Antrol/*` berjalan pada jaringan internal tanpa header otorisasi tambahan sesuai spesifikasi `ANTROL-API-DOCS.md`.
  - Tidak mencatat informasi sensitif yang tidak diperlukan di log (cukup `RegId`, `GenerateId`, `JenisPasien`, `StatusCode`, dan pesan error).

# 10. Implementation Constraints

1. **Isolasi Rawat Jalan**: Integrasi Antrol **wajib hanya berjalan untuk Rawat Jalan**. Dilarang memanggil `IRajalAntrolSyncService` dari `RegDaruratCreateHandler`, `AdmisiRanapContext`, maupun `RegJalanByBookingHandler`.
2. **Urutan Eksekusi Wajib**:
   - Pada simpan registrasi langsung: `trans.Complete()` → `GET /api/Antrol/Status/{regId}` → (jika `isSent == false`: `POST /api/Antrol/Add`) → `POST /api/Antrol/Task` (`taskId = 3`). Jika `Add` gagal, `Task 3` tidak dipanggil.
   - Pada void registrasi rajal: `trans.Complete()` → guard `reg.JenisReg == JenisRegEnum.RegJalan` → `POST /api/Antrol/BatalPasien`.
3. **Kompatibilitas API & Test**:
   - Field baru pada `RegJalanWalkInCommand` wajib opsional (`null` default) agar consumer lama tidak rusak.
   - Parameter `IRajalAntrolSyncService?` pada konstruktor `RegJalanCreateHandler` dan `RegJalanBatalHandler` wajib opsional dengan fallback `NullRajalAntrolSyncService` agar test existing tetap kompatibel.
4. **Konvensi Stack**:
   - `b09-bilreg-api` menggunakan `RestSharp` (`IRestClientFactory`) dan `System.Text.Json` dengan `JsonNamingPolicy.CamelCase` mengikuti pola `GetGrupJaminanJetliService`.
   - `c012_myhospital_web` mempertahankan tipe TypeScript ketat dan unit test Vitest pada helper pemetaan payload.

# 11. Acceptance Conditions

1. Simpan registrasi langsung Rawat Jalan (`rajalWalkIn` & `rajalWalkIn/direct`) mengecek `GET /api/Antrol/Status/{regId}` setelah commit DB:
   - Bila `isSent == true`, langsung memanggil `POST /api/Antrol/Task` (`taskId = 3`) tanpa memanggil `Add`.
   - Bila `isSent == false`, memanggil `POST /api/Antrol/Add` lalu `POST /api/Antrol/Task` (`taskId = 3`) apabila `Add` berhasil.
2. Klasifikasi `jenisPasien` menghasilkan `0` untuk BPJS (`GroupJaminanId == "JKN"`) dan `1` untuk selain BPJS; `isPasienBaru` bernilai `true` jika `TglMedRec` sama dengan `RegDate` dan `false` selain itu.
3. Pasien Non-BPJS mengirim `jenisKunjungan = 1`, `noRujukanBpjs = ""`, `noKartuBpjs = ""`; pasien BPJS meneruskan `jenisKunjungan`, `noRujukanBpjs`, `noKartuBpjs` dari payload (dengan fallback `jenisKunjungan = 1`, `noRujukanBpjs = ""`, `noKartuBpjs` dari `PesertaJaminanId`/`polis.NoPolis` bila tidak tersedia).
4. Void registrasi Rawat Jalan (`rajalBatal`) hanya memanggil `POST /api/Antrol/BatalPasien` untuk `JenisReg == JenisRegEnum.RegJalan`, menggunakan `BookingId` sebagai `generateId` bila berasal dari booking dan `RegId` bila registrasi langsung, serta fallback `keterangan` non-kosong bila `VoidReason` kosong.
5. Kegagalan/timeout pada endpoint Antrol mana pun (atau `BaseApiUrl` kosong) tidak menggagalkan respons simpan registrasi maupun void di `b09-bilreg-api` dan tercatat di log.
6. Registrasi IGD (`RegDaruratCreateCmd`), Ranap (`AdmisiRanapContext`), dan booking (`RegJalanByBookingCmd`) tidak memanggil layanan Antrol.
7. Frontend `c012_myhospital_web` mengirimkan `jenisKunjungan`, `noRujukanBpjs`, dan `noKartuBpjs` dari `eligibilityDataCurrent` pada payload `rajalWalkIn` / `rajalWalkIn/direct` untuk pasien BPJS.
