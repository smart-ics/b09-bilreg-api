---
Title: Implementation Plan - Integrasi Antrol pada Simpan Registrasi Langsung & Void Registrasi Rawat Jalan
Code: ADMISI-RAJAL-ANTROL-INTEGRATION
Artifact: IMPLEMENTATION-PLAN
Version: 1.0
LastUpdated: 2026-12-09
Status: COMPLETED
Execution Approval: APPROVED
---

# 1. Objective

Mengimplementasikan integrasi layanan **Antrean Online BPJS (Antrol)** melalui Jetli API (`b12-Jetli-JknTrustedLinkApi`) pada alur **simpan registrasi langsung Rawat Jalan** (`rajalWalkIn` / `rajalWalkIn/direct`) dan **void registrasi Rawat Jalan** (`rajalBatal`) di `b09-bilreg-api`, serta penerusan metadata eligibility BPJS opsional dari `c012_myhospital_web` sesuai target arsitektur yang telah disetujui.

Referenced artifacts:

- ISSUE: [ADMISI-RAJAL-ANTROL-INTEGRATION-ISSUE.md](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/docs/contexts/admisi/ADMISI-RAJAL-ANTROL-INTEGRATION-ISSUE.md)
- FEASIBILITY-ASSESSMENT: [ADMISI-RAJAL-ANTROL-INTEGRATION-FEASIBILITY-ASSESSMENT.md](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/docs/contexts/admisi/ADMISI-RAJAL-ANTROL-INTEGRATION-FEASIBILITY-ASSESSMENT.md) (`Status: READY-FOR-PLANNING`)
- ARCHITECTURE: [ADMISI-RAJAL-ANTROL-INTEGRATION-ARCHITECTURE.md](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/docs/contexts/admisi/ADMISI-RAJAL-ANTROL-INTEGRATION-ARCHITECTURE.md) (`Version: 1.0`)

Architecture Applicability: ARCHITECTURE-REQUIRED

---

# 2. Planning Scope

- **`b09-bilreg-api`**:
  - Kontrak `IAntrolJetliService`, DTO request/response Antrol, `IRajalAntrolSyncService`, `RajalAntrolSyncService`, dan `NullRajalAntrolSyncService` di `Bilreg.Application`.
  - Implementasi HTTP client `AntrolJetliService`, penambahan `JetliOptions.TimeoutSeconds`, dan registrasi DI di `Bilreg.Infrastructure` & `Bilreg.Api`.
  - Penambahan field opsional (`JenisKunjungan`, `NoRujukanBpjs`, `NoKartuBpjs`) pada `RegJalanWalkInCommand` dan integrasi post-commit non-blocking di `RegJalanCreateHandler`.
  - Integrasi post-commit non-blocking `BatalPasien` di `RegJalanBatalHandler` dengan guard `JenisReg == JenisRegEnum.RegJalan` dan resolusi `BookingId` vs `RegId`.
  - Unit test untuk layanan sinkronisasi, HTTP client, `RegJalanCreateHandler`, dan `RegJalanBatalHandler`.
- **`c012_myhospital_web`**:
  - Penambahan field opsional `jenisKunjungan`, `noRujukanBpjs`, `noKartuBpjs` pada kontrak request walk-in (`src/modules/Admisi/types/registrasi.ts`).
  - Helper pemetaan `eligibilityDataCurrent` + `caraMasukDkId` dan integrasi pada pemanggilan `rajalWalkIn` / `rajalWalkIn/direct` (`src/modules/Admisi/composables/useRegistrasiActions.ts`).
  - Unit test Vitest untuk helper pemetaan dan payload walk-in.
- **Di luar cakupan**: IGD (`RegDaruratCreateCmd`), Ranap (`AdmisiRanapContext`), `RegJalanByBookingCmd`, dan perubahan pada `b12-Jetli-JknTrustedLinkApi`.

---

# 3. Dependencies

External dependencies:

