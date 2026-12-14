---
Title: Implementation Plan - Sinkronisasi Perubahan Item Order Lab EMR ke Bilreg (`fromEmr`)
Code: LAB-EMR-ORDER-UPDATE
Artifact: IMPLEMENTATION-PLAN
Version: 1.0
LastUpdated: 2026-12-04
Status: COMPLETED
Execution Approval: APPROVED
---

# 1. Objective

Mengimplementasikan sinkronisasi perubahan item pemeriksaan laboratorium, urgensi, dan catatan klinis pada endpoint `POST /api/LabContext/LabOrderFeature/fromEmr` (`LabOrderCreateFromEmrHandler`) di `b09-bilreg-api`, sehingga perubahan order dari `Chart/Update` EMR memperbarui order Bilreg selama masih berstatus `Ordered`, tetap idempoten jika tidak ada perubahan, dan menolak perubahan item jika order sudah `>= SampleCollected` / `Charged`.

Planning Mode: FEATURE-PLANNING

Referenced artifacts:
- ISSUE: [LAB-EMR-ORDER-UPDATE-ISSUE.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/LAB-EMR-ORDER-UPDATE-ISSUE.md)
- FEASIBILITY-ASSESSMENT: [LAB-EMR-ORDER-UPDATE-FEASIBILITY-ASSESSMENT.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/LAB-EMR-ORDER-UPDATE-FEASIBILITY-ASSESSMENT.md) (Status: `READY-FOR-PLANNING`)
- ARCHITECTURE: [LAB-EMR-ORDER-UPDATE-ARCHITECTURE.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/LAB-EMR-ORDER-UPDATE-ARCHITECTURE.md)
- FEATURE: [OC-LAB-ORDER-LAB-FEATURE.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/OC-LAB-ORDER-LAB-FEATURE.md)

Architecture Applicability: ARCHITECTURE-REQUIRED

---

# 2. Planning Scope

Seluruh pekerjaan implementasi berada pada repositori **`b09-bilreg-api`**:
1. Pembaruan `LabOrderCreateFromEmrHandler` pada `Bilreg.Application/LabContext/LabOrderFeature/UseCases/LabOrderCreateFromEmrCmd.cs` untuk mendukung deteksi perubahan, idempotensi no-op, guard status non-`Ordered`, pengecualian `OrderId` pada validasi duplikat 24 jam (`EX-05`), dan sinkronisasi per `ServiceType`.
2. Penambahan unit test komprehensif pada `Bilreg.Test/LabContext/LabOrderFeature/LabOrderCreateFromEmrHandlerTest.cs`.

---

# 3. Dependencies

## External Dependencies
- Tidak ada dependensi eksternal baru; `c001_emr2_frontend` sudah memanggil `POST /api/LabContext/LabOrderFeature/fromEmr` saat `Chart/Update`.

## Slice Dependencies
- `P1-S02` depends on `P1-S01`.

---

# 4. Progress Summary

| Phase | Description | Repository Scope | Implementation Status | Review Status | Progress |
|---|---|---|---|---|---|
| **P1** | Update-Aware `fromEmr` Handler & Verification Tests | `b09-bilreg-api` | IMPLEMENTED | GO | 2/2 |

---

# 5. Phases

## P1 - Update-Aware `fromEmr` Handler & Verification Tests (`b09-bilreg-api`)

Implementation Status: IMPLEMENTED
Review Status: GO

### P1-S01
- **Title**: Implementasi Deteksi Perubahan, Guard Status, dan Sinkronisasi Per `ServiceType` pada `LabOrderCreateFromEmrHandler`
- **Implementation Status**: IMPLEMENTED
- **Review Status**: GO
- **Objective**: Memperbarui `LabOrderCreateFromEmrHandler` agar saat `EmrOrderId` sudah ada di Bilreg, handler memeriksa apakah ada perubahan item/urgensi/catatan klinis, mengembalikan respons idempoten jika identik, menolak jika ada order non-`Ordered` dengan item berubah, serta menyinkronkan update/create/cancel per `ServiceType` jika masih `Ordered`.
- **Depends On**: None
- **Repository**: `b09-bilreg-api`
- **Completion Criteria**:
  - Lookup order eksisting menggabungkan `LoadByEmrOrderId` dan `ListByEmrOrderIdPrefix` (dideduplikasi berdasarkan `OrderId`, memfilter order non-aktif/cancelled jika ada order aktif).
  - Helper komparasi membandingkan multiset `(TarifId, Urgency)`, header `Urgency`, dan `ClinicalNote.Trim()` antara request dan order eksisting.
  - Jika payload identik: mengembalikan `LabOrderCreateFromEmrResponse` eksisting (`200 OK`) tanpa memanggil `SaveChanges`.
  - Jika payload berbeda dan ada order aktif berstatus `!= LabOrderStatusEnum.Ordered`: melempar `InvalidOperationException` dengan pesan informatif yang menyebut `OrderNo` dan statusnya.
  - Jika payload berbeda dan seluruh order aktif berstatus `Ordered`:
    - Deteksi duplikat 24 jam (`EX-05`) mengecualikan seluruh `OrderId` milik order eksisting terkait.
    - Untuk `ServiceType` yang sudah ada: memanggil `order.UpdateItems(...)` dan `_labOrderRepo.SaveChanges(order)`.
    - Untuk `ServiceType` baru: membuat sub-order baru `EmrOrderId-{suffix}` dan menyimpannya.
    - Untuk `ServiceType` yang dihapus habis: memanggil `order.Cancel(...)` dan menyimpannya.
    - Seluruh operasi dibungkus `TransHelper.NewScope()`.
- **Notes**:
  - Target file: `src/bilreg/Bilreg.Application/LabContext/LabOrderFeature/UseCases/LabOrderCreateFromEmrCmd.cs`

---

### P1-S02
- **Title**: Unit Test Skenario Update, No-Op Idempotency, Status Guard, dan Multi-`ServiceType`
- **Implementation Status**: IMPLEMENTED
- **Review Status**: GO
- **Objective**: Menambahkan dan memverifikasi unit test pada `LabOrderCreateFromEmrHandlerTest.cs` untuk seluruh jalur perilaku baru serta memastikan seluruh test suite `LabOrderFeature` tetap lulus.
- **Depends On**: P1-S01
- **Repository**: `b09-bilreg-api`
- **Completion Criteria**:
  - Test case untuk payload identik saat `Ordered` maupun `Charged`/`SampleCollected` -> mengembalikan respons eksisting tanpa `SaveChanges`.
  - Test case untuk perubahan item saat `Ordered` -> memanggil `UpdateItems` dan `SaveChanges` dengan item terbaru.
  - Test case untuk perubahan item saat `Ordered` yang mempertahankan salah satu item lama -> tidak memicu false-positive `DuplicateLabOrderWarningException` terhadap dirinya sendiri.
  - Test case untuk perubahan item saat `SampleCollected` / `Charged` -> melempar `InvalidOperationException`.
  - Test case untuk perubahan lintas `ServiceType` (tambah `ServiceType` baru / hapus salah satu `ServiceType`) saat `Ordered`.
  - `dotnet test` pada `Bilreg.Test` untuk `LabOrderFeature` seluruhnya lulus tanpa error.
- **Notes**:
  - Target file: `src/bilreg/Bilreg.Test/LabContext/LabOrderFeature/LabOrderCreateFromEmrHandlerTest.cs`

---

# 6. Change Log

- 2026-12-04: Initial plan created from `ISSUE-LAB-EMR-ORDER-UPDATE-001` following `/grill-me` alignment.
