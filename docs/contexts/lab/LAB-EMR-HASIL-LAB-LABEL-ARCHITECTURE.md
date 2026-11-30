---
Title: Arsitektur Generasi Label Hasil Laboratorium ke EMR (a054_emr25_api) untuk Input Non-Bridging Oware
Code: LAB-EMR-HASIL-LAB-LABEL
Artifact: ARCHITECTURE
Version: 1.0
LastUpdated: 2026-11-30
---

# 1. Overview

Arsitektur ini mendefinisikan realisasi teknis untuk fitur **Generasi Label Hasil Laboratorium ke EMR untuk Input Non-Bridging Oware** ([LAB-EMR-HASIL-LAB-LABEL-FEATURE.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/LAB-EMR-HASIL-LAB-LABEL-FEATURE.md)).

Target arsitektur menghubungkan `b09-bilreg-api` (`LabResultFeature`) dengan **`a054_emr25_api`** (`D:\Project.Aktif\_emr\a054_emr25_api` — `ChartContext.LabelAgg` dan `NotifContext`) melalui pola **transactional outbox + granular HTTP push** sehingga seluruh hasil pemeriksaan laboratorium non-Oware (Patologi Klinik `06`, Patologi Anatomi `11`, dan Mikrobiologi `22`) yang diverifikasi di MyHospital Web otomatis ter-generate menjadi label di `EMREC_Label` beserta notifikasi di `EMREC_Notif`, tanpa menyentuh `a005_emr2backend` legacy.

# 2. Architectural Basis

## Business Context

- **DOMAIN**: [lab-domain.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/lab-domain.md) — Mendefinisikan siklus hidup pemeriksaan laboratorium, validasi hasil, verifikasi medis, dan versi amandemen.
- **FEATURE**: [LAB-EMR-HASIL-LAB-LABEL-FEATURE.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/LAB-EMR-HASIL-LAB-LABEL-FEATURE.md) (`v1.1`) — Mendefinisikan *business outcome*, pemicu saat `Verified` (termasuk re-`Verified` setelah amandemen), cakupan tiga disiplin (PK, PA, Mikrobiologi), notifikasi EMR, *graceful skip* untuk pasien eksternal/non-TU, serta isolasi kegagalan.
- **RELATED FEATURE**: [OC-LAB-HASIL-LAB-FEATURE.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/OC-LAB-HASIL-LAB-FEATURE.md).

## Analysis Input

- **FEASIBILITY-ASSESSMENT**: [LAB-EMR-HASIL-LAB-LABEL-FEASIBILITY-ASSESSMENT.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/LAB-EMR-HASIL-LAB-LABEL-FEASIBILITY-ASSESSMENT.md) (`v1.2`, Status: `READY-FOR-PLANNING`, Architecture Applicability: `ARCHITECTURE-REQUIRED`).
- Seluruh keputusan penutupan celah (`GAP-001` s.d. `GAP-007` dan `OQ-001` s.d. `OQ-005`) telah berstatus `CLOSED` dan menjadi dasar langsung realisasi arsitektur ini.

# 3. Scope

## Included

1. **`b09-bilreg-api` (Producer / Outbox Side)**:
   - Pemicu enqueue outbox secara atomik di dalam transaksi `LabResultVerifyHandler` untuk hasil non-Oware (`ResultSource != ExternalLis`) yang memenuhi prasyarat EMR.
   - Tabel outbox persisten `BILRG_LabEmrLabelOutboundQueue`, domain aggregate, repository Dapper, payload builder lintas disiplin (`PK`, `PA`, `MICRO`), queue processor, HTTP gateway ke `a054_emr25_api` (`EmrOptions`), dan `BackgroundService` worker dengan mekanisme retry otomatis.
   - Guard *graceful skip* untuk order pasien eksternal (*walk-in*) atau order tanpa `BillingTindakanId` (`TU`).
2. **`a054_emr25_api` (`D:\Project.Aktif\_emr\a054_emr25_api` — Consumer / EMR Side)**:
   - Endpoint push terstruktur baru pada `LabelController`: `POST /api/Label/syncHasilLab`.
   - Command handler (`LabelSyncHasilLabCommand` + FluentValidation guard) yang memetakan disiplin ke `LabelTypeId` (`06` PK, `11` PA, `22` Mikrobiologi), membentuk konten label (`KetHtml` untuk PK; `KetJson` + `KetFile` untuk PA & Mikrobiologi yang kompatibel dengan `c001_emr2_frontend`), menyimpannya secara idempoten melalui `ILabelWriter.Save`, dan memicu notifikasi `EMREC_Notif` (`NotifTypeId = "N2"`).