- Layanan `b12-Jetli-JknTrustedLinkApi` menyediakan endpoint sesuai `ANTROL-API-DOCS.md` (`GET /api/Antrol/Status/{generateId}`, `POST /api/Antrol/Add`, `POST /api/Antrol/Task`, `POST /api/Antrol/BatalPasien`) pada `Jetli:BaseApiUrl`.

For slice dependencies:

- `Depends On` declares implementation prerequisites.
- Dependencies reference Slice IDs only.
- Dependency satisfaction requires the referenced slice to have implementation status IMPLEMENTED.
- Dependency satisfaction does not require review status GO.
- Dependencies must represent real implementation prerequisites.

Execution order & parallelism:
- `P1-S01` dijalankan pertama sebagai fondasi kontrak dan orkestrasi.
- Setelah `P1-S01` berstatus `IMPLEMENTED`, `P1-S02`, `P2-S03`, dan `P2-S04` dapat dijalankan secara paralel.
- Setelah `P2-S03` berstatus `IMPLEMENTED`, `P3-S05` dapat dijalankan pada `c012_myhospital_web`.

---

# 4. Progress Summary

| Phase | Implementation Status | Review Status | Progress |
|---|---|---|---|
| P1 | IMPLEMENTED | GO | 2/2 |
| P2 | IMPLEMENTED | GO | 2/2 |
| P3 | IMPLEMENTED | GO | 1/1 |

---

# 5. Phases

## P1 - Antrol Client & Sync Foundation

Implementation Status: IMPLEMENTED
Review Status: GO

### P1-S01

Title: Kontrak Antrol Jetli & Layanan Orkestrasi Sinkronisasi Rajal (`Bilreg.Application`)

Implementation Status: IMPLEMENTED
Review Status: GO

Objective:
Membuat kontrak port `IAntrolJetliService` beserta DTO request/response Antrol (`AntrolStatusResponse`, `AntrolAddRequest`, `AntrolTaskRequest`, `AntrolBatalPasienRequest`), serta layanan orkestrasi `IRajalAntrolSyncService`, `RajalAntrolSyncService`, dan `NullRajalAntrolSyncService` di `Bilreg.Application`, lengkap dengan unit test.

Depends On: None

Repository: b09-bilreg-api

Completion Criteria:
- Interface `IAntrolJetliService` dan DTO request/response untuk `Status`, `Add`, `Task`, dan `BatalPasien` tersedia di `Bilreg.Application.AdmisiContext.RegFeature` (atau sub-namespace Antrol yang konsisten).
- `IRajalAntrolSyncService`, `RajalAntrolSyncService`, dan `NullRajalAntrolSyncService` tersedia dengan perilaku:
  - `SyncWalkInRegisteredAsync`: validasi `JenisReg == JenisRegEnum.RegJalan`, klasifikasi `jenisPasien` via `IGetGrupJaminanJetliService` (`GroupJaminanId == "JKN"` → `1`, selain itu `0`), pemetaan `isPasienBaru` (`DateOnly.FromDateTime(TglMedRec) == RegDate`), aturan Non-BPJS (`jenisKunjungan = 0`, `noRujukanBpjs = ""`, `noKartuBpjs = ""`), fallback BPJS (`jenisKunjungan` valid `1`–`4` atau fallback `1`, `noRujukanBpjs` trim/kosong, `noKartuBpjs` dari prioritas `[NoKartuBpjs, PesertaJaminanId, Polis.NoPolis]`), cek `GetStatusAsync(regId)` → bila `isSent == true` langsung `SendTaskAsync(taskId: 3)` → bila `isSent == false` panggil `AddAsync` lalu `SendTaskAsync(taskId: 3)` hanya bila `AddAsync` berhasil; seluruh exception ditangani non-blocking dan dicatat ke `ILogger`.
  - `SyncRajalVoidedAsync`: validasi `JenisReg == JenisRegEnum.RegJalan`, resolusi `generateId` (`BookingId` jika non-kosong & bukan `"-"`, selain itu `RegId`), fallback `keterangan` `"Pembatalan registrasi"` bila kosong, panggil `BatalPasienAsync` secara non-blocking dan dicatat ke `ILogger`.
