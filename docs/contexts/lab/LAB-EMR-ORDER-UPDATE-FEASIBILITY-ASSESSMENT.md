---
Title: Feasibility Assessment Sinkronisasi Perubahan Item Order Lab EMR ke Bilreg
Code: LAB-EMR-ORDER-UPDATE
Artifact: FEASIBILITY-ASSESSMENT
Version: 1.0
LastUpdated: 2026-12-04
Status: READY-FOR-PLANNING
---

# 1. Request Summary

Penilaian kelayakan teknis terhadap permintaan perubahan `ISSUE-LAB-EMR-ORDER-UPDATE-001`: memastikan perubahan item pemeriksaan laboratorium (serta urgensi dan catatan klinis) yang dilakukan dokter saat mengedit dan menyimpan ulang Medical Chart di EMR (`c001_emr2_frontend`) tersinkronisasi dengan benar ke order laboratorium di Bilreg (`b09-bilreg-api`), sehingga saat diproses/charge ke OWARE (`a046_oware_ordermiddlewareapi`) data item pemeriksaan sudah sesuai dengan revisi terbaru.

Referenced artifacts:
- ISSUE: [LAB-EMR-ORDER-UPDATE-ISSUE.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/LAB-EMR-ORDER-UPDATE-ISSUE.md)
- DOMAIN: [lab-domain.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/lab-domain.md)
- FEATURE: [OC-LAB-ORDER-LAB-FEATURE.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/OC-LAB-ORDER-LAB-FEATURE.md)
- PRIOR ARCHITECTURE: [LAB-EMR-ORDER-INTEGRATION-ARCHITECTURE.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/LAB-EMR-ORDER-INTEGRATION-ARCHITECTURE.md)

## Objective

1. Mengidentifikasi penyebab teknis mengapa perubahan item lab pada `Chart/Update` di EMR belum terpropagasi ke Bilreg dan OWARE pada jalur `order_lab_to_bilreg: true`.
2. Mengevaluasi kesenjangan (*gaps*), pertanyaan terbuka (*open questions*), dan risiko pada `LabOrderCreateFromEmrHandler`, `LabOrderModel`, serta interaksi dengan EMR (`chartNote.js`) dan OWARE.
3. Menetapkan keputusan penutupan celah (*Gap Closure Decisions*) dan menentukan apakah perubahan memerlukan pembaruan arsitektur (`Architecture Applicability`).

---

# 2. Current State

## Existing Behavior