## Excluded

- Modifikasi kode pada `a005_emr2backend` (legacy .NET Framework 4.x) — tidak diubah sama sekali.
- Modifikasi alur *bridging* Oware (`a046_oware_ordermiddlewareapi`) untuk hasil `ResultSource == ExternalLis`.
- Perluasan fitur *popover histori pemeriksaan* (`HasilLabController.ListHistoriPemeriksaan`) pada `a005_emr2backend` untuk hasil non-Oware (dicatat sebagai backlog terpisah sesuai `OQ-004`).
- Perubahan UI pada `c012_myhospital_web` maupun `c001_emr2_frontend` (viewer `arsipKomponen.js` dikonsumsi apa adanya dengan format `KetHtml` / `KetJson` yang kompatibel).

# 4. Technical Decisions

- **TD-01 — Transactional Outbox Pattern di `b09-bilreg-api` (Merealisasikan `GAP-001`, `OQ-001`, `OQ-003`)**:
  - Enqueue item `LabEmrLabelOutboundQueueModel` dilakukan di dalam `TransactionScope` yang sama dengan `LabResultVerifyHandler` (saat `LabOrder` & `LabResultDocument` disimpan dengan status `Verified`).
  - Pengiriman HTTP ke `a054_emr25_api` dieksekusi secara asinkron oleh `LabEmrLabelOutboundWorker` (`BackgroundService`, mengikuti pola `LabOwareOutboundWorker` dan `LabOwareQueueProcessor`) dengan *batch processing* dan *retry* otomatis hingga `MaxRetryCount` (default `5`), menjamin transaksi verifikasi klinis tidak pernah terblokir oleh gangguan jaringan/downtime EMR.
- **TD-02 — Eligibility Guard & Graceful Skip (Merealisasikan `GAP-004`, `GAP-007`, `OQ-005`)**:
  - `LabResultVerifyHandler` hanya membuat item outbox apabila seluruh syarat berikut terpenuhi:
    1. `result.ResultSource != LabResultSourceEnum.ExternalLis` (mencegah duplikasi dengan jalur Oware).
    2. `order.OrderSource != LabOrderSourceEnum.External` (pasien eksternal / walk-in di-skip).
    3. `!string.IsNullOrWhiteSpace(order.BillingTindakanId)` (order tanpa kode `TU` di-skip).
  - Kondisi tidak memenuhi syarat dianggap *graceful skip* (bukan error).
- **TD-03 — Single Unified Push Contract ke `a054_emr25_api` (Merealisasikan `GAP-002`, `GAP-003`, `OQ-002`, `OQ-003`)**:
  - `b09-bilreg-api` mengirim payload JSON terstruktur ke satu endpoint terpadu `POST /api/Label/syncHasilLab` pada `a054_emr25_api` (menggunakan `EmrOptions:BaseApiUrl` dari `Emr25Options.cs`).
  - Payload memuat metadata standar (`ReffId` = `BillingTindakanId`, `RegId` = `ExecutionRegId`, `PasienId`, `PasienName`, `OrderId`, `OrderNo`, `ResultDocumentId`, `VersionNo`, `Discipline` = `PK | PA | MICRO`, `TglJamHasil`, `DokterPerujukId`, `DokterPerujukName`, `LayananPerujukId`, `LayananPerujukName`, `VerifiedUserId`, `VerifiedUserName`, `ExpertiseNote`, `CriticalNote`) serta blok detail sesuai disiplin:
    - `PkItems[]` (untuk `PK`: departemen/grup, `TestId`, `TestName`, `ResultValue`, `Unit`, `ReferenceRange`, `Flag`, `Note`, `Method`, `ValidatorName`).
    - `PaPayload` (untuk `PA`: field naratif & patologi selaras kontrak `LabPaResultModel` Oware).
    - `MicroPayload` (untuk `MICRO`: spesimen, observasi, kultur/antibiotik, kesimpulan & saran selaras kontrak `LabMicroResultModel` Oware).