- Unit test `RajalAntrolSyncService` di `Bilreg.Test` lulus (`dotnet test`).

Notes:
Pastikan tidak ada dependensi ke `RestSharp` atau `Bilreg.Infrastructure` di lapisan `Bilreg.Application`.
Implemented:
- Kontrak `IAntrolJetliService` dan DTO (`AntrolStatusResponse`, `AntrolAddRequest`, `AntrolTaskRequest`, `AntrolBatalPasienRequest`) di `Bilreg.Application.AdmisiContext.RegFeature`.
- Kontrak `IRajalAntrolSyncService`, context records (`RajalAntrolWalkInContext`, `RajalAntrolVoidContext`), `NullRajalAntrolSyncService`, dan implementasi `RajalAntrolSyncService` dengan isolasi error non-blocking & logging terstruktur.
- Unit test `RajalAntrolSyncServiceTest` (12/12 passed via `dotnet test --filter "FullyQualifiedName~RajalAntrolSyncServiceTest"`).
Changed files:
- `src/bilreg/Bilreg.Application/AdmisiContext/RegFeature/IAntrolJetliService.cs`
- `src/bilreg/Bilreg.Application/AdmisiContext/RegFeature/IRajalAntrolSyncService.cs`
- `src/bilreg/Bilreg.Application/AdmisiContext/RegFeature/RajalAntrolSyncService.cs`
- `src/bilreg/Bilreg.Test/AdmisiContext/RegFeature/RajalAntrolSyncServiceTest.cs`

---

### P1-S02

Title: Implementasi HTTP Client `AntrolJetliService`, `JetliOptions.TimeoutSeconds`, & Registrasi DI

Implementation Status: IMPLEMENTED
Review Status: GO

Objective:
Mengimplementasikan `AntrolJetliService : IAntrolJetliService` di `Bilreg.Infrastructure` menggunakan `IRestClientFactory` dan `IOptions<JetliOptions>`, menambahkan konfigurasi `TimeoutSeconds` (default `10`) pada `JetliOptions`, serta mendaftarkan `IAntrolJetliService` dan `IRajalAntrolSyncService` di `InfrastructureService.cs`.

Depends On: P1-S01

Repository: b09-bilreg-api

Completion Criteria:
- `JetliOptions` memiliki `TimeoutSeconds` dengan nilai default `10`.
- `AntrolJetliService` mengimplementasikan 4 endpoint (`GET /api/Antrol/Status/{generateId}`, `POST /api/Antrol/Add`, `POST /api/Antrol/Task`, `POST /api/Antrol/BatalPasien`) dengan serialisasi JSON `camelCase`, parsing `JSend`, guard `BaseApiUrl` kosong, timeout terkendali, dan logging terstruktur tanpa melempar unhandled exception.
- `IAntrolJetliService` dan `IRajalAntrolSyncService` terdaftar di DI container pada `Bilreg.Api/Configurations/InfrastructureService.cs`.
- Unit test `AntrolJetliService` di `Bilreg.Test` lulus dan proyek `Bilreg.Api` berhasil build (`dotnet build`).

