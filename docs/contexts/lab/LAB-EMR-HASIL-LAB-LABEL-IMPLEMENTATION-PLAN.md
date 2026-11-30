---
Title: Implementation Plan Generasi Label Hasil Laboratorium ke EMR (a054_emr25_api) untuk Input Non-Bridging Oware
Code: LAB-EMR-HASIL-LAB-LABEL
Artifact: IMPLEMENTATION-PLAN
Version: 1.0
LastUpdated: 2026-11-30
Status: COMPLETED
Execution Approval: APPROVED
---

# 1. Objective

Mengimplementasikan mekanisme generasi label hasil laboratorium non-bridging Oware dari MyHospital Web (`b09-bilreg-api`) ke sistem EMR (`a054_emr25_api` di `D:\Project.Aktif\_emr\a054_emr25_api`) secara asinkron dan idempoten untuk ketiga disiplin pemeriksaan (Patologi Klinik `06`, Patologi Anatomi `11`, dan Mikrobiologi `22`) beserta notifikasi EMR (`EMREC_Notif` tipe `N2`), tanpa mengubah kode legacy `a005_emr2backend` maupun jalur *bridging* Oware.

Planning Mode: FEATURE-PLANNING

Referenced artifacts:

- FEATURE: [LAB-EMR-HASIL-LAB-LABEL-FEATURE.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/LAB-EMR-HASIL-LAB-LABEL-FEATURE.md)
- ARCHITECTURE: [LAB-EMR-HASIL-LAB-LABEL-ARCHITECTURE.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/LAB-EMR-HASIL-LAB-LABEL-ARCHITECTURE.md)
- FEASIBILITY-ASSESSMENT: [LAB-EMR-HASIL-LAB-LABEL-FEASIBILITY-ASSESSMENT.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/LAB-EMR-HASIL-LAB-LABEL-FEASIBILITY-ASSESSMENT.md)

Architecture Applicability: ARCHITECTURE-REQUIRED

---

# 2. Planning Scope

Cakupan implementasi meliputi dua repositori .NET modern yang terpisah secara tegas per slice:

1. **`a054_emr25_api`** (`D:\Project.Aktif\_emr\a054_emr25_api`):
   - Domain model label per disiplin (`LabelHasilLabPkModel` → `06` `KetHtml`, `LabelHasilLabPaModel` → `11` `KetJson`, `LabelHasilLabMicroSyncModel` → `22` `KetJson`).
   - Endpoint terpadu `POST /api/Label/syncHasilLab`, MediatR command handler, FluentValidation guard, persistensi idempoten melalui `ILabelWriter.Save`, dan pemicu notifikasi `EMREC_Notif` (`NotifTypeId = "N2"`) secara *fault-isolated*.
2. **`b09-bilreg-api`** (`D:\Project.Aktif\_hospital_web\b09-bilreg-api`):
   - DDL tabel outbox `BILRG_LabEmrLabelOutboundQueue`, domain aggregate, dan repository Dapper.
   - Payload builder lintas disiplin (`PK`/`PA`/`MICRO`) dan HTTP gateway (RestSharp via `EmrOptions:BaseApiUrl`) ke `a054_emr25_api`.
   - Integrasi enqueue outbox atomik pada `LabResultVerifyHandler` dengan *eligibility guard* & *graceful skip* (`ResultSource != ExternalLis`, non-eksternal, `BillingTindakanId` terisi).
   - `LabEmrLabelQueueProcessor`, `LabEmrLabelOutboundWorker` (`BackgroundService`), konfigurasi opsi worker, dan registrasi DI pada `Bilreg.Api`.

Di luar cakupan: `a005_emr2backend`, `a046_oware_ordermiddlewareapi`, `c012_myhospital_web`, `c001_emr2_frontend`, dan fitur *popover histori pemeriksaan* (`ListHistoriPemeriksaan`).

---

# 3. Dependencies

External dependencies:

- Database SQL Server operasional bersama memuat tabel `EMREC_Label`, `EMREC_Notif`, `EMREC_NotifType` (memiliki `'N2'`), `EMREC_LabelType` (memiliki `'06'`, `'11'`, `'22'`), serta `BILRG_LabOrder` dan `BILRG_LabResultDocument`.
- Konektivitas HTTP internal dari `b09-bilreg-api` menuju `a054_emr25_api` melalui konfigurasi `Emr:BaseApiUrl` ([Emr25Options.cs](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/src/bilreg/Bilreg.Infrastructure/Shared/Helpers/Emr25Options.cs)).

For slice dependencies:

- `Depends On` declares implementation prerequisites.
- Dependencies reference Slice IDs only.
- Dependency satisfaction requires the referenced slice to have implementation status IMPLEMENTED.
- Dependency satisfaction does not require review status GO.
- Dependencies must represent real implementation prerequisites.

Execution Wave Summary (Dependency-Driven Parallelism):

- **Wave 1 (Paralel)**: `P1-S01` (`a054_emr25_api`), `P2-S03` (`b09-bilreg-api`), `P2-S04` (`b09-bilreg-api`)
- **Wave 2 (Paralel)**: `P1-S02` (`a054_emr25_api`, setelah `P1-S01`), `P3-S05` (`b09-bilreg-api`, setelah `P2-S03, P2-S04`), `P3-S06` (`b09-bilreg-api`, setelah `P2-S03, P2-S04`)

---

# 4. Progress Summary

Plan status values are:

- NOT-STARTED
- IN-PROGRESS
- BLOCKED
- COMPLETED

Execution Approval values are:

- PENDING
- APPROVED

Execution Approval is owned by the Architect. It is PENDING during Planning and set to APPROVED when the plan is released for execution. Execution must not begin while Execution Approval is PENDING.

COMPLETED is a plan-level status only. Set it only when every slice has implementation status IMPLEMENTED and review status GO.

Testing and test-package creation must not begin until the plan is COMPLETED. An individual slice with review status GO is not a testing entry condition.

Slice implementation status values are:

- NOT-STARTED
- IN-PROGRESS
- IMPLEMENTED
- BLOCKED

Slice review status values are:

- NOT-REVIEWED
- GO
- NO-GO

| Phase | Implementation Status | Review Status | Progress |
|---|---|---|---|
| P1 | IMPLEMENTED | GO | 2/2 |
| P2 | IMPLEMENTED | GO | 2/2 |
| P3 | IMPLEMENTED | GO | 2/2 |

---

# 5. Phases

## P1 - EMR 2.5 Consumer & Label Generation (`a054_emr25_api`)

Implementation Status: IMPLEMENTED
Review Status: GO

### P1-S01

Title: Domain Model Label Hasil Lab Lintas Disiplin (`PK` 06, `PA` 11, `MICRO` 22)

Implementation Status: IMPLEMENTED
Review Status: GO

Objective:

Menyediakan tiga domain model label turunan `AbstractLabelModel` pada `Emr25.Domain\ChartContext\LabelAgg\` yang menghasilkan format `KetHtml` (untuk PK `06`) dan `KetJson` + `KetFile` (untuk PA `11` dan Mikrobiologi `22`) yang 100% kompatibel dengan viewer `c001_emr2_frontend` (`arsipKomponen.js`) dan jalur *bridging* Oware.

Depends On: None

Repository: `D:\Project.Aktif\_emr\a054_emr25_api`

Completion Criteria:

1. `Emr25.Domain\ChartContext\LabelAgg\LabelHasilLabPkModel.cs` tersedia dengan `LabelTypeId = "06"`, `KetFile = ""`, `KetJson = ""`, dan `SerializeContent()` menghasilkan `KetHtml` tabel hasil PK setara `LabelBL.GenHTMLFromHasilLab` (header order/TU, checkbox `Verified` tercentang, MR/Reg, pasien, ruangan, dokter lab/verifikator, dokter pengirim, no. lab/dokumen, tanggal hasil, catatan/ekspertise, daftar parameter per departemen/grup dengan highlight `text-danger` untuk flag `L`, `H`, `LL`, `HH`, `CR`, `*`, `**`) dengan seluruh teks di-encode memakai `WebUtility.HtmlEncode`.
2. `Emr25.Domain\ChartContext\LabelAgg\LabelHasilLabPaModel.cs` tersedia dengan `LabelTypeId = "11"`, `KetHtml = ""`, `KetFile = ResultDocumentId`, dan `SerializeContent()` menghasilkan `KetJson` yang kompatibel dengan skema JSON `LabPaResultModel` Oware.
3. `Emr25.Domain\ChartContext\LabelAgg\LabelHasilLabMicroSyncModel.cs` tersedia dengan `LabelTypeId = "22"`, `KetHtml = ""`, `KetFile = ResultDocumentId`, dan `SerializeContent()` menghasilkan `KetJson` yang kompatibel dengan skema JSON `LabMicroResultModel` Oware tanpa mengubah `LabelHasilLabMicroModel.cs` eksisting.
4. Unit test pada `Emr25.Test` memverifikasi pembentukan `KetHtml` PK (termasuk HTML-encoding & flag abnormal/kritis), `KetJson` PA, dan `KetJson` Mikrobiologi, serta seluruh test lulus (`dotnet test`).

Notes:

Referensi arsitektur: TD-04 pada [LAB-EMR-HASIL-LAB-LABEL-ARCHITECTURE.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/LAB-EMR-HASIL-LAB-LABEL-ARCHITECTURE.md). Jangan memodifikasi `LabelHasilLabMicroModel.cs` eksisting agar endpoint `genHasilLabMicro/{hasilLabMicroId}` tetap kompatibel.

Implemented (2026-11-30):
- `D:\Project.Aktif\_emr\a054_emr25_api\Emr25.Domain\ChartContext\LabelAgg\LabelHasilLabPkModel.cs`: `LabelTypeId = "06"`, `KetFile = ""`, `KetJson = ""`, `SerializeContent()` renders `KetHtml` setara `LabelBL.GenHTMLFromHasilLab` dengan `WebUtility.HtmlEncode` dan highlight `text-danger` untuk flag `*`, `**`, `L`, `H`, `CR`, `LL`, `HH` serta catatan `KRITIS`.
- `D:\Project.Aktif\_emr\a054_emr25_api\Emr25.Domain\ChartContext\LabelAgg\LabelHasilLabPaModel.cs`: `LabelTypeId = "11"`, `KetHtml = ""`, `KetFile = ResultId`, `SerializeContent()` menyerialisasi `KetJson` sesuai kontrak Oware `LabPaResultModel` (`ResultModel` + 15 properti PA).
- `D:\Project.Aktif\_emr\a054_emr25_api\Emr25.Domain\ChartContext\LabelAgg\LabelHasilLabMicroSyncModel.cs`: `LabelTypeId = "22"`, `KetHtml = ""`, `KetFile = ResultId`, `SerializeContent()` menyerialisasi `KetJson` sesuai kontrak Oware `LabMicroResultModel` (termasuk `Observations`, `Culture`, `Isolates`, `Identifications`, `AntibioticSusceptibilities`); `LabelHasilLabMicroModel.cs` tidak dimodifikasi.
- `D:\Project.Aktif\_emr\a054_emr25_api\Emr25.Test\ChartContext\LabelAgg\LabelHasilLabModelsTest.cs`: 14 unit test (`dotnet build --no-restore -m:1` 0 error; `dotnet test Emr25.Test\Emr25.Test.csproj --no-build --filter "FullyQualifiedName~LabelHasilLabModelsTest"` 14/14 passed).

---

### P1-S02

Title: Endpoint `POST /api/Label/syncHasilLab`, Handler Idempoten & Notifikasi `EMREC_Notif`

Implementation Status: IMPLEMENTED
Review Status: GO

Objective:

Menyediakan endpoint push terstruktur `POST /api/Label/syncHasilLab` pada `a054_emr25_api` yang memvalidasi payload, memilih model label sesuai disiplin (`PK`/`PA`/`MICRO`), menyimpan secara idempoten ke `EMREC_Label` melalui `ILabelWriter.Save`, dan mencatat notifikasi `NotifTypeId = "N2"` ke `EMREC_Notif` secara *fault-isolated*.

Depends On: P1-S01

Repository: `D:\Project.Aktif\_emr\a054_emr25_api`

Completion Criteria:

1. `Emr25.Application\ChartContext\LabelAgg\UseCases\Commands\LabelSyncHasilLabCommand.cs` tersedia mencakup:
   - Kontrak command `LabelSyncHasilLabCommand` dan DTO detail (`PK`, `PA`, `MICRO`) sesuai TD-03.
   - `LabelSyncHasilLabGuard` (FluentValidation) memvalidasi `ReffId`, `RegId`, `PasienId`, `ResultDocumentId`, `Discipline` (`PK`/`PA`/`MICRO`), `TglJamHasil`, dan kelengkapan blok disiplin terkait.
   - `LabelSyncHasilLabHandler` memetakan disiplin ke `LabelTypeId` (`06`/`11`/`22`), memvalidasi `LabelTypeId` via `ILabelTypeDal`, melengkapi metadata registrasi via `IGetRegService` (dengan fallback aman dari payload), menyimpannya melalui `ILabelWriter.Save(label)` (idempoten pada `(ReffId, LabelTypeId)`), dan memicu notifikasi `NotifTypeId = "N2"` melalui `INotifBuilder` + `INotifWriter` (jika `DokterPerujukId` tersedia) secara *fault-isolated* (exception notifikasi di-log warning dan tidak menggagalkan penyimpanan label).
2. `Emr25.Api\Controllers\LabelController.cs` mengekspos `[HttpPost] [Route("syncHasilLab")]` yang mengirim `LabelSyncHasilLabCommand` via `IMediator` dan mengembalikan respons sukses (`JSendOk` / HTTP 200).
3. Unit test pada `Emr25.Test` memverifikasi: alur sukses untuk `PK`/`PA`/`MICRO`, validasi input gagal, *idempotent replace* via `ILabelWriter.Save`, pemicu notifikasi `N2`, serta *fault isolation* saat notifikasi gagal, dan seluruh test lulus (`dotnet test`).

Notes:

Referensi arsitektur: TD-03, TD-05, TD-06 pada [LAB-EMR-HASIL-LAB-LABEL-ARCHITECTURE.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/LAB-EMR-HASIL-LAB-LABEL-ARCHITECTURE.md). Pastikan endpoint eksisting di `LabelController` tidak berubah.

Implemented (2026-11-30):
- `D:\Project.Aktif\_emr\a054_emr25_api\Emr25.Application\ChartContext\LabelAgg\UseCases\Commands\LabelSyncHasilLabCommand.cs`: Kontrak `LabelSyncHasilLabCommand` + DTO detail (`PK`, `PA`, `MICRO`), `LabelSyncHasilLabGuard` (FluentValidation), dan `LabelSyncHasilLabHandler` (mapping disiplin ke `06`/`11`/`22`, validasi `ILabelTypeDal`, pengayaan `IGetRegService` dengan fallback payload, simpan idempoten via `ILabelWriter.Save`, dan notifikasi `N2` via `INotifBuilder` + `INotifWriter` secara *fault-isolated* dengan `ILogger.LogWarning`).
- `D:\Project.Aktif\_emr\a054_emr25_api\Emr25.Api\Controllers\LabelController.cs`: Menambahkan `[HttpPost] [Route("syncHasilLab")]` (`Ok(new JSendOk(result))`) tanpa mengubah endpoint eksisting.
- `D:\Project.Aktif\_emr\a054_emr25_api\Emr25.Test\ChartContext\LabelAgg\LabelSyncHasilLabHandlerTest.cs`: 18 unit test (`dotnet build --no-restore -m:1` 0 error; `dotnet test Emr25.Test\Emr25.Test.csproj --no-build --filter "FullyQualifiedName~LabelSyncHasilLabHandlerTest"` 18/18 passed).

---

## P2 - Bilreg Outbox Foundation & Gateway (`b09-bilreg-api`)

Implementation Status: IMPLEMENTED
Review Status: GO

### P2-S03

Title: DDL Tabel Outbox, Domain Aggregate & Repository Dapper `BILRG_LabEmrLabelOutboundQueue`

Implementation Status: IMPLEMENTED
Review Status: GO

Objective:

Menyediakan fondasi persistensi outbox pada `b09-bilreg-api` untuk menyimpan dan melacak status pengiriman label hasil laboratorium non-Oware ke `a054_emr25_api`.

Depends On: None

Repository: `D:\Project.Aktif\_hospital_web\b09-bilreg-api`

Completion Criteria:

1. Skrip DDL `src\bilreg\Bilreg.SqlDb\LabContext\LabResultFeature\BILRG_LabEmrLabelOutboundQueue.sql` tersedia (beserta primary key `QueueId` dan indeks untuk query `ListProcessable` pada `(Status, RetryCount, CreatedAt)`).
2. Domain aggregate pada `src\bilreg\Bilreg.Domain\LabContext\LabResultFeature\`:
   - `ILabEmrLabelOutboundQueueKey.cs`
   - `LabEmrLabelOutboundQueueModel.cs` (state `Pending`, `Processing`, `Succeeded`, `Failed`; metode `Create`, `MarkProcessing`, `MarkSucceeded`, `MarkFailed` dengan inkremen `RetryCount` dan pencatatan `LastError`).
3. Interface `ILabEmrLabelOutboundQueueRepo.cs` pada `Bilreg.Application\LabContext\LabResultFeature\` dan implementasi Dapper (`LabEmrLabelOutboundQueueDto.cs`, `LabEmrLabelOutboundQueueDal.cs`, `LabEmrLabelOutboundQueueRepo.cs`) pada `Bilreg.Infrastructure\LabContext\LabResultFeature\` menggunakan SQL eksplisit (tanpa EF).
4. Unit test `LabEmrLabelOutboundQueueModelTest.cs` pada `Bilreg.Test\LabContext\LabResultFeature\` memverifikasi seluruh transisi state & retry counter dan lulus (`dotnet test`).

Notes:

Ikuti pola `LabOwareOutboundQueueModel` / `LabOwareOutboundQueueDal` / `BILRG_LabOwareOutboundQueue.sql` yang sudah ada di `b09-bilreg-api`. Implemented: DDL `BILRG_LabEmrLabelOutboundQueue` (+ registered in `Bilreg.SqlDb.sqlproj`) with PK `QueueId` and index `IX_BILRG_LabEmrLabelOutboundQueue_Processable` on `(Status, RetryCount, CreatedAt)`, domain key/model (`LabEmrLabelQueueStatusEnum`: `Pending`, `Processing`, `Succeeded`, `Failed`; `Create`, `Rehydrate`, `MarkProcessing`, `MarkSucceeded`, `MarkFailed`), `ILabEmrLabelOutboundQueueRepo`, Dapper DTO/DAL/Repo (`ListProcessable` default `maxRetryCount = 5`), and `LabEmrLabelOutboundQueueModelTest` (16/16 passed).

---

### P2-S04

Title: Payload Builder Lintas Disiplin (`PK`/`PA`/`MICRO`) & HTTP Gateway ke `a054_emr25_api`

Implementation Status: IMPLEMENTED
Review Status: GO

Objective:

Menyediakan pemetaan data hasil laboratorium `b09-bilreg-api` menjadi kontrak JSON `syncHasilLab` lintas disiplin dan adapter HTTP client RestSharp yang berkomunikasi dengan `a054_emr25_api` secara *fault-isolated*.

Depends On: None

Repository: `D:\Project.Aktif\_hospital_web\b09-bilreg-api`

Completion Criteria:

1. Kontrak DTO payload & interface pada `Bilreg.Application\LabContext\LabResultFeature\`:
   - `LabEmrLabelSyncPayload.cs` (selaras TD-03: metadata order/hasil + `PkItems`, `PaPayload`, `MicroPayload`).
   - `ILabEmrLabelPayloadBuilder.cs` & `LabEmrLabelPayloadBuilder.cs` yang memetakan `LabOrderModel` + `LabResultDocumentModel` berdasarkan `LaboratoryServiceType` (`ClinicalPathology` → `PK`, `AnatomicalPathology` → `PA`, `Microbiology` → `MICRO`) termasuk nilai, satuan, rujukan, flag, catatan ekspertise/kritis, dan verifikator.
   - `ILabEmrLabelGateway.cs` (mengembalikan hasil terstruktur `Success` + `ErrorMessage`).
2. Implementasi `LabEmrLabelGateway.cs` pada `Bilreg.Infrastructure\LabContext\LabResultFeature\` menggunakan RestSharp (`IRestClientFactory` + `IOptions<EmrOptions>` dari `Emr25Options.cs`) memanggil `POST /api/Label/syncHasilLab` dengan timeout eksplisit, fail-closed jika `BaseApiUrl` kosong, dan menangkap seluruh exception transport/HTTP menjadi hasil gagal terstruktur.
3. Unit test pada `Bilreg.Test\LabContext\LabResultFeature\` memverifikasi pemetaan payload untuk `PK`, `PA`, dan `MICRO` serta perilaku gateway (sukses HTTP 2xx, HTTP non-2xx, konfigurasi kosong, exception jaringan) dan lulus (`dotnet test`).

Notes:

Kontrak JSON harus identik dengan DTO yang dikonsumsi `P1-S02` pada `a054_emr25_api` sesuai TD-03 pada [LAB-EMR-HASIL-LAB-LABEL-ARCHITECTURE.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/LAB-EMR-HASIL-LAB-LABEL-ARCHITECTURE.md). Implemented: `LabEmrLabelSyncPayload` (metadata + `PkItems`, `PaPayload`, `MicroPayload`), `ILabEmrLabelPayloadBuilder`/`LabEmrLabelPayloadBuilder` (`PK`/`PA`/`MICRO` mapping & JSON serialization), `ILabEmrLabelGateway`/`LabEmrLabelGateway` (RestSharp `POST api/Label/syncHasilLab` via `IOptions<EmrOptions>` + `IRestClientFactory`, 10s timeout, fail-closed on empty `BaseApiUrl`, exception absorption), plus `LabEmrLabelPayloadBuilderTest` & `LabEmrLabelGatewayTest` (16/16 passed, 0 warnings/errors).

---

## P3 - Bilreg Verify Trigger, Queue Processor, Worker & DI Wiring (`b09-bilreg-api`)

Implementation Status: IMPLEMENTED
Review Status: GO

### P3-S05

Title: Integrasi Enqueue Outbox pada `LabResultVerifyHandler` (Eligibility Guard & Graceful Skip)

Implementation Status: IMPLEMENTED
Review Status: GO

Objective:

Menghubungkan alur verifikasi hasil laboratorium di `b09-bilreg-api` (`LabResultVerifyHandler`) agar secara atomik mengantrekan item ke `BILRG_LabEmrLabelOutboundQueue` untuk hasil non-Oware yang memenuhi syarat EMR, serta menerapkan *graceful skip* untuk hasil Oware, pasien eksternal, atau order tanpa `BillingTindakanId`.

Depends On: P2-S03, P2-S04

Repository: `D:\Project.Aktif\_hospital_web\b09-bilreg-api`

Completion Criteria:

1. `Bilreg.Application\LabContext\LabResultFeature\UseCases\LabResultVerifyCmd.cs` diperbarui untuk menerima dependensi opsional/DI `ILabEmrLabelOutboundQueueRepo` dan `ILabEmrLabelPayloadBuilder` tanpa mematahkan konstruktor uji eksisting.
2. Di dalam `TransactionScope` yang sama dengan penyimpanan `order` dan `result`, handler mengevaluasi guard TD-02:
   - Jika `result.ResultSource != LabResultSourceEnum.ExternalLis` DAN `order.OrderSource != LabOrderSourceEnum.External` DAN `!string.IsNullOrWhiteSpace(order.BillingTindakanId)`: membangun payload via `ILabEmrLabelPayloadBuilder` dan menyimpan `LabEmrLabelOutboundQueueModel` baru melalui `ILabEmrLabelOutboundQueueRepo.SaveChanges`.
   - Jika salah satu syarat tidak terpenuhi (hasil `ExternalLis`, pasien eksternal, atau `BillingTindakanId` kosong): melakukan *graceful skip* tanpa melempar exception.
3. `Bilreg.Test\LabContext\LabResultFeature\LabResultVerifyHandlerTest.cs` diperbarui dan lulus (`dotnet test`) mencakup verifikasi: enqueue sukses (PK, PA, Micro, dan re-verify setelah amandemen) serta *graceful skip* untuk `ExternalLis`, `OrderSource.External`, dan `BillingTindakanId` kosong.

Notes:

Pastikan transaksi verifikasi tidak pernah melakukan panggilan HTTP langsung ke EMR; seluruh pengiriman tetap melalui outbox. Implemented (2026-11-30): `LabResultVerifyHandler` (`Bilreg.Application\LabContext\LabResultFeature\UseCases\LabResultVerifyCmd.cs`) diperbarui dengan konstruktor 5-parameter DI (`ILabEmrLabelOutboundQueueRepo?`, `ILabEmrLabelPayloadBuilder?`) sambil mempertahankan konstruktor 2-parameter & 3-parameter eksisting, serta mengevaluasi guard TD-02 (`ResultSource != LabResultSourceEnum.ExternalLis && OrderSource != LabOrderSourceEnum.ExternalPatient && !string.IsNullOrWhiteSpace(BillingTindakanId)`) dan mengantrekan `LabEmrLabelOutboundQueueModel.Create(...)` di dalam `TransactionScope` yang sama tanpa panggilan HTTP langsung. `LabResultVerifyHandlerTest` (`Bilreg.Test\LabContext\LabResultFeature\LabResultVerifyHandlerTest.cs`) diperbarui dan lulus (`dotnet build -m:1` 0 error; `dotnet test --no-build --filter LabResultVerifyHandlerTest` 15/15 passed) untuk PK, PA, MICRO, re-verify pasca-amandemen, dan *graceful skip* (`ExternalLis`, `ExternalPatient`, `BillingTindakanId` kosong).

---

### P3-S06

Title: `LabEmrLabelQueueProcessor`, `LabEmrLabelOutboundWorker` & Registrasi DI di `Bilreg.Api`

Implementation Status: IMPLEMENTED
Review Status: GO

Objective:

Menyediakan pemroses antrean outbox, background worker periodik dengan retry otomatis, konfigurasi opsi worker, dan registrasi DI lengkap pada `Bilreg.Api`.

Depends On: P2-S03, P2-S04

Repository: `D:\Project.Aktif\_hospital_web\b09-bilreg-api`

Completion Criteria:

1. `Bilreg.Application\LabContext\LabResultFeature\LabEmrLabelQueueProcessor.cs` tersedia dengan metode `ProcessOne` (mark `Processing` → panggil `ILabEmrLabelGateway.Send` → mark `Succeeded` atau `Failed`) dan `ProcessBatch(batchSize, maxRetryCount)` yang mengembalikan ringkasan batch.
2. Opsi konfigurasi `LabEmrLabelOutboundOptions` (`WorkerEnabled`, `IntervalSeconds`, `MaxRetryCount`, `BatchSize`) tersedia dan terikat pada `appsettings.json` / `Bilreg.Api\Configurations\InfrastructureService.cs`.
3. `Bilreg.Api\HostedServices\LabEmrLabelOutboundWorker.cs` (`BackgroundService`) tersedia mengikuti pola `LabOwareOutboundWorker`, memproses batch secara periodik saat `WorkerEnabled == true` dengan *exception handling* dan *structured logging* agar tidak menghentikan host.
4. Seluruh layanan baru (`ILabEmrLabelOutboundQueueDal`, `ILabEmrLabelOutboundQueueRepo`, `ILabEmrLabelPayloadBuilder`, `ILabEmrLabelGateway`, `LabEmrLabelQueueProcessor`, dan `AddHostedService<LabEmrLabelOutboundWorker>()`) terdaftar pada `Bilreg.Api\Configurations\InfrastructureService.cs`.
5. Unit test pada `Bilreg.Test\LabContext\LabResultFeature\` memverifikasi `LabEmrLabelQueueProcessor` (sukses, gagal + retry increment, batch processing) serta `LabEmrLabelOutboundWorker` (skip saat `WorkerEnabled == false`, isolasi exception), dan solusi `b09-bilreg-api` lulus build & targeted test (`dotnet test`).

Notes:

Ikuti pola `LabOwareQueueProcessor` dan `LabOwareOutboundWorker` pada `Bilreg.Api\HostedServices\LabOwareOutboundWorker.cs` dan `Bilreg.Api\Configurations\InfrastructureService.cs`. Implemented: `LabEmrLabelQueueProcessor` (`ProcessOne`, `ProcessBatch`, `Processing` -> `ILabEmrLabelGateway.SyncHasilLab` -> `Succeeded`/`Failed` with structured warning log), `LabEmrLabelOutboundOptions` (`EmrLabelOutbound` section in `appsettings.json` & bound in `InfrastructureService`), `LabEmrLabelOutboundWorker` (`BackgroundService` with `ProcessBatchOnce`, `WorkerEnabled` guard, exception isolation, and structured logging), full DI registration in `InfrastructureService.cs`, plus `LabEmrLabelQueueProcessorTest` (8 tests) and `LabEmrLabelOutboundWorkerTest` (6 tests) — 14/14 passed. Remediated `F-P3-S06-01` (2026-11-30): updated `LabEmrLabelQueueProcessorTest.ProcessBatch_MixedOutcomes_ReturnsAccurateSummary` to construct `q1`, `q2`, and `q3` via `LabEmrLabelOutboundQueueModel.Rehydrate(...)` with deterministic distinct IDs (`LEQ-BATCH-1`, `LEQ-BATCH-2`, `LEQ-BATCH-3`), eliminating `NunaId.New("LEQ")` collision flakiness; `dotnet build Bilreg.Test\Bilreg.Test.csproj --no-restore -m:1 /p:UseSharedCompilation=false` (0 errors) and targeted tests (`LabEmrLabelQueueProcessorTest|LabEmrLabelOutboundWorkerTest`) passed 5/5 consecutive runs (14/14 each run).

---

# 6. Change Log

- v1.0 (2026-11-30): Rencana implementasi awal disusun berdasarkan `LAB-EMR-HASIL-LAB-LABEL-ARCHITECTURE.md` v1.0 dengan 3 fase dan 6 slice lintas repositori (`a054_emr25_api` dan `b09-bilreg-api`). Gate `Execution Approval: APPROVED` diberikan oleh `ica-architect` pada 2026-11-30; struktur plan kini bersifat *immutable* dan siap dieksekusi oleh `ica-developer`.