- **TD-04 — Kompatibilitas Format Render `c001_emr2_frontend` di `a054_emr25_api` (Merealisasikan `GAP-003`, `OQ-002`)**:
  - **PK (`LabelTypeId = "06"`)**: `LabelHasilLabPkModel` di `a054_emr25_api` merender `KetHtml` menggunakan struktur HTML tabel yang setara dengan `LabelBL.GenHTMLFromHasilLab` (memuat header order/TU, checkbox `Verified` tercentang, MR/Reg, pasien, ruangan, dokter lab/verifikator, dokter pengirim, no. lab/dokumen, tanggal hasil, catatan/ekspertise, dan baris parameter dengan highlight `text-danger` untuk flag abnormal/kritis `L`, `H`, `LL`, `HH`, `CR`, `*`, `**`). `KetFile = ""`, `KetJson = ""`.
  - **PA (`LabelTypeId = "11"`)**: `LabelHasilLabPaModel` menyerialisasi `KetJson` sesuai struktur JSON `LabPaResultModel` Oware dengan `KetFile = ResultDocumentId` dan `KetHtml = ""`.
  - **Mikrobiologi (`LabelTypeId = "22"`)**: `LabelHasilLabMicroSyncModel` menyerialisasi `KetJson` sesuai struktur JSON `LabMicroResultModel` Oware dengan `KetFile = ResultDocumentId` dan `KetHtml = ""` (terpisah dari `LabelHasilLabMicroModel` eksisting agar endpoint `genHasilLabMicro/{hasilLabMicroId}` tidak mengalami regresi).
- **TD-05 — Idempotensi Amandemen & Koeksistensi Hybrid (Merealisasikan `GAP-004`, `GAP-005`)**:
  - Kunci idempotensi di `EMREC_Label` adalah `(ReffId = BillingTindakanId, LabelTypeId)`.
  - `LabelSyncHasilLabHandler` menggunakan `ILabelWriter.Save(label)` yang secara atomik menjalankan `DELETE EMREC_Label WHERE ReffId = @ReffId AND LabelTypeId = @LabelTypeId` diikuti `INSERT`.
  - Baik pengiriman ulang (*retry*) maupun verifikasi ulang hasil amandemen (`VersionNo + 1`) menghasilkan satu label mutakhir tanpa duplikasi.
  - Label non-Oware yang ditulis ke `EMREC_Label` aman saat `LabelBL.GenerateFromMr` di `a005_emr2backend` dijalankan karena `GenerateFromMr` hanya menghapus label yang `ReffID`-nya muncul pada tabel legacy atau berstatus *void* di `ta_trs_tdk_umum`.
- **TD-06 — Integrasi Notifikasi EMR `EMREC_Notif` dengan Fault Isolation (Merealisasikan `GAP-006`, `OQ-004`)**:
  - Setelah `ILabelWriter.Save(label)` berhasil, `LabelSyncHasilLabHandler` membuat notifikasi melalui `NotifContext` (`INotifBuilder` + `INotifWriter`) dengan `NotifTypeId = "N2"` (`Lab Result`), `ReffId = BillingTindakanId`, penerima `DokterPerujukId` (jika tersedia dan valid), dan pesan ringkas hasil lab terverifikasi.
  - Kegagalan pembuatan notifikasi ditangani secara *fault-isolated* (dicatat di log warning, tidak membatalkan transaksi simpan label).

# 5. Component Responsibilities