Notes:
Ikuti pola `GetGrupJaminanJetliService` dan konvensi `JSend` yang sudah ada di `Bilreg.Infrastructure`.
Implemented:
- Menambahkan `public int TimeoutSeconds { get; set; } = 10;` pada `JetliOptions`.
- Mengimplementasikan `AntrolJetliService : IAntrolJetliService` di `Bilreg.Infrastructure.AdmisiContext.RegFeature` dengan `IRestClientFactory`, `IOptions<JetliOptions>`, `ILogger<AntrolJetliService>`, serialisasi `System.Text.Json` `camelCase`, parsing `JSend`, guard `BaseApiUrl` kosong, kontrol timeout (`RestRequest.Timeout` + `CancellationTokenSource`), dan penanganan error non-blocking.
- Mendaftarkan `IAntrolJetliService` dan `IRajalAntrolSyncService` (scoped) pada `Bilreg.Api/Configurations/InfrastructureService.cs`.
- Unit test `AntrolJetliServiceTest` (9/9 passed via `dotnet test --no-build --filter "FullyQualifiedName~AntrolJetliServiceTest"`) dan build `Bilreg.Api.csproj` berhasil (0 Warning, 0 Error).
Changed files:
- `src/bilreg/Bilreg.Infrastructure/Shared/Helpers/JetliOptions.cs`
- `src/bilreg/Bilreg.Infrastructure/AdmisiContext/RegFeature/AntrolJetliService.cs`
- `src/bilreg/Bilreg.Api/Configurations/InfrastructureService.cs`
- `src/bilreg/Bilreg.Test/AdmisiContext/RegFeature/AntrolJetliServiceTest.cs`

---

## P2 - Rajal Registration & Void Handler Integration

Implementation Status: IMPLEMENTED
Review Status: GO

### P2-S03

Title: Integrasi Sinkronisasi Antrol pada `RegJalanWalkInCommand` & `RegJalanCreateHandler`

Implementation Status: IMPLEMENTED
Review Status: GO

Objective:
Menambahkan parameter opsional `JenisKunjungan`, `NoRujukanBpjs`, dan `NoKartuBpjs` pada `RegJalanWalkInCommand` serta memanggil `IRajalAntrolSyncService.SyncWalkInRegisteredAsync` di `RegJalanCreateHandler` setelah `trans.Complete()`.

Depends On: P1-S01

Repository: b09-bilreg-api

Completion Criteria:
- `RegJalanWalkInCommand` memiliki parameter opsional `int? JenisKunjungan = null`, `string? NoRujukanBpjs = null`, dan `string? NoKartuBpjs = null` tanpa merusak pemanggil existing.
- `RegJalanCreateHandler` menerima `IRajalAntrolSyncService? rajalAntrolSyncService = null` (fallback `NullRajalAntrolSyncService`) dan memanggil `SyncWalkInRegisteredAsync` setelah `trans.Complete()` dengan seluruh data kontekstual yang diperlukan (`reg`, `pasien`, `tipeJaminan`, `polis`, `dokter`, `schedule.LegacyJadwal.JamMulai`, `antrian.FormatClinicQueueLabel(antEntry.NoUrut)`, `occurredAt`, dan field opsional command).
- `RegDaruratCreateHandler`, `RegJalanByBookingHandler`, dan `AdmisiRanapContext` tidak dimodifikasi.
- Unit test di `Bilreg.Test` memverifikasi pemanggilan `SyncWalkInRegisteredAsync`, kompatibilitas konstruktor lama, dan perilaku non-blocking lulus (`dotnet test`).

Notes:
Pastikan pemanggilan Antrol berada di luar `using (var trans = TransHelper.NewScope())`.
Implemented:
- Menambahkan parameter opsional `int? JenisKunjungan = null`, `string? NoRujukanBpjs = null`, dan `string? NoKartuBpjs = null` di akhir konstruktor `RegJalanWalkInCommand`.
- Menambahkan dependensi opsional `IRajalAntrolSyncService? rajalAntrolSyncService = null` (fallback `new NullRajalAntrolSyncService()`) pada `RegJalanCreateHandler` dan memanggil `SyncWalkInRegisteredAsync` setelah `trans.Complete()` di luar `using (var trans = TransHelper.NewScope())` dengan `RajalAntrolWalkInContext` lengkap (`reg`, `pasien`, `tipeJaminan`, `polis`, `dokter`, `schedule.LegacyJadwal.JamMulai`, `response.QueueLabel`, `occurredAt`, `request.PesertaJaminanId`, `request.JenisKunjungan`, `request.NoRujukanBpjs`, `request.NoKartuBpjs`).
- Tidak memodifikasi `RegDaruratCreateHandler`, `RegJalanByBookingHandler`, maupun `AdmisiRanapContext`.
- Unit test `RegJalanCreateHandlerTest` dan `RajalAntrolSyncServiceTest` (32/32 passed via `dotnet test --filter "FullyQualifiedName~RegJalanCreateHandlerTest|FullyQualifiedName~RajalAntrolSyncServiceTest"`).
Changed files:
- `src/bilreg/Bilreg.Application/AdmisiContext/RegFeature/UseCases/RegJalanWalkInCommand.cs`
- `src/bilreg/Bilreg.Test/AdmisiContext/RegFeature/RegJalanCreateHandlerTest.cs`

