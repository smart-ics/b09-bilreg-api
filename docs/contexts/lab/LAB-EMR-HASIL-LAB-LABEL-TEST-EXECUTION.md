---
Title: Test Execution - Generasi Label Hasil Laboratorium ke EMR untuk Input Non-Bridging Oware
Code: LAB-EMR-HASIL-LAB-LABEL
Feature: LAB-EMR-HASIL-LAB-LABEL
ImplementationPlanStatus: COMPLETED
Tester: Human Tester
ExecutionDate: 2026-12-01
Artifact: TEST-EXECUTION
---

# Entry Criteria

Testing requires:

- IMPLEMENTATION-PLAN with status COMPLETED: **YES** ([LAB-EMR-HASIL-LAB-LABEL-IMPLEMENTATION-PLAN.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/LAB-EMR-HASIL-LAB-LABEL-IMPLEMENTATION-PLAN.md))
- ISSUE / FEATURE: **YES** ([LAB-EMR-HASIL-LAB-LABEL-FEATURE.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/LAB-EMR-HASIL-LAB-LABEL-FEATURE.md))
- ARCHITECTURE: **YES** ([LAB-EMR-HASIL-LAB-LABEL-ARCHITECTURE.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/LAB-EMR-HASIL-LAB-LABEL-ARCHITECTURE.md))
- TEST-PACKAGE: **YES** ([LAB-EMR-HASIL-LAB-LABEL-TEST-PACKAGE.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/LAB-EMR-HASIL-LAB-LABEL-TEST-PACKAGE.md))

---

# 1. Execution Summary

| Item | Value |
|---|---|
| Total Cases | 9 |
| Passed | 8 |
| Failed | 0 |
| Blocked | 1 |
| Not Tested | 0 |

---

# 2. Test Results

## TC-LEHL-01 — Verifikasi Hasil Lab Patologi Klinik (PK) Non-Oware Menghasilkan Label `06`

Status: PASS

### Notes & Retest / Scope Update History
- **Temuan Awal (2026-11-30)**: Label PK `06` terbentuk (`EMREC_Label` = 1 baris, `KetHtml` memuat status `Verified` dan parameter), namun `EMREC_Notif` (`N2`) berjumlah `0` (dicatat sebagai `ISSUE-LAB-EMR-HASIL-LABEL-BUG-001`).
- **Keputusan Product Owner (2026-12-01)**: Pengiriman notifikasi ke EMR (`EMREC_Notif` `N2`) dihilangkan/ditunda ke fase terpisah (`FEATURE` v1.2, `ARCHITECTURE` v1.1, `TEST-PACKAGE` v1.1); `ISSUE-LAB-EMR-HASIL-LABEL-BUG-001` ditutup sebagai `CLOSED (WONT-DO / SUPERSEDED)`.
- **Hasil Verifikasi**: **PASS**. Order PK `LBO0AKYPLULJ` (`LAB00000019`, `ReffId = TULBO0AKYP`) berhasil diverifikasi, diproses oleh `LabEmrLabelOutboundWorker` (`QueueStatus = 2 / Succeeded`), dan membentuk 1 baris label di `EMREC_Label` (`LabelTypeId = '06'`, `KetHtml` lengkap dengan status `Verified`).
- **Verifikasi Ulang Lingkungan Deployed (`dev.smart-ics.com:8888`, 2026-12-01)**: **PASS**. Order `LBO0B02BA23Q` (`ReffId = TULBO0B02B`) diverifikasi di `https://dev.smart-ics.com:8888/bilregapi`, diproses otomatis oleh `LabEmrLabelOutboundWorker` (`QueueId = LEQ0B02BAKCZ`, `Status = 2 / Succeeded`), dan menghasilkan label pada `EMREC_Label` (`LabelId = 01M8QNTXWJG9Z9VQHE0NPRJG80`, `LabelTypeId = '06'`, `HtmlLen = 2196`) melalui `https://dev.smart-ics.com:8888/emr25api`, dengan `EMREC_Notif = 0` sesuai keputusan Product Owner.
- **Smoke Test Visual UI EMR (`c001_emr2_frontend`, 2026-12-01)**: **PASS**. Dikonfirmasi langsung oleh penguji bahwa tampilan label `TULBO0B02B` (`No. MR 337502200229857` / `INDRATMOKO`, `RG01850312`) di Timeline/Arsip EMR tampil sesuai harapan.
- **Evidence**: `D:\Project.Aktif\_hospital_web\puppeteer-runner\test-lab-emr-label.js`, `D:\Project.Aktif\_hospital_web\puppeteer-runner\test-lab-emr-label-deployed.js`, `D:\Project.Aktif\_hospital_web\puppeteer-runner\screenshots\TC-LEHL-00-lab-workflow.png`.

---

## TC-LEHL-02 — Verifikasi Hasil Lab Patologi Anatomi (PA) Non-Oware Menghasilkan Label `11` dan Notifikasi EMR

Status: PASS