| Component | Repository | Responsibility |
|---|---|---|
| `LabResultVerifyHandler` | `b09-bilreg-api` | Menjalankan verifikasi hasil lab, menerapkan guard eligibilitas (TD-02), membangun payload via `ILabEmrLabelPayloadBuilder`, dan menyimpan item outbox ke `ILabEmrLabelOutboundQueueRepo` dalam transaksi yang sama. |
| `LabEmrLabelOutboundQueueModel` | `b09-bilreg-api` | Domain aggregate antrean outbox label EMR; mengelola transisi state (`Pending` → `Processing` → `Succeeded` / `Failed`) dan penghitungan `RetryCount`. |
| `LabEmrLabelPayloadBuilder` | `b09-bilreg-api` | Memetakan `LabOrderModel` + `LabResultDocumentModel` (berdasarkan `LaboratoryServiceType`) menjadi payload JSON terstruktur sesuai kontrak TD-03. |
| `LabEmrLabelOutboundQueueDal` / `Repo` | `b09-bilreg-api` | Persistensi Dapper terhadap tabel `BILRG_LabEmrLabelOutboundQueue` (insert, update, load, `ListProcessable`). |
| `LabEmrLabelQueueProcessor` | `b09-bilreg-api` | Mengambil batch item outbox yang layak diproses, memanggil `ILabEmrLabelGateway`, dan memperbarui status `Succeeded` / `Failed`. |
| `LabEmrLabelGateway` | `b09-bilreg-api` | Adapter HTTP (RestSharp) ke `a054_emr25_api` (`POST /api/Label/syncHasilLab`) menggunakan `EmrOptions:BaseApiUrl` dengan timeout dan penanganan error terstruktur. |
| `LabEmrLabelOutboundWorker` | `b09-bilreg-api` | `BackgroundService` di `Bilreg.Api/HostedServices/` yang mengeksekusi `LabEmrLabelQueueProcessor.ProcessBatch` secara periodik. |
| `LabelController.SyncHasilLab` | `a054_emr25_api` | Endpoint HTTP `POST /api/Label/syncHasilLab` yang menerima payload dari Bilreg dan mendelegasikan ke MediatR. |
| `LabelSyncHasilLabCommand` / `Handler` | `a054_emr25_api` | Validasi payload (FluentValidation), validasi `LabelTypeId` (`06`/`11`/`22`), pengayaan data registrasi via `IGetRegService`, pemilihan builder model label per disiplin, persistensi via `ILabelWriter.Save`, dan pemicu notifikasi `NotifContext` (`N2`). |
| `LabelHasilLabPkModel` | `a054_emr25_api` | Domain model label PK (`06`) yang merender `KetHtml` setara `GenHTMLFromHasilLab` dengan HTML-encoding aman terhadap karakter khusus. |
| `LabelHasilLabPaModel` | `a054_emr25_api` | Domain model label PA (`11`) yang menyerialisasi `KetJson` setara kontrak `LabPaResultModel` Oware dan mengisi `KetFile`. |
| `LabelHasilLabMicroSyncModel` | `a054_emr25_api` | Domain model label Mikrobiologi (`22`) untuk payload Bilreg yang menyerialisasi `KetJson` setara kontrak `LabMicroResultModel` Oware dan mengisi `KetFile`. |
| `ILabelWriter` / `LabelDal` (Existing) | `a054_emr25_api` | Menjalankan *idempotent replace* (`Delete(ReffId, LabelTypeId)` + `Insert`) ke tabel `EMREC_Label`. |
| `INotifBuilder` / `INotifWriter` (Existing) | `a054_emr25_api` | Mencatat notifikasi hasil lab (`NotifTypeId = "N2"`) ke tabel `EMREC_Notif`. |

# 6. Integration Design

| Source | Target | Purpose |
|---|---|---|
| `LabResultVerifyHandler` (`b09-bilreg-api`) | `BILRG_LabEmrLabelOutboundQueue` (SQL Server) | Menulis item outbox secara atomik dalam transaksi verifikasi hasil lab non-Oware. |
| `LabEmrLabelOutboundWorker` (`b09-bilreg-api`) | `LabEmrLabelQueueProcessor` (`b09-bilreg-api`) | Memicu pemrosesan batch antrean outbox secara berkala sesuai konfigurasi interval. |
| `LabEmrLabelQueueProcessor` (`b09-bilreg-api`) | `LabEmrLabelGateway` (`b09-bilreg-api`) | Mengirim payload JSON outbox ke `a054_emr25_api` dan menerima hasil sukses/gagal. |
| `LabEmrLabelGateway` (`b09-bilreg-api`) | `POST /api/Label/syncHasilLab` (`a054_emr25_api`) | Transmisi HTTP REST terstruktur lintas layanan menggunakan `EmrOptions:BaseApiUrl`. |
| `LabelSyncHasilLabHandler` (`a054_emr25_api`) | `IGetRegService` & `ILabelTypeDal` (`a054_emr25_api`) | Memvalidasi `LabelTypeId` (`06`/`11`/`22`) dan melengkapi metadata kunjungan/pasien. |
| `LabelSyncHasilLabHandler` (`a054_emr25_api`) | `ILabelWriter` (`a054_emr25_api`) | Menyimpan/mengganti label hasil lab secara idempoten pada `EMREC_Label`. |
| `LabelSyncHasilLabHandler` (`a054_emr25_api`) | `INotifBuilder` / `INotifWriter` (`a054_emr25_api`) | Mencatat notifikasi hasil lab (`NotifTypeId = "N2"`) pada `EMREC_Notif` secara *fault-isolated*. |