---

### P2-S04

Title: Integrasi Pembatalan Antrol (`BatalPasien`) pada `RegJalanBatalHandler`

Implementation Status: IMPLEMENTED
Review Status: GO

Objective:
Mengintegrasikan `IRajalAntrolSyncService.SyncRajalVoidedAsync` pada `RegJalanBatalHandler` setelah `trans.Complete()` untuk membatalkan antrean Antrol khusus registrasi Rawat Jalan dengan resolusi `BookingId` vs `RegId`.

Depends On: P1-S01

Repository: b09-bilreg-api

Completion Criteria:
- `RegJalanBatalHandler` menerima `IRajalAntrolSyncService? rajalAntrolSyncService = null` (fallback `NullRajalAntrolSyncService`) dan memanggil `SyncRajalVoidedAsync` setelah `trans.Complete()` dengan `reg.JenisReg`, `reg.RegId`, `book.BookingId`, dan `request.VoidReason`.
- Unit test di `Bilreg.Test` memverifikasi:
  - Registrasi walk-in yang di-void meneruskan `Book.BookingId == "-"` sehingga `generateId` menggunakan `RegId`.
  - Registrasi dari booking yang di-void meneruskan `BookingId` sehingga `generateId` menggunakan `BookingId`.
  - Registrasi non-Rajal (`JenisReg != JenisRegEnum.RegJalan`) tidak memanggil `BatalPasien`.
  - Kegagalan Antrol tidak menggagalkan proses void dan seluruh test existing tetap lulus (`dotnet test`).

Notes:
Pastikan pemanggilan Antrol berada di luar `using (var trans = TransHelper.NewScope())`.
Implemented:
- Menambahkan dependensi opsional `IRajalAntrolSyncService? rajalAntrolSyncService = null` (fallback `new NullRajalAntrolSyncService()`) pada `RegJalanBatalHandler` dan memanggil `SyncRajalVoidedAsync(new RajalAntrolVoidContext(reg.JenisReg, reg.RegId, book.BookingId, request.VoidReason), cancellationToken)` setelah `trans.Complete()` di luar `using (var trans = TransHelper.NewScope())`.
- Menambahkan unit test di `RegJalanBatalHandlerTest` untuk void walk-in (`BookingId == "-"` → `generateId = RegId`), void booking (`generateId = BookingId`), guard non-Rajal (`JenisReg != JenisRegEnum.RegJalan` tidak memanggil `BatalPasien`), dan non-blocking saat Antrol gagal.
- Unit test `RegJalanBatalHandlerTest` & `RajalAntrolSyncServiceTest` (17/17 passed via `dotnet test --filter "FullyQualifiedName~RegJalanBatalHandlerTest|FullyQualifiedName~RajalAntrolSyncServiceTest"`).
Changed files:
- `src/bilreg/Bilreg.Application/AdmisiContext/RegFeature/UseCases/RegJalanBatalCmd.cs`
- `src/bilreg/Bilreg.Test/AdmisiContext/RegFeature/RegJalanBatalHandlerTest.cs`

---

## P3 - Frontend Walk-In Eligibility Payload

Implementation Status: IMPLEMENTED
Review Status: GO

### P3-S05

Title: Pemetaan & Pengiriman Field Opsional Antrol BPJS pada Payload `rajalWalkIn` (`c012_myhospital_web`)

Implementation Status: IMPLEMENTED
Review Status: GO

