---
Title: Target Architecture - Sinkronisasi Perubahan Item Order Lab EMR ke Bilreg (`fromEmr`)
Code: LAB-EMR-ORDER-UPDATE
Artifact: ARCHITECTURE
Version: 1.0
LastUpdated: 2026-12-04
---

# 1. Overview

Arsitektur ini mendefinisikan realisasi teknis target untuk pembaruan alur `POST /api/LabContext/LabOrderFeature/fromEmr` pada `b09-bilreg-api` ([`LabOrderCreateFromEmrCmd.cs`](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/src/bilreg/Bilreg.Application/LabContext/LabOrderFeature/UseCases/LabOrderCreateFromEmrCmd.cs)) agar mampu mendeteksi dan menyinkronkan perubahan item pemeriksaan laboratorium, urgensi, dan catatan klinis ketika dokter menyimpan ulang Medical Chart (`Chart/Update`) di EMR (`c001_emr2_frontend`).

Referenced FEATURE:
- [OC-LAB-ORDER-LAB-FEATURE.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/OC-LAB-ORDER-LAB-FEATURE.md)

Originating ISSUE:
- [LAB-EMR-ORDER-UPDATE-ISSUE.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/LAB-EMR-ORDER-UPDATE-ISSUE.md)

Related Base Architecture:
- [LAB-EMR-ORDER-INTEGRATION-ARCHITECTURE.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/LAB-EMR-ORDER-INTEGRATION-ARCHITECTURE.md)

---

# 2. Architectural Basis

## Business Context

Sesuai [OC-LAB-ORDER-LAB-FEATURE.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/OC-LAB-ORDER-LAB-FEATURE.md) dan [lab-domain.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/lab-domain.md):
- Selama order laboratorium belum diambil spesimennya (`LabOrderStatus == Ordered`), daftar pemeriksaan, urgensi, dan catatan klinis masih dapat direvisi oleh DPJP.
- Setelah spesimen diambil atau order ditagihkan (`LabOrderStatus >= SampleCollected` / `Charged`) dan diteruskan ke LIS/OWARE, item pemeriksaan pada order tersebut bersifat final (*immutable*). Penambahan pemeriksaan baru harus dibuat melalui order laboratorium baru.

## Analysis Input

Mengonsumsi keputusan gap-closure pada [LAB-EMR-ORDER-UPDATE-FEASIBILITY-ASSESSMENT.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/LAB-EMR-ORDER-UPDATE-FEASIBILITY-ASSESSMENT.md) (Status: `READY-FOR-PLANNING`):
1. **Backend-Driven Upsert via `fromEmr` (GAP-001, OQ-001, OQ-003)**: `c001_emr2_frontend` tetap memanggil `POST /api/LabContext/LabOrderFeature/fromEmr`; `LabOrderCreateFromEmrHandler` menangani deteksi perubahan dan update secara atomik.
2. **Komparasi Perubahan & Guard Siklus Hidup (GAP-002, OQ-002, OQ-004)**: Jika payload identik dengan order eksisting, kembalikan `200 OK` idempoten. Jika ada perubahan dan order sudah bukan `Ordered`, tolak dengan exception domain yang informatif.
3. **Sinkronisasi Multi-`ServiceType` (GAP-003, OQ-005)**: Jika ada perubahan dan seluruh order terkait masih `Ordered`, sinkronkan per `ServiceType` (update eksisting, buat sub-order baru untuk `ServiceType` baru, batalkan sub-order untuk `ServiceType` yang dihapus).
4. **Pengecualian `OrderId` pada Deteksi Duplikat 24 Jam (GAP-004)**: Pengecekan `EX-05` saat update mengecualikan `OrderId` milik order/sub-order yang sedang diperbarui.

---

# 3. Scope

## Included