# 7. Data Ownership

| Data | Owner |
|---|---|
| Dokumen & Rincian Hasil Lab (`BILRG_LabResultDocument`, `BILRG_LabResultItem`) | `b09-bilreg-api` (`LabResultFeature`) |
| Antrean Outbound Label EMR (`BILRG_LabEmrLabelOutboundQueue`) | `b09-bilreg-api` (`LabResultFeature` / `LabEmrLabelFeature`) |
| Label Lini Masa & Arsip EMR (`EMREC_Label`) | `a054_emr25_api` (`ChartContext.LabelAgg`) *(shared operational table dengan EMR 2.0)* |
| Notifikasi Klinis EMR (`EMREC_Notif`) | `a054_emr25_api` (`NotifContext.NotifAgg`) *(shared operational table dengan EMR 2.0)* |

# 8. Database Design

## New Tables

| Table | Purpose |
|---|---|
| `BILRG_LabEmrLabelOutboundQueue` | Menyimpan antrean outbox pengiriman label hasil lab non-Oware dari `b09-bilreg-api` ke `a054_emr25_api`, mencakup referensi order, dokumen hasil, nomor versi, `BillingTindakanId`, jenis disiplin, status pengiriman, jumlah retry, payload JSON, stempel waktu, dan pesan error terakhir. |

## Modified Tables

| Table | Change |
|---|---|
| *(Tidak ada)* | Tabel `EMREC_Label`, `EMREC_Notif`, `BILRG_LabResultDocument`, dan `BILRG_LabResultItem` tidak memerlukan perubahan skema. |

## Relationships

- `BILRG_LabEmrLabelOutboundQueue.OrderId` → mereferensikan `BILRG_LabOrder.OrderId` (logis, satu order dapat memiliki beberapa entri outbox historis ketika terjadi amandemen versi hasil).
- `BILRG_LabEmrLabelOutboundQueue.ResultDocumentId` → mereferensikan `BILRG_LabResultDocument.ResultDocumentId`.
- `EMREC_Label.ReffId` (saat `LabelTypeId IN ('06', '11', '22')`) → berkorelasi dengan `BILRG_LabOrder.BillingTindakanId` (`ta_trs_tdk_umum.fs_kd_trs`).

## Migration Considerations

- Skrip DDL pembuatan tabel `BILRG_LabEmrLabelOutboundQueue` (beserta indeks untuk query `ListProcessable` pada `(Status, RetryCount, CreatedAt)`) ditambahkan ke proyek SQL `b09-bilreg-api` (`Bilreg.SqlDb`).
- Tidak diperlukan migrasi data (*backfill*) historis secara otomatis saat deployment; fitur berlaku untuk seluruh hasil lab non-Oware yang diverifikasi sejak rilis diaktifkan.
- Rollout aman karena `LabEmrLabelOutboundWorker` dapat dikendalikan melalui flag konfigurasi (`WorkerEnabled`) pada `appsettings.json` dan `a054_emr25_api` dapat di-deploy terlebih dahulu sebelum worker diaktifkan di `b09-bilreg-api`.

# 9. Cross-Cutting Concerns

- **Fault Isolation & Resiliency**: Kegagalan HTTP ke `a054_emr25_api` tidak pernah menggagalkan `LabResultVerifyCmd`; item outbox ditandai `Failed` dengan inkremen `RetryCount` dan dicoba ulang pada siklus worker berikutnya hingga `MaxRetryCount`.
- **Idempotency**: Pengiriman ulang (karena timeout/retry) maupun amandemen versi hasil tidak pernah menciptakan label duplikat karena `ILabelWriter.Save` mengganti label berbasis `(ReffId, LabelTypeId)`.
- **Security & HTML Safety**: Pada `LabelHasilLabPkModel` di `a054_emr25_api`, seluruh nilai string dari payload (nama pasien, nama tes, hasil, catatan, kesimpulan) wajib di-encode (`WebUtility.HtmlEncode`) sebelum disisipkan ke `KetHtml` untuk mencegah injeksi HTML/XSS pada viewer `c001_emr2_frontend`.
- **Logging & Observability**: `LabEmrLabelOutboundWorker` dan `LabEmrLabelGateway` mencatat log terstruktur untuk kegagalan pengiriman (`QueueId`, `OrderId`, `BillingTindakanId`, status HTTP, error message); `LabelSyncHasilLabHandler` mencatat log warning jika pembuatan notifikasi `EMREC_Notif` gagal.
- **Concurrency**: `LabEmrLabelQueueProcessor` menandai item menjadi `Processing` sebelum pemanggilan HTTP agar tidak diproses ganda secara bersamaan.