1. **EMR Frontend (`c001_emr2_frontend`)**:
   - Pada [`chartNote.js`](file:///D:/Project.Aktif/_emr/c001_emr2_frontend/assets/js/MedicalChart/chartNote.js#L3303-L3310), baik untuk `Chart/Add` maupun `Chart/Update`, apabila `ListOrder` memiliki item `OrderTypeID == "LB"` dan `config.medicalChart.order_lab_to_bilreg == true`, frontend selalu memanggil `sendOrderLabToBilreg(result)` menuju `POST /api/LabContext/LabOrderFeature/fromEmr` dengan `emrOrderId = ChartOrderId`.
   - Pada [`orderLab.js`](file:///D:/Project.Aktif/_emr/c001_emr2_frontend/assets/js/MedicalChart/orderLab.js#L510-L525), modal order lab mengunci edit apabila `orderStatus >= 3` (`SampleCollected`), namun mengizinkan dokter mengubah item apabila `orderStatus` masih `1` (`Ordered`) atau `2` (`Deferred`).
2. **Bilreg Backend (`b09-bilreg-api`)**:
   - [`LabOrderCreateFromEmrHandler`](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/src/bilreg/Bilreg.Application/LabContext/LabOrderFeature/UseCases/LabOrderCreateFromEmrCmd.cs#L84-L118) melakukan pengecekan idempotensi di awal `Handle(...)` melalui `_labOrderRepo.LoadByEmrOrderId(request.EmrOrderId)` dan `_labOrderRepo.ListByEmrOrderIdPrefix(request.EmrOrderId)`. Jika ditemukan order eksisting, handler langsung mengembalikan respons order eksisting tanpa me-resolve item baru atau memperbarui entity.
   - [`LabOrderModel.UpdateItems(...)`](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/src/bilreg/Bilreg.Domain/LabContext/LabOrderFeature/LabOrderModel.cs#L421-L460) sudah tersedia dan menjaga invariant bahwa update hanya diperbolehkan ketika `LabOrderStatus == LabOrderStatusEnum.Ordered`.
   - [`LabOrderUpdateHandler`](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/src/bilreg/Bilreg.Application/LabContext/LabOrderFeature/UseCases/LabOrderUpdateCmd.cs#L57-L89) menjalankan deteksi duplikat 24 jam (`EX-05`) dengan mengecualikan `OrderId` dari order yang sedang diedit (`a.OrderId != order.OrderId`).
3. **OWARE Middleware (`a046_oware_ordermiddlewareapi`)**:
   - Pengiriman order ke OWARE dipicu oleh `LabOrderChargeHandler` di Bilreg (status `Charged`) melalui `LabOwareOutboundQueueModel`.
   - [`CreateOrderLabFromBilregHandler`](file:///D:/Project.Aktif/_hospital_web/a046_oware_ordermiddlewareapi/Oware.Application/UseCases/Commands/CreateOrderLabFromBilregCommand.cs#L71-L83) mengabaikan pengiriman ulang secara idempoten apabila `OrderId` di OWARE sudah berstatus `InProgress` atau sudah memiliki `VendorReffId`.

## Existing Constraints

1. **Invariant Siklus Hidup LWF**: Sesuai [OC-LAB-ORDER-LAB-FEATURE.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/OC-LAB-ORDER-LAB-FEATURE.md), order yang spesimennya telah diambil (`>= SampleCollected`) atau telah ditagihkan (`Charged`) dan diteruskan ke LIS/OWARE tidak boleh dimodifikasi itemnya secara diam-diam.
2. **Idempotensi Edit Non-Lab di EMR**: Ketika dokter hanya mengedit teks SOAP di EMR dan menekan Simpan (`Chart/Update`), `chartNote.js` tetap memanggil `fromEmr`. Pemanggilan ulang dengan payload yang sama tidak boleh gagal.
3. **Pemisahan Order Berdasarkan `ServiceType`**: `LabOrderCreateFromEmrHandler` memecah order campuran (misal PK dan PA/Mikro) menjadi sub-order dengan format `EmrOrderId-{suffix}` (`ListByEmrOrderIdPrefix`).

---

# 3. Gap Analysis

| ID | Severity | Status | Gap |
|---|---|---|---|
| **GAP-001** | CRITICAL | CLOSED | **Idempotensi `fromEmr` Mengabaikan Perubahan Item**: `LabOrderCreateFromEmrHandler` langsung melakukan *early return* ketika `EmrOrderId` sudah ada, sehingga perubahan `Items`, `Urgency`, atau `ClinicalNote` dari `Chart/Update` EMR tidak pernah tersimpan ke Bilreg. |
| **GAP-002** | MAJOR | CLOSED | **Tidak Ada Pembedaan Antara Retry Identik vs Perubahan Item pada Order `>= SampleCollected`**: Jika `fromEmr` diubah menjadi update buta, edit teks SOAP biasa pada chart yang order lab-nya sudah `SampleCollected`/`Charged` berisiko gagal; sebaliknya jika diabaikan diam-diam, dokter tidak tahu perubahan item ditolak. |
| **GAP-003** | MAJOR | CLOSED | **Penanganan Perubahan `ServiceType` (Split Order) Saat Update**: Ketika order awal hanya 1 `ServiceType` (atau sudah ter-split `EmrOrderId-{suffix}`) lalu dokter menambah atau menghapus item lintas `ServiceType` saat masih `Ordered`, `LabOrderCreateFromEmrHandler` belum memiliki mekanisme sinkronisasi sub-order per `ServiceType`. |
| **GAP-004** | MINOR | CLOSED | **Risiko False-Positive Duplikat 24 Jam (`EX-05`) Saat Update**: Jika `fromEmr` melakukan update item pada order eksisting tanpa mengecualikan `OrderId` milik order yang sedang diedit, item lama yang tetap dipertahankan akan memicu warning duplikat 24 jam terhadap dirinya sendiri. |

---

# 4. Open Questions

| ID | Status | Question | Impact |
|---|---|---|---|
| **OQ-001** | CLOSED | Jalur integrasi mana yang digunakan (`order_lab_to_bilreg: true` vs legacy `oware_order_lis_without_tu: true`)? | Menentukan apakah perubahan dilakukan pada alur Bilreg LWF atau legacy OWARE. |
| **OQ-002** | CLOSED | Bagaimana aturan bisnis saat dokter mengubah item lab pada status `Ordered` vs sudah `>= SampleCollected` / `Charged` (terkirim ke OWARE)? | Menentukan batas mutability order di Bilreg dan kebutuhan re-sync ke OWARE. |
| **OQ-003** | CLOSED | Di sisi mana orkestrasi update dijalankan: di backend Bilreg (`fromEmr` melakukan upsert/sync) atau di frontend EMR (`GET byEmrOrderId` + `PATCH /{orderId}`)? | Menentukan perubahan kontrak API dan kebutuhan modifikasi di `c001_emr2_frontend`. |
| **OQ-004** | CLOSED | Bagaimana perilaku `fromEmr` jika `Chart/Update` dipanggil saat status sudah `>= SampleCollected` (apakah item sama vs item berubah)? | Menentukan validasi komparasi payload agar edit SOAP biasa tetap aman. |
| **OQ-005** | CLOSED | Bagaimana penanganan apabila saat edit di EMR dokter menambah atau menghapus item yang berbeda `ServiceType` (misal PK ditambah PA/Mikro)? | Menentukan logika sinkronisasi single-order vs split-order di `LabOrderCreateFromEmrHandler`. |

---

# 5. Assumptions

| ID | Assumption |
|---|---|
| **ASM-001** | `c001_emr2_frontend` tetap menggunakan `ChartOrderId` sebagai `EmrOrderId` yang stabil antara `Chart/Add` dan `Chart/Update`. |
| **ASM-002** | `ILabOrderRepo.SaveChanges` dan `Cancel` mendukung penyimpanan pembaruan item maupun pembatalan sub-order dalam satu `TransHelper.NewScope()`. |

---

# 6. Risks

| ID | Risk | Impact | Mitigation |
|---|---|---|---|
| **RISK-001** | Order yang sudah `Deferred` (status 2) atau `Cancelled` (status 6/8) di Bilreg menerima perubahan item dari `Chart/Update` EMR. | Inkonsistensi state order yang sudah ditunda atau dibatalkan. | Tolak perubahan item apabila status order bukan `Ordered` (`LabOrderStatus != LabOrderStatusEnum.Ordered`), dan hanya izinkan *early return* idempoten jika tidak ada perubahan item (kecuali `Cancelled` yang tetap dianggap non-aktif/tidak bisa diubah). |
| **RISK-002** | Single order (`EmrOrderId` tanpa suffix) yang kemudian ditambah `ServiceType` baru berpotensi bentrok penamaan dengan sub-order `EmrOrderId-{suffix}`. | Kegagalan lookup `LoadByEmrOrderId` vs `ListByEmrOrderIdPrefix`. | Pertahankan `EmrOrderId` order eksisting untuk `ServiceType` awalnya, dan buat sub-order baru dengan `EmrOrderId-{suffix}` untuk `ServiceType` tambahan; pastikan deteksi eksisting memeriksa gabungan `LoadByEmrOrderId` dan `ListByEmrOrderIdPrefix`. |

---

# 7. Recommendations

## Option A (Direkomendasikan): Upsert / Sync di Backend Bilreg (`LabOrderCreateFromEmrHandler`)
Menangani logika deteksi perubahan dan update langsung di dalam `LabOrderCreateFromEmrHandler` tanpa mengubah endpoint yang dipanggil oleh `c001_emr2_frontend`.

### Advantages
- Tidak memerlukan perubahan kode di `c001_emr2_frontend` (`chartNote.js` tetap memanggil `POST /fromEmr`).
- Mendukung penuh skenario split-order multi-`ServiceType` dalam satu transaksi atomik di backend.
- Menjaga idempotensi ketika tidak ada perubahan item.

### Disadvantages
- Menambah kompleksitas logika pada `LabOrderCreateFromEmrHandler`.

## Option B: Orkestrasi `GET` + `PATCH` di Frontend EMR (`chartNote.js`)
Mengubah `chartNote.js` untuk mengecek `GET byEmrOrderId` terlebih dahulu lalu memanggil `PATCH /{orderId}`.

### Advantages
- `fromEmr` tetap create-only.

### Disadvantages
- Menambah network roundtrip dari browser EMR dan tidak mendukung split-order multi-`ServiceType` secara atomik.

---

# 8. Gap Closure

## GAP-001 & OQ-001 & OQ-003
- **Status**: CLOSED
- **Decision**: Gunakan jalur Bilreg (`order_lab_to_bilreg: true`) dan tangani sinkronisasi perubahan item langsung di backend Bilreg pada `LabOrderCreateFromEmrHandler` (`POST /api/LabContext/LabOrderFeature/fromEmr`).
- **Rationale**: Menghindari perubahan pada frontend EMR legacy (`chartNote.js`) serta memungkinkan sinkronisasi atomik termasuk untuk order multi-`ServiceType`.
- **Impact**: `b09-bilreg-api` (`LabOrderCreateFromEmrCmd.cs`).
- **Architecture Impact**: Memerlukan pembaruan arsitektur target untuk `fromEmr` (semula create-only idempotent menjadi create-or-update saat `Ordered`).
- **Resolved By**: User (via `/grill-me`)
- **Resolved Date**: 2026-12-04

## GAP-002 & OQ-002 & OQ-004
- **Status**: CLOSED
- **Decision**:
  - Jika order masih berstatus `Ordered`: update item, urgensi, dan catatan klinis pada order Bilreg, sehingga saat di-charge ke OWARE sudah membawa item terbaru.
  - Jika order sudah berstatus `>= SampleCollected` (atau status selain `Ordered`): bandingkan item/urgensi/catatan klinis dengan order eksisting. Jika identik, kembalikan `200 OK` idempoten; jika ada perubahan item, tolak dengan error yang jelas agar dokter membuat order lab baru di EMR.
- **Rationale**: Mematuhi invariant LWF (order yang sudah disampling/charge ke OWARE tidak boleh diubah sepihak) sekaligus menjaga agar edit SOAP tanpa ubah lab tetap berjalan mulus.
- **Impact**: `b09-bilreg-api` (`LabOrderCreateFromEmrCmd.cs`).
- **Architecture Impact**: Menetapkan kontrak komparasi dan error response pada `fromEmr`.
- **Resolved By**: User (via `/grill-me`)
- **Resolved Date**: 2026-12-04

## GAP-003 & OQ-005
- **Status**: CLOSED
- **Decision**: Sinkronisasi perubahan dilakukan per `ServiceType` (selama seluruh order eksisting terkait masih berstatus `Ordered`): `ServiceType` yang sama di-update via `UpdateItems(...)`, `ServiceType` baru dibuatkan sub-order `EmrOrderId-{suffix}`, dan `ServiceType` yang dihapus habis dibatalkan (`Cancel`).
- **Rationale**: Menjamin konsistensi antara daftar item di EMR dan pemecahan order per instalasi/layanan lab (PK, PA, Mikrobiologi) di Bilreg.
- **Impact**: `b09-bilreg-api` (`LabOrderCreateFromEmrCmd.cs`).
- **Architecture Impact**: Menambahkan alur sinkronisasi multi-`ServiceType` pada arsitektur `LAB-EMR-ORDER-UPDATE`.
- **Resolved By**: User (via `/grill-me`)
- **Resolved Date**: 2026-12-04

## GAP-004
- **Status**: CLOSED
- **Decision**: Saat melakukan update via `fromEmr`, deteksi tes duplikat 24 jam (`EX-05`) wajib mengecualikan `OrderId` milik order/sub-order yang sedang diperbarui (konsisten dengan `LabOrderUpdateCmd`).
- **Rationale**: Mencegah false-positive `DUPLICATE_LAB_ORDER_WARNING` terhadap item yang sudah ada pada order yang sama.
- **Impact**: `b09-bilreg-api` (`LabOrderCreateFromEmrCmd.cs`).
- **Architecture Impact**: Penyelarasan aturan validasi `EX-05` pada jalur update `fromEmr`.
- **Resolved By**: User (via `/grill-me`)
- **Resolved Date**: 2026-12-04

---

# 9. Architecture Applicability & Planning Readiness

- **Architecture Applicability**: `ARCHITECTURE-REQUIRED` (mengubah perilaku kontrak `POST /api/LabContext/LabOrderFeature/fromEmr` dari create-only idempotent menjadi create-or-update dengan komparasi perubahan dan sinkronisasi multi-`ServiceType`).
- **Planning Readiness**: `READY-FOR-PLANNING`