1. **Application Layer (`b09-bilreg-api`)**:
   - Pembaruan [`LabOrderCreateFromEmrCmd.cs`](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/src/bilreg/Bilreg.Application/LabContext/LabOrderFeature/UseCases/LabOrderCreateFromEmrCmd.cs) untuk:
     - Mengumpulkan seluruh order eksisting terkait `EmrOrderId` (gabungan `LoadByEmrOrderId` dan `ListByEmrOrderIdPrefix`).
     - Me-resolve item input via `_resolutionService.ResolveByTarifItems(request.Items)` dan membandingkan kesamaan dengan order eksisting (`TarifId`, `Urgency` per item & header, serta `ClinicalNote`).
     - Menjalankan jalur idempoten (`200 OK`) jika tidak ada perubahan.
     - Menolak perubahan jika ada order terkait yang berstatus `!= LabOrderStatusEnum.Ordered`.
     - Menjalankan validasi duplikat 24 jam (`EX-05`) dengan mengecualikan `OrderId` milik order eksisting terkait.
     - Melakukan sinkronisasi per `ServiceType` dalam satu `TransHelper.NewScope()`.
2. **Test Suite (`b09-bilreg-api`)**:
   - Pembaruan dan penambahan unit test pada [`LabOrderCreateFromEmrHandlerTest.cs`](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/src/bilreg/Bilreg.Test/LabContext/LabOrderFeature/LabOrderCreateFromEmrHandlerTest.cs).

## Excluded

1. Perubahan kode pada `c001_emr2_frontend` (`chartNote.js` dan `orderLab.js`).
2. Perubahan kontrak API eksternal atau penambahan endpoint baru di `LabOrderController.cs`.
3. Modifikasi pada `a046_oware_ordermiddlewareapi` (`CreateOrderLabFromBilregHandler.cs`) maupun skema database SQL.

---

# 4. Technical Decisions

## TD-01: Konsolidasi Lookup Order Eksisting
- **Keputusan**: Menggabungkan hasil `_labOrderRepo.LoadByEmrOrderId(request.EmrOrderId)` dan `_labOrderRepo.ListByEmrOrderIdPrefix(request.EmrOrderId)` (deduplikasi berdasarkan `OrderId`, mengabaikan order yang sudah `Cancelled`/`Terminated` bila masih ada order aktif, atau menangani kasus seluruhnya non-aktif).
- **Alasan**: Mendukung transisi mulus dari single-order (`EmrOrderId`) ke split-order (`EmrOrderId` + `EmrOrderId-{suffix}`) tanpa bentrok identitas.

## TD-02: Kriteria Kesamaan Payload (*No-Op / Idempotency Detection*)
- **Keputusan**: Dua set order dianggap **identik** apabila:
  1. Kumpulan pasangan `(TarifId, Urgency)` pada seluruh item sama (urutan tidak memengaruhi, duplikasi tarif diperhitungkan sebagai multiset).
  2. `Urgency` efektif header sama.
  3. `ClinicalNote` (setelah `Trim()`) sama.
- **Alasan**: Menghindari error saat `Chart/Update` dipanggil ulang untuk perubahan non-lab (misal edit SOAP), bahkan ketika status order lab sudah `SampleCollected` atau `Charged`.

## TD-03: Guard Status Non-`Ordered`
- **Keputusan**: Apabila terdeteksi perbedaan pada payload dan terdapat order aktif terkait dengan `LabOrderStatus != LabOrderStatusEnum.Ordered`, handler melempar `InvalidOperationException` dengan pesan yang menyebutkan `OrderNo` dan statusnya serta mengarahkan untuk membuat order baru.
- **Alasan**: Konsisten dengan guard pada `LabOrderModel.UpdateItems(...)` dan memicu respons error terstandar via `ErrorHandlerMiddleware` yang ditampilkan oleh `toastr.error` di `chartNote.js`.