### Notes & Evidence
- Order PA (`ServiceType = 2`, `LTD0048`) berhasil diverifikasi, diproses oleh worker (`QueueStatus = 2 / Succeeded`), dan membentuk label di `EMREC_Label` (`LabelTypeId = '11'`, `LabelId = 01M8NRAYX5PZTE18GEFVKFBTBP`, `KetFile = LRD0AKYPZOPV`, `KetJson` memuat `Conclusion`).
- *(Catatan: aspek notifikasi `N2` akan diverifikasi ulang setelah perbaikan defect pada `TC-LEHL-01`.)*

---

## TC-LEHL-03 — Verifikasi Hasil Lab Mikrobiologi (Micro) Non-Oware Menghasilkan Label `22` dan Notifikasi EMR

Status: PASS

### Notes & Evidence
- Order Mikrobiologi (`ServiceType = 3`, `LTD0037`) berhasil diverifikasi, diproses oleh worker (`QueueStatus = 2 / Succeeded`), dan membentuk label di `EMREC_Label` (`LabelTypeId = '22'`, `LabelId = 01M8NRBDX13XXPBFTN4M6QVWK5`, `KetFile = LRD0AKYQ5P2V`, `KetJson` memuat `Observations`).
- *(Catatan: aspek notifikasi `N2` akan diverifikasi ulang setelah perbaikan defect pada `TC-LEHL-01`.)*

---

## TC-LEHL-04 — Hasil Masih Berstatus `Recorded` (Belum Diverifikasi) Tidak Membentuk Label di EMR

Status: PASS

### Notes & Evidence
- Order PK `LBO0AKYPLULJ` saat berstatus `Recorded` (menunggu ±6 detik): `BILRG_LabEmrLabelOutboundQueue` = `0` baris, `EMREC_Label` = `0` baris.

---

## TC-LEHL-05 — Amandemen Hasil Terverifikasi Memperbarui Label EMR Secara Idempoten Tanpa Duplikasi

Status: PASS

### Notes & Evidence
- Order PK `LBO0AKYPLULJ` diamandemen, direkam ulang (`15.8`), dan diverifikasi ulang (`VersionNo = 2`).
- Worker memproses (`VersionNo = 2`, `Status = 2 / Succeeded`), `EMREC_Label` tetap berjumlah **1** baris untuk `(ReffId = TULBO0AKYP, LabelTypeId = '06')` tanpa duplikasi, dan `KetHtml` memuat catatan terbaru (`Amandemen PK terverifikasi E2E`).

---

## TC-LEHL-06 — *Graceful Skip* untuk Pasien Eksternal (*Walk-In*) dan Order Tanpa `BillingTindakanId` (`TU`)

Status: PASS

### Notes & Evidence
- Order `LBO0AKYVYB95` (`OrderSource = 2 / ExternalPatient`, `BillingTindakanId = ''`) berhasil diverifikasi (`HTTP 200 OK`) dan `BILRG_LabEmrLabelOutboundQueue` = **`0`** baris (*graceful skip* berjalan tanpa error).
- Skrip: `D:\Project.Aktif\_hospital_web\puppeteer-runner\test-lab-emr-label-part2.js`.

---

## TC-LEHL-07 — Hasil Terverifikasi dengan Tagihan Belum Lunas (*Blocked by Billing*) Tetap Membentuk Label di EMR

Status: PASS

### Notes & Evidence
- Order `LBO0AKYW2N2A` dengan `LastBillingReleaseStatus = 2 (Blocked)` berhasil diverifikasi, diproses oleh `LabEmrLabelOutboundWorker` (`Status = 2 / Succeeded`), dan membentuk label di `EMREC_Label` (`LabelId = 01M8NRVX9EF56C2AGWW1RQ7TCT`, `LabelTypeId = '06'`).
- Skrip: `D:\Project.Aktif\_hospital_web\puppeteer-runner\test-lab-emr-label-part2.js`.

---

## TC-LEHL-08 — Resiliensi saat Layanan EMR Tidak Tersedia (*Downtime*) & Pemulihan Otomatis

Status: BLOCKED

### Notes & Evidence
- Simulasi *downtime* pada `localhost:5223` (`a054_emr25_api`) tidak dapat mengisolasi panggilan dari `Bilreg.Api` karena `Program.cs` memuat `appsettings.json` dan `appsettings.Development.json` setelah `CreateBuilder(args)` sehingga mengarahkan `Emr:BaseApiUrl` ke server remote bersama (`https://dev.smart-ics.com:8888/emr25api`) yang tetap aktif dan tidak boleh dimatikan.
- *(Catatan: perilaku retry & isolasi kegagalan telah terverifikasi di level unit test `LabEmrLabelQueueProcessorTest` & `LabEmrLabelOutboundWorkerTest`, sedangkan simulasi E2E memerlukan penyesuaian konfigurasi `appsettings.Development.json` ke `http://localhost:5223`.)*

---

## TC-LEHL-09 — Regresi & Koeksistensi Jalur Bridging Oware (`ExternalLis`)

Status: PASS

### Notes & Evidence
- Order `LBO0AKYW40YP` dengan `ResultSource = 3 (ExternalLis)` berhasil diverifikasi (`HTTP 200 OK`) dan `BILRG_LabEmrLabelOutboundQueue` = **`0`** baris (tidak terjadi *double-enqueue* oleh antrean non-Oware).
- Skrip: `D:\Project.Aktif\_hospital_web\puppeteer-runner\test-lab-emr-label-part2.js`.