# 10. Implementation Constraints

1. **Dapper & Explicit SQL Only**: Baik `b09-bilreg-api` maupun `a054_emr25_api` wajib menggunakan Dapper + SQL eksplisit (tanpa Entity Framework), mengikuti standar `ENGINEERING.md` dan `DATABASE.md` masing-masing repositori.
2. **Zero Legacy Modification**: Tidak boleh ada perubahan kode pada `a005_emr2backend` maupun `a046_oware_ordermiddlewareapi`.
3. **Existing API Compatibility**: Endpoint `a054_emr25_api` yang sudah ada (`genLabelFromExternalSource`, `genHasilLabMicro/{hasilLabMicroId}`, `genFromAssesmentEmr1`, `genFromFileUploadEmr1`) tidak boleh mengalami breaking change.
4. **Repository Assignment**:
   - Perubahan sisi Bilreg dilakukan pada `D:\Project.Aktif\_hospital_web\b09-bilreg-api`.
   - Perubahan sisi EMR dilakukan pada `D:\Project.Aktif\_emr\a054_emr25_api`.
5. **Configuration-Driven Worker**: `LabEmrLabelOutboundWorker` wajib mendukung konfigurasi `WorkerEnabled`, `IntervalSeconds`, dan `MaxRetryCount` pada opsi `Emr` / `EmrLabelOutbound` agar mudah diuji dan dikendalikan di lingkungan produksi.

# 11. Acceptance Conditions

1. `LabResultVerifyHandler` di `b09-bilreg-api` mengantrekan item `BILRG_LabEmrLabelOutboundQueue` secara atomik untuk hasil non-Oware (`ResultSource != ExternalLis`) yang bukan pasien eksternal dan memiliki `BillingTindakanId`, serta melakukan *graceful skip* untuk hasil Oware (`ExternalLis`), pasien eksternal, atau order tanpa `BillingTindakanId`.
2. `LabEmrLabelOutboundWorker` + `LabEmrLabelQueueProcessor` + `LabEmrLabelGateway` memproses antrean secara asinkron, menandai `Succeeded` saat `a054_emr25_api` mengembalikan HTTP 2xx, dan melakukan retry otomatis saat terjadi kegagalan tanpa memblokir verifikasi hasil lab.
3. `POST /api/Label/syncHasilLab` pada `a054_emr25_api` menghasilkan label yang valid di `EMREC_Label` untuk ketiga disiplin:
   - `PK` → `LabelTypeId = "06"` dengan `KetHtml` ter-render lengkap (termasuk status verified & highlight abnormal/kritis) dan HTML-encoded.
   - `PA` → `LabelTypeId = "11"` dengan `KetJson` kompatibel Oware `LabPaResultModel` dan `KetFile = ResultDocumentId`.
   - `MICRO` → `LabelTypeId = "22"` dengan `KetJson` kompatibel Oware `LabMicroResultModel` dan `KetFile = ResultDocumentId`.
4. Pengiriman berulang (*retry*) maupun verifikasi ulang hasil amandemen (`VersionNo + 1`) memperbarui label eksisting secara idempoten pada `(ReffId = BillingTindakanId, LabelTypeId)` tanpa duplikasi.
5. `LabelSyncHasilLabHandler` mencatat notifikasi `NotifTypeId = "N2"` ke `EMREC_Notif` saat label tersimpan, dan kegagalan notifikasi tidak menggagalkan penyimpanan label.
6. Seluruh unit test pada kedua repositori (`b09-bilreg-api` dan `a054_emr25_api`) lulus tanpa regresi pada alur eksisting.