## TD-04: Sinkronisasi Per `ServiceType` dalam Satu Transaksi
- **Keputusan**: Saat seluruh order eksisting berstatus `Ordered` dan terdapat perubahan:
  - Untuk `ServiceType` yang sudah ada: panggil `existing.UpdateItems(groupLines, urgency, request.ClinicalNote, request.UserId, occurredAt)` dan `_labOrderRepo.SaveChanges(existing)`.
  - Untuk `ServiceType` baru: buat sub-order baru via `LabOrderModel.CreateFromEmr(...)` dengan `emrOrderId = $"{request.EmrOrderId}-{suffix}"` (kecuali jika tidak ada order lain yang memakai `request.EmrOrderId` polos, gunakan `request.EmrOrderId`), lalu `_labOrderRepo.SaveChanges(newOrder)`.
  - Untuk `ServiceType` yang tidak lagi ada di `groupedLines`: panggil `existing.Cancel(request.UserId, "Dibatalkan otomatis karena perubahan item order dari EMR", occurredAt)` dan `_labOrderRepo.SaveChanges(existing)`.
- **Alasan**: Menjamin konsistensi 100% antara daftar item di EMR dan seluruh sub-order di Bilreg sebelum memasuki tahap `SampleCollection` dan `Charge` ke OWARE.

---

# 5. Component Responsibilities

| Component | Repository / Layer | Responsibility |
|---|---|---|
| **`LabOrderCreateFromEmrHandler`** | `b09-bilreg-api`<br>*(Application)* | Mengorkestrasikan lookup order eksisting, deteksi perubahan, validasi status `Ordered`, validasi `EX-05` (exclude self), dan sinkronisasi per `ServiceType`. |
| **`LabOrderModel`** | `b09-bilreg-api`<br>*(Domain)* | Menegakkan invariant `UpdateItems(...)` dan `Cancel(...)` hanya pada status yang diizinkan. |
| **`LabTestResolutionService`** | `b09-bilreg-api`<br>*(Infrastructure)* | Me-resolve `TarifId` ke `LabTestDefinitionModel`, komponen, dan `ServiceType`. |

---

# 6. Integration Design

| Source | Target | Purpose |
|---|---|---|
| `c001_emr2_frontend` (`chartNote.js`) | `b09-bilreg-api` (`POST /fromEmr`) | Mengirim payload order lab baik saat `Chart/Add` maupun `Chart/Update`. |
| `b09-bilreg-api` (`LabOrderChargeHandler`) | `a046_oware_ordermiddlewareapi` (`POST /api/order/lab/bilreg`) | Meneruskan order yang telah diperbarui saat `Ordered` ketika petugas lab melakukan `Charge`. |

---

# 7. Data Ownership

| Data | Owner |
|---|---|
| `BILRG_LabOrder`, `BILRG_LabOrderItem`, `BILRG_LabOrderItemComponent` | `b09-bilreg-api` (`LabOrderFeature`) |

---

# 8. Database Design

## New Tables
*Tidak ada tabel baru.*

## Modified Tables
*Tidak ada modifikasi skema tabel.*

## Relationships
*Tidak ada perubahan relasi tabel.*

## Migration Considerations
*Tidak diperlukan skrip migrasi database.*

---

# 9. Cross-Cutting Concerns

- **Atomicity**: Seluruh proses update, create sub-order baru, dan cancel sub-order yang dihapus dijalankan dalam `TransHelper.NewScope()`.
- **Idempotency**: Pemanggilan berulang dengan payload sama selalu mengembalikan `LabOrderCreateFromEmrResponse` yang sama tanpa efek samping.

---

# 10. Implementation Constraints

1. Jangan merusak kontrak `LabOrderCreateFromEmrResponse` eksisting (`EmrOrderId`, `LabOrderStatus`, `OrderNo`, `OrderId`, `CreatedOrders`).
2. Pertahankan kompatibilitas unit test eksisting pada `LabOrderCreateFromEmrHandlerTest.cs` (sesuaikan test idempotensi lama hanya jika skenarionya memang menguji item yang sama vs item yang berubah).