Objective:
Menambahkan field opsional `jenisKunjungan`, `noRujukanBpjs`, dan `noKartuBpjs` pada tipe payload walk-in serta memetakan data dari `eligibilityDataCurrent` dan `caraMasukDkId` saat submit `rajalWalkIn` / `rajalWalkIn/direct` di `useRegistrasiActions.ts`.

Depends On: P2-S03

Repository: c012_myhospital_web

Completion Criteria:
- Tipe payload walk-in di `src/modules/Admisi/types/registrasi.ts` memiliki properti opsional `jenisKunjungan?: number`, `noRujukanBpjs?: string`, `noKartuBpjs?: string`.
- Helper murni memetakan `eligibilityDataCurrent` + `caraMasukDkId`:
  - `kondisiPasien === 'kontrol' || kondisiPasien === 'pasca_ranap'` → `jenisKunjungan = 3`, `noRujukanBpjs = noSKDP || noRujukan || ''`.
  - `kondisiPasien === 'beda_poli'` → `jenisKunjungan = 2`, `noRujukanBpjs = noRujukan || ''`.
  - `kondisiPasien === 'baru'` & `caraMasukDkId === '1'` → `jenisKunjungan = 4`, `noRujukanBpjs = noRujukan || ''`.
  - `kondisiPasien === 'baru'` (selain `caraMasukDkId === '1'`) atau default BPJS → `jenisKunjungan = 1`, `noRujukanBpjs = noRujukan || ''`.
  - `noKartuBpjs = noPeserta || activePolisDetail?.noPolis || pesertaJaminanId || ''`.
- `useRegistrasiActions.ts` menyertakan field opsional tersebut pada mutasi `createWalkInMutation` dan `createDirectWalkInMutation` ketika `eligibilityDataCurrent` tersedia, tanpa mengubah alur IGD/Ranap/Booking.
- Unit test Vitest untuk helper pemetaan dan `useRegistrasiActions` serta typecheck lulus.

Notes:
Jangan mengubah alur `uploadSep` maupun `setDataEligibility` yang sudah berjalan setelah `regId` terbentuk.
Implemented:
- Menambahkan properti opsional `jenisKunjungan?: number`, `noRujukanBpjs?: string`, dan `noKartuBpjs?: string` pada `payloadRegisterRajalWalkInSchema` (yang juga diturunkan oleh `payloadDirectRegisterRajalWalkInSchema`) di `src/modules/Admisi/types/registrasi.ts`.
- Menambahkan helper murni `buildWalkInAntrolEligibilityPayload` di `src/modules/Admisi/composables/useRegistrasiActions.ts` yang memetakan `eligibilityDataCurrent` + `caraMasukDkId` + `activePolisDetail?.noPolis` + `pesertaJaminanId` (mengembalikan `{}` jika `eligibilityDataCurrent` undefined).
- Mengintegrasikan `buildWalkInAntrolEligibilityPayload` pada mutasi `createWalkInMutation` dan `createDirectWalkInMutation` di `useRegistrasiActions.ts` tanpa mengubah alur IGD/Ranap/Booking/`uploadSep`/`setDataEligibility`.
- Menambahkan 8 unit test Vitest pada `src/modules/Admisi/composables/__tests__/useRegistrasiActions.spec.ts` (34/34 passed via `npx vitest run src/modules/Admisi/composables/__tests__/useRegistrasiActions.spec.ts`) dan `npm run type-check` lulus (dengan `NODE_OPTIONS="--max-old-space-size=4096"`).
Changed files:
- `src/modules/Admisi/types/registrasi.ts`
- `src/modules/Admisi/composables/useRegistrasiActions.ts`
- `src/modules/Admisi/composables/__tests__/useRegistrasiActions.spec.ts`

---

# 6. Change Log

- v1.0 (2026-12-09): Rencana implementasi awal disusun dari `ADMISI-RAJAL-ANTROL-INTEGRATION-ARCHITECTURE.md` v1.0 dalam 3 fase (5 slice) lintas 2 repository (`b09-bilreg-api` dan `c012_myhospital_web`).
