---
Title: Feasibility Assessment Generasi Label Hasil Laboratorium ke EMR untuk Input Non-Bridging Oware
Code: LAB-EMR-HASIL-LAB-LABEL
Artifact: FEASIBILITY-ASSESSMENT
Version: 1.2
LastUpdated: 2026-11-30
Status: READY-FOR-PLANNING
---

# 1. Request Summary

Penilaian kelayakan untuk memenuhi permintaan pada [LAB-EMR-HASIL-LAB-LABEL-ISSUE.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/LAB-EMR-HASIL-LAB-LABEL-ISSUE.md) agar hasil pemeriksaan laboratorium yang diinput melalui MyHospital Web (`c012_myhospital_web` / `b09-bilreg-api`) tanpa melalui mekanisme *bridging* Oware (`a046_oware_ordermiddlewareapi`) dapat ter-generate ke sistem EMR (`D:\Project.Aktif\_emr`) sebagai label hasil laboratorium, setara dengan perilaku pada jalur *bridging* Oware.

Referenced artifacts:

- ISSUE: [LAB-EMR-HASIL-LAB-LABEL-ISSUE.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/LAB-EMR-HASIL-LAB-LABEL-ISSUE.md)
- DOMAIN: [lab-domain.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/lab-domain.md)
- FEATURE: [LAB-EMR-HASIL-LAB-LABEL-FEATURE.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/LAB-EMR-HASIL-LAB-LABEL-FEATURE.md)
- RELATED FEATURE: [OC-LAB-HASIL-LAB-FEATURE.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/OC-LAB-HASIL-LAB-FEATURE.md)

## Objective

1. Menganalisis mekanisme eksisting generasi label hasil laboratorium ke EMR pada jalur *bridging* Oware (`a046_oware_ordermiddlewareapi`) dan backend/frontend EMR (`D:\Project.Aktif\_emr`).
2. Menganalisis kondisi eksisting penyimpanan dan siklus hidup hasil laboratorium non-Oware di `b09-bilreg-api` (`LabResultFeature`) dan `c012_myhospital_web`.
3. Mengidentifikasi seluruh kesenjangan (*gaps*), pertanyaan terbuka (*open questions*), asumsi, dan risiko sebelum masuk ke tahap perancangan arsitektur (`ica-architect`).

---

# 2. Current State

## Existing Behavior

### 1. Jalur Bridging Oware (`a046_oware_ordermiddlewareapi`)
- **Patologi Klinik (PK / Hasil Lab Umum)**:
  - Pada [ResultRepo.cs](file:///D:/Project.Aktif/_hospital_web/a046_oware_ordermiddlewareapi/Oware.Infrastructure/Repos/ResultRepo.cs) (`Sync(ResultModel result)`), Oware memanggil:
    1. `IGenLabelEmrService.Execute(result)` ([GenLabelEmrService.cs](file:///D:/Project.Aktif/_hospital_web/a046_oware_ordermiddlewareapi/Oware.Infrastructure/ServicesEmr/GenLabelEmrService.cs)) yang melakukan `POST {EmrBaseApiUrl}/api/Label/GenerateFromMR?pasienID={req.PasienId}`.
    2. `INotifEmrService.Execute(result)` untuk mengirim notifikasi hasil lab ke EMR.
    3. Staging SatuSehat (`ISasetResultLabService`) dan antrean Remote Cetak (`IRemoteCetakWriter`) jika `ReffId` berawalan `TU`.
- **Patologi Anatomi (PA)**:
  - [ResultLabPaEmrService.cs](file:///D:/Project.Aktif/_hospital_web/a046_oware_ordermiddlewareapi/Oware.Infrastructure/ServicesEmr/ResultLabPaEmrService.cs) memanggil `POST {EmrBaseApiUrl}/api/Label/AddHasilLabPa` dengan payload `{ ReffId: req.TindakanId, TglJam, FileName: req.ResultId, KetJson }`.
- **Mikrobiologi (Micro)**:
  - [ResultLabMicroEmrService.cs](file:///D:/Project.Aktif/_hospital_web/a046_oware_ordermiddlewareapi/Oware.Infrastructure/ServicesEmr/ResultLabMicroEmrService.cs) memanggil `POST {EmrBaseApiUrl}/api/Label/AddHasilLabMicro` dengan payload `{ ReffId: req.TindakanId, TglJam, FileName: req.ResultId, KetJson }`.

### 2. Backend & Frontend EMR (`D:\Project.Aktif\_emr`)
- **Endpoint Label di `a005_emr2backend`** ([LabelController.cs](file:///D:/Project.Aktif/_emr/a005_emr2backend/Emr2.Api/Controllers/LabelController.cs) & [LabelBL.cs](file:///D:/Project.Aktif/_emr/a005_emr2backend/Emr2.Domain/LegacyLib/LabelDomain/BL/LabelBL.cs)):
  - `POST /api/Label/GenerateFromMR?pasienID=...` menjalankan `LabelBL.GenerateFromMr(px)`:
    - Membaca hasil lab PK melalui `_hasilLabBL.ListData(pasien, isComplete)` yang memilih DAL berdasarkan konfigurasi `AppSettings["HasilLabID"]`:
      - `"01"` → `HasilLabSysmexDal` (`ta_sysmex_*`)
      - `"02"` → `HasilLabICSDal` (`ta_trs_tdk_umum5`)
      - `"03"` → `HasilLabBridgeDal` (`ta_trs_lab_bridge_hasil`)
    - Membangun tabel HTML melalui `GenHTMLFromHasilLab(hasilLab)` (mencakup nomor order/TU, status checkbox `Verified`, identitas pasien/registrasi, dokter perujuk, dokter lab, daftar tes, nilai hasil, flag abnormal/kritis, satuan, rujukan, metode, petugas, serta tautan `onclick="popoverHistoriPemeriksaan(...)"`).
    - Menyimpan label dengan `LabelTypeID = "06"`, `ReffID = KodeTU`, `KetFile = ""`, `KetHTML = <table>...` ke tabel `EMREC_Label` (dan mengganti label lama dengan `ReffID` sama yang `KetFile`-nya kosong, serta menghapus label dari TU yang sudah void).
  - `POST /api/Label/AddHasilLab`: menerima `LabelAddDokumenLuarDto` (`ReffID`, `TglJam`, `FileName`, `KetJson`), memvalidasi `ReffID` harus ada di `ta_trs_tdk_umum` (`Validate_`), menetapkan `LabelTypeID = "06"`, mengosongkan `KetHTML`, melakukan upsert berdasarkan `(ReffID, FileName)`, dan memanggil `_notifBL.AddHasilLabRad(hasilLab)`.
  - `POST /api/Label/AddHasilLabPa`: menetapkan `LabelTypeID = "11"`, memvalidasi `ReffID` (`TU`) di `ta_trs_tdk_umum`, melakukan upsert berdasarkan `(ReffID, FileName)`.
  - `POST /api/Label/AddHasilLabMicro`: menetapkan `LabelTypeID = "22"`, memvalidasi `ReffID` (`TU`) di `ta_trs_tdk_umum`, melakukan upsert berdasarkan `(ReffID, FileName)`.
  - `LabelV2Controller` ([LabelV2Controller.cs](file:///D:/Project.Aktif/_emr/a005_emr2backend/Emr2.Api/Controllers/LabelV2Controller.cs)) saat ini memiliki `AddHasilRad`, `AddSmass`, `AddResume`, `AddLain`, `RemoveLabelByReffId`, `CreateLabelDu`, `CreateLabelSoap`, namun belum memiliki endpoint khusus `AddHasilLab` V2.
- **Backend EMR 2.5 (`a054_emr25_api` di `D:\Project.Aktif\_emr\a054_emr25_api`)**:
  - [LabelController.cs](file:///D:/Project.Aktif/_emr/a054_emr25_api/Emr25.Api/Controllers/LabelController.cs) menyediakan endpoint modern berbasis MediatR + FluentValidation (`genLabelFromExternalSource`, `genHasilLabMicro/{hasilLabMicroId}`, dll.).
  - [LabelDal.cs](file:///D:/Project.Aktif/_emr/a054_emr25_api/Emr25.Infrastructure/ChartContext/LabelAgg/LabelDal.cs) menulis langsung ke tabel **`EMREC_Label`** yang sama persis dengan `a005_emr2backend` (`LabelId`, `TglJam`, `ReffId`, `LabelTypeId`, `RegId`, `PasienId`, `PasienName`, `LayananId`, `LayananName`, `UserrId`, `Keterangan`, `KetHtml`, `KetFile`, `KetJson`).
  - [LabelWriter.cs](file:///D:/Project.Aktif/_emr/a054_emr25_api/Emr25.Application/ChartContext/LabelAgg/Workers/LabelWriter.cs) sudah menerapkan pola *idempotent replace* (`Delete(ReffId, LabelTypeId)` + `Insert`) dalam satu transaksi.
  - [NotifDal.cs](file:///D:/Project.Aktif/_emr/a054_emr25_api/Emr25.Infrastructure/NotifContext/NotifAgg/NotifDal.cs) menulis langsung ke tabel **`EMREC_Notif`** yang sama dengan `a005_emr2backend`.
  - `b09-bilreg-api` telah memiliki konfigurasi [Emr25Options.cs](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/src/bilreg/Bilreg.Infrastructure/Shared/Helpers/Emr25Options.cs) (`EmrOptions` -> `emr25api`).
- **Tampilan di Frontend EMR (`c001_emr2_frontend`)**:
  - [arsipKomponen.js](file:///D:/Project.Aktif/_emr/c001_emr2_frontend/assets/js/arsip/arsipKomponen.js) merender `LabelTypeID = "06"` menggunakan `item.KetHTML` (untuk tabel hasil PK), sedangkan `LabelTypeID = "11"` (PA) dan `"22"` (Micro) menggunakan `item.KetJson` / `item.KetFile`.
  - [HasilLabController.cs](file:///D:/Project.Aktif/_emr/a005_emr2backend/Emr2.Api/Controllers/HasilLabController.cs) menyediakan `ListData` dan `ListHistoriPemeriksaan` (untuk popover tren hasil per parameter) yang juga bergantung pada `AppSettings["HasilLabID"]` (`"01"`, `"02"`, atau `"03"`).

### 3. MyHospital Web (`c012_myhospital_web`) & Core Backend (`b09-bilreg-api`)
- **Penyimpanan Hasil Lab**:
  - Input hasil lab manual (`LabResultRecordCmd`, `ResultSource = Manual`), verifikasi (`LabResultVerifyCmd`), dan amandemen (`LabResultAmendCmd`) menyimpan data pada tabel baru `BILRG_LabResultDocument` dan `BILRG_LabResultItem` ([LabResultDocumentDal.cs](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/src/bilreg/Bilreg.Infrastructure/LabContext/LabResultFeature/LabResultDocumentDal.cs)).
  - `LabOrderModel` ([LabOrderModel.cs](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/src/bilreg/Bilreg.Domain/LabContext/LabOrderFeature/LabOrderModel.cs)) menyimpan `BillingTindakanId` (`TU...`), `Patient.PatientId`, `ExecutionRegId`, `ServiceType` (`ClinicalPathology`, `AnatomicalPathology`, `Microbiology`), dan `OwareStatus`.
- **Integrasi Outbound ke EMR 2.0**:
  - `b09-bilreg-api` telah memiliki konfigurasi `Emr20Options` (`BaseApiUrl`) dan pola adapter outbound dengan *fault isolation* seperti [EmrLabelGateway.cs](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/src/bilreg/Bilreg.Infrastructure/IgdContext/Integration/EmrLabelGateway.cs) pada `IgdContext`.
  - Namun, belum ada pemanggilan outbound ke EMR maupun sinkronisasi tabel legacy pada `LabResultRecordHandler`, `LabResultVerifyHandler`, maupun `LabResultAmendHandler`.

## Existing Constraints

1. **Ketergantungan `GenerateFromMR` pada Tabel Legacy**: `LabelBL.GenerateFromMr` di `a005_emr2backend` hanya membaca dari 3 tabel legacy (`ta_sysmex_*`, `ta_trs_tdk_umum5`, atau `ta_trs_lab_bridge_hasil`). Memanggil `GenerateFromMR` saja tanpa perubahan sumber data tidak akan menghasilkan label untuk data di `BILRG_LabResultDocument`.
2. **Validasi `ReffID` Berbasis `ta_trs_tdk_umum`**: Seluruh endpoint `AddHasilLab*` dan query `HasilLabBridgeDal` di EMR mengasumsikan `ReffID` adalah kode Tindakan Umum (`TU...`) yang tercatat aktif di `ta_trs_tdk_umum`.
3. **Konfigurasi Tunggal `HasilLabID` di EMR**: Pada `a005_emr2backend`, `AppSettings["HasilLabID"]` hanya dapat memilih satu nilai (`"01"`, `"02"`, atau `"03"`) pada satu waktu, padahal satu rumah sakit bisa memiliki sebagian pemeriksaan lewat bridging Oware (`ta_trs_lab_bridge_hasil`) dan sebagian lain diinput manual dari MyHospital Web (`BILRG_LabResultDocument`).
4. **Aturan Penghapusan Label di `GenerateFromMr`**: `LabelBL.GenerateFromMr` menghapus label eksisting yang `KetFile`-nya kosong jika `ReffID`-nya muncul kembali pada hasil regenerasi. Jika label PK di-push langsung dengan `KetFile = ""`, pemanggilan `GenerateFromMr` di kemudian hari berpotensi menimpa/menghapusnya kecuali ditangani secara selaras.

---

# 3. Gap Analysis

| ID | Severity | Gap |
|---|---|---|
| GAP-001 | CRITICAL | **Tidak ada pemicu (*trigger*) generasi label EMR pada alur hasil lab non-Oware di `b09-bilreg-api`**: `LabResultRecordHandler`, `LabResultVerifyHandler`, dan `LabResultAmendHandler` belum memiliki mekanisme integrasi untuk memicu pembentukan atau pembaruan label hasil laboratorium ke EMR. |
| GAP-002 | CRITICAL | **Ketidaksesuaian sumber data antara `BILRG_LabResultDocument` dan `LabelBL.GenerateFromMr` di `a005_emr2backend`**: EMR hanya membaca hasil lab PK dari tabel legacy (`ta_sysmex_*`, `ta_trs_tdk_umum5`, atau `ta_trs_lab_bridge_hasil`) berdasarkan `HasilLabID`, sehingga data hasil lab MyHospital Web di `BILRG_LabResultDocument` / `BILRG_LabResultItem` tidak terbaca oleh `GenerateFromMr`. |
| GAP-003 | MAJOR | **Ketidaksesuaian kontrak payload dan format tampilan untuk disiplin PK (`06`), PA (`11`), dan Mikrobiologi (`22`)**: Jalur Oware menghasilkan `KetHTML` untuk PK (`06`) melalui `GenerateFromMr`, sedangkan PA (`11`) dan Micro (`22`) mengirim `KetJson` melalui `AddHasilLabPa`/`AddHasilLabMicro`. Endpoint `AddHasilLab` yang ada di `LabelController` mengosongkan `KetHTML` sehingga tidak otomatis merender tabel hasil PK seperti jalur Oware. |
| GAP-004 | MAJOR | **Belum ada mekanisme koeksistensi (hybrid) Oware + Non-Oware tanpa konflik**: Rumah sakit dapat menggunakan bridging Oware untuk sebagian alat/tes dan input manual MyHospital Web untuk tes lain. Konfigurasi tunggal `HasilLabID` di EMR dan aturan replace `GenerateFromMr` belum dirancang untuk menggabungkan kedua sumber tanpa saling menimpa atau menduplikasi label. |
| GAP-005 | MAJOR | **Belum ada penanganan amandemen versi hasil (`VersionNo + 1`) dan pembatalan (void) pada label EMR**: Ketika hasil terverifikasi di MyHospital Web diamandemen dan diverifikasi ulang, belum ada kontrak pembaruan label secara idempoten di EMR. |
| GAP-006 | MINOR | **Kesenjangan fitur pendukung EMR (Notifikasi Hasil Lab & Popover Histori Pemeriksaan)**: Pada jalur Oware, selain label, Oware memanggil `INotifEmrService` dan tabel HTML PK memuat tautan `popoverHistoriPemeriksaan` yang membaca `HasilLabController.ListHistoriPemeriksaan` dari tabel legacy. |
| GAP-007 | MINOR | **Penanganan order tanpa `BillingTindakanId` (`TU`) atau pasien eksternal (walk-in)**: Validasi `LabelBL.Validate_` di EMR mewajibkan `ReffID` berupa nomor `TU` aktif. Belum ada aturan eksplisit untuk order non-TU atau pasien eksternal agar tidak menimbulkan kegagalan berulang. |

---

# 4. Open Questions

| ID | Question | Impact |
|---|---|---|
| OQ-001 | **Tahap lifecycle pemicu generasi label**: Apakah label hasil lab ke EMR untuk input non-Oware hanya digenerate saat status hasil **`Verified`** (setelah diverifikasi Sp.PK/validator), atau juga saat **`Recorded`** (dengan indikator belum terverifikasi)? | Menentukan titik integrasi di `b09-bilreg-api` (`LabResultVerifyCmd` saja vs `LabResultRecordCmd` + `LabResultVerifyCmd`) serta perilaku visibilitas klinis di EMR. |
| OQ-002 | **Cakupan disiplin laboratorium**: Apakah kebutuhan ini mencakup seluruh disiplin (**Patologi Klinik / PK `06`**, **Patologi Anatomi / PA `11`**, dan **Mikrobiologi `22`**), atau difokuskan pada Patologi Klinik (PK) terlebih dahulu? | Menentukan cakupan pemetaan payload (`KetHTML` vs `KetJson` PA/Micro) dan jumlah kontrak integrasi dengan EMR. |
| OQ-003 | **Arah pola integrasi (Push langsung ke EMR vs Baca `BILRG_LabResultDocument` dari EMR vs Proyeksi ke tabel bridge)**: Pendekatan integrasi mana yang disetujui untuk menjembatani hasil lab MyHospital Web ke label EMR? (Lihat Bagian 7 untuk opsi dan trade-off). | Menentukan batas perubahan antar repositori (`b09-bilreg-api` saja vs `b09-bilreg-api` + `a005_emr2backend`), ketahanan terhadap koeksistensi Oware, serta dukungan `GenerateFromMR` ulang. |
| OQ-004 | **Kebutuhan fitur pendukung EMR (Notifikasi & Popover Histori)**: Apakah notifikasi hasil lab ke EMR (`NotifEmr`) dan fitur klik *popover histori pemeriksaan* (`ListHistoriPemeriksaan`) juga wajib berfungsi untuk hasil lab non-Oware, atau cukup label hasil tampil di Timeline/Arsip EMR? | Menentukan apakah `HasilLabController` / `NotifBL` di `a005_emr2backend` juga perlu diperluas untuk membaca hasil non-Oware. |
| OQ-005 | **Perilaku untuk pasien eksternal / order tanpa `BillingTindakanId` (`TU`)**: Apakah hasil lab untuk pasien eksternal (walk-in tanpa kunjungan EMR) atau order yang belum memiliki nomor `TU` harus di-skip secara aman (*graceful skip*) dari generasi label EMR? | Mencegah kegagalan validasi `ID TU invalid` di EMR dan menghindari *retry loop* pada transaksi non-EMR. |

---

# 5. Assumptions

| ID | Assumption |
|---|---|
| ASM-001 | Target backend EMR untuk perubahan ini adalah **`a054_emr25_api`** (`D:\Project.Aktif\_emr\a054_emr25_api`), yang berbagi tabel `EMREC_Label` dan `EMREC_Notif` yang sama dengan `a005_emr2backend` dan ditampilkan langsung oleh `c001_emr2_frontend`. |
| ASM-002 | `b09-bilreg-api`, `a054_emr25_api`, dan `a005_emr2backend` mengakses database SQL Server rumah sakit yang sama (shared operational database untuk `ta_trs_tdk_umum`, `ta_registrasi`, `tc_mr`, `EMREC_Label`, `EMREC_Notif`), dan `b09-bilreg-api` dapat berkomunikasi ke `a054_emr25_api` via HTTP internal (`EmrOptions:BaseApiUrl`). |
| ASM-003 | Setiap order lab dari pasien rawat jalan, rawat inap, maupun IGD yang diinput hasilnya di MyHospital Web sudah melewati tahap `Charged` sehingga memiliki `BillingTindakanId` (`TU...`) yang tercatat di `ta_trs_tdk_umum`. |
| ASM-004 | Hasil lab yang masuk melalui jalur *bridging* Oware (`ResultSource = ExternalLis`) tetap menggunakan mekanisme generasi label Oware yang sudah berjalan, sehingga pemicu baru hanya berlaku untuk hasil non-bridging Oware (`ResultSource != ExternalLis`, atau berdasarkan status non-Oware pada order). |

---

# 6. Risks

| ID | Risk | Impact | Mitigation |
|---|---|---|---|
| RISK-001 | **Duplikasi label di EMR pada skenario hybrid (Oware + Non-Oware)** | Satu pemeriksaan laboratorium muncul dua kali di Timeline EMR jika pemicu non-Oware ikut berjalan pada order yang juga di-bridging Oware, atau jika `ReffID` tidak konsisten. | Terapkan guard berdasarkan sumber hasil (`ResultSource != ExternalLis` / status bridging order) dan gunakan kunci idempoten berbasis `ReffID` (`BillingTindakanId`) + `LabelTypeID`. |
| RISK-002 | **Label non-Oware terhapus saat `GenerateFromMR` dipanggil ulang** | Jika label PK dibuat via endpoint push langsung dengan `KetFile` kosong sementara `GenerateFromMr` tidak mengetahui data `BILRG_LabResultDocument`, regenerasi label pasien dapat menghapus atau gagal memulihkan label tersebut. | Pastikan strategi integrasi yang dipilih (Opsi A/B/C) selaras dengan aturan delete/replace pada `LabelBL.GenerateFromMr`. |
| RISK-003 | **Kegagalan komunikasi HTTP ke EMR menghambat alur kerja laboratorium** | Jika pemanggilan ke EMR dilakukan secara sinkron tanpa isolasi kesalahan, downtime EMR akan memblokir verifikasi hasil lab di MyHospital Web. | Terapkan *fault isolation* (non-blocking) dan mekanisme *outbox* / *retry* agar kegagalan EMR tidak menggagalkan transaksi di `b09-bilreg-api`. |
| RISK-004 | **Ketidakcocokan format `KetJson` PA/Micro dengan parser `c001_emr2_frontend`** | Jika struktur JSON yang dikirim untuk PA (`11`) atau Micro (`22`) berbeda dari ekspektasi `arsipKomponen.js` / viewer EMR, tampilan detail hasil di EMR dapat rusak atau kosong. | Verifikasi skema DTO `LabPaResultModel` dan `LabMicroResultModel` yang dipakai Oware dan `c001_emr2_frontend` pada tahap arsitektur. |

---

# 7. Recommendations

## Option A: Perluasan Sumber Baca EMR (`a005_emr2backend`) + Trigger `GenerateFromMR` dari `b09-bilreg-api` (dan Push untuk PA/Micro)

- Untuk **PK (`06`)**: `a005_emr2backend` diperluas agar `HasilLabBL` / `LabelBL.GenerateFromMr` dapat membaca hasil lab dari `BILRG_LabResultDocument` & `BILRG_LabResultItem` (secara *composite*/gabungan dengan tabel legacy `HasilLabID` eksisting agar skenario hybrid Oware + non-Oware tetap jalan). Setelah hasil di MyHospital Web mencapai status target, `b09-bilreg-api` memanggil `POST /api/Label/GenerateFromMR?pasienID={PatientId}` (sama persis seperti `GenLabelEmrService` di Oware).
- Untuk **PA (`11`) & Micro (`22`)** (jika masuk cakupan): `b09-bilreg-api` memanggil `POST /api/Label/AddHasilLabPa` / `AddHasilLabMicro` dengan payload yang setara Oware.

### Advantages

- Format HTML tabel hasil PK (`GenHTMLFromHasilLab`) dijamin 100% identik dengan jalur bridging Oware tanpa duplikasi logika render HTML di `b09-bilreg-api`.
- Aman terhadap pemanggilan ulang `GenerateFromMR` oleh proses lain (EMR selalu dapat meregenerasi label PK dari `BILRG_LabResultDocument`).
- Memudahkan dukungan *popover histori pemeriksaan* (`HasilLabController.ListHistoriPemeriksaan`) karena `HasilLabBL` di EMR langsung mengenali tabel `BILRG_LabResult*`.

### Disadvantages

- Membutuhkan perubahan kode pada dua repositori (`b09-bilreg-api` dan `a005_emr2backend`), serta membutuhkan akses baca database `BILRG_LabResult*` dari `a005_emr2backend`.
- `GenerateFromMR` memproses ulang seluruh label 3 bulan terakhir milik pasien (bukan hanya satu transaksi lab), meskipun hal ini sama persis dengan perilaku Oware saat ini.

## Option B: Push Langsung Terstruktur dari `b09-bilreg-api` ke Endpoint Baru di `a054_emr25_api` (`LabelController`)

- `a054_emr25_api` (`D:\Project.Aktif\_emr\a054_emr25_api`) menyediakan endpoint push terstruktur pada `LabelController` yang menerima payload hasil lab (PK `06`, PA `11`, Mikrobiologi `22`) dari `b09-bilreg-api`, membentuk `KetHtml` (untuk PK) atau `KetJson` (untuk PA/Micro), menyimpannya secara idempoten ke `EMREC_Label` melalui `LabelWriter` berdasarkan `(ReffId, LabelTypeId)`, serta mencatat notifikasi ke `EMREC_Notif` — tanpa menyentuh `a005_emr2backend` maupun membaca tabel `BILRG_LabResult*` secara langsung.
- `b09-bilreg-api` mengirim payload hasil melalui *outbound gateway* (`EmrOptions`) dan mekanisme *outbox* dengan retry otomatis.

### Advantages

- Pemisahan batas data (*data boundary*) lebih bersih: EMR tidak perlu melakukan query langsung ke tabel internal `BILRG_LabResult*` milik Bilreg.
- Pembaruan bersifat granular (hanya 1 label untuk 1 transaksi lab, jauh lebih ringan daripada regenerasi seluruh label MR 3 bulan terakhir).
- Mempermudah transisi ke arsitektur integrasi modern (`LabelV2Controller`).

### Disadvantages

- Membutuhkan penyesuaian pada `LabelBL.GenerateFromMr` agar label yang dibuat via push tidak terhapus saat `GenerateFromMr` dipanggil oleh proses lain.
- Membutuhkan perubahan pada kedua repositori (`b09-bilreg-api` dan `a005_emr2backend`), serta tidak otomatis mencakup `HasilLabController.ListHistoriPemeriksaan` kecuali ditangani terpisah.

## Option C: Proyeksi / Dual-Write dari `b09-bilreg-api` ke Tabel Legacy `ta_trs_lab_bridge_hasil` + Trigger `GenerateFromMR`

- Saat hasil lab non-Oware disimpan/diverifikasi di `b09-bilreg-api`, selain menulis ke `BILRG_LabResultDocument`/`BILRG_LabResultItem`, Bilreg juga menulis proyeksi hasil PK ke tabel legacy `ta_trs_lab_bridge_hasil`, lalu memanggil `POST /api/Label/GenerateFromMR?pasienID={PatientId}` pada `a005_emr2backend`.

### Advantages

- Tidak memerlukan perubahan kode pada `a005_emr2backend` untuk hasil PK (jika RS menggunakan `HasilLabID = "03"`).
- `GenerateFromMR` dan `HasilLabController.ListHistoriPemeriksaan` otomatis membaca hasil tersebut.

### Disadvantages

- Hanya bekerja jika `AppSettings["HasilLabID"] == "03"` di EMR; tidak bekerja pada RS yang memakai `HasilLabID = "01"` atau `"02"`.
- Mengotori tabel integrasi LIS (`ta_trs_lab_bridge_hasil`) dengan data input manual dan menciptakan *tight coupling* ke skema database legacy.
- Tetap memerlukan mekanisme terpisah untuk PA (`11`) dan Mikrobiologi (`22`).

---

# 8. Gap Closure

## GAP-001

Status: CLOSED

### Decision

Menambahkan pemicu (*trigger*) generasi label EMR pada `b09-bilreg-api` saat hasil laboratorium non-bridging Oware (`ResultSource != ExternalLis`) mencapai status **`Verified`** (termasuk saat diverifikasi ulang setelah amandemen) melalui mekanisme **non-blocking dengan antrean/retry otomatis (outbox)**.

### Rationale

Memastikan klinisi di EMR hanya menerima hasil laboratorium yang telah sah secara medis, sementara penggunaan antrean/retry otomatis (outbox) menjamin *fault isolation* sehingga gangguan sementara pada EMR tidak memblokir verifikasi di MyHospital Web dan label tetap pasti terbentuk ketika EMR pulih.

### Impact

Proses verifikasi hasil lab (`LabResultVerifyCmd`) untuk input non-Oware akan mengantrekan pengiriman label ke EMR tanpa menambah risiko kegagalan transaksi verifikasi klinis.

### Architecture Impact

Perlu perancangan komponen outbound/outbox pengiriman label hasil lab dari `b09-bilreg-api` ke `a054_emr25_api` (meliputi tabel/antrean outbox, worker retry, dan guard `ResultSource != ExternalLis`).

### Resolved By

User (sesi Gap Closure `/grill-me` bersama `ica-analyst`)

### Resolved Date

2026-11-30

---

## GAP-002

Status: CLOSED

### Decision

Menggunakan **Option B (Push granular terstruktur dari `b09-bilreg-api` ke API EMR `a054_emr25_api` di `D:\Project.Aktif\_emr\a054_emr25_api`)** tanpa menyentuh `a005_emr2backend` dan tanpa membaca langsung tabel `BILRG_LabResultDocument` / `BILRG_LabResultItem` dari `LabelBL.GenerateFromMr`.

### Rationale

Menjaga batas kepemilikan data (*data boundary*) tetap bersih antara Bilreg dan EMR, memusatkan pengembangan EMR pada stack modern .NET (`a054_emr25_api` yang sudah berbagi tabel `EMREC_Label` & `EMREC_Notif` dengan `a005_emr2backend`), pembaruan bersifat granular (hanya 1 transaksi lab), serta independen dari konfigurasi `AppSettings["HasilLabID"]` (`"01"`/`"02"`/`"03"`).

### Impact

EMR (`a054_emr25_api`) menerima data hasil lab non-Oware melalui kontrak API eksplisit dari `b09-bilreg-api`, menyimpannya ke `EMREC_Label` dan `EMREC_Notif`, tanpa modifikasi pada `a005_emr2backend` legacy.

### Architecture Impact

Perlu penambahan endpoint API push terstruktur untuk hasil lab (PK `06`, PA `11`, Mikrobiologi `22`) pada `a054_emr25_api` (`LabelController` / `LabelAgg`) serta adapter HTTP client (`EmrOptions`) di `b09-bilreg-api`.

### Resolved By

User (sesi Gap Closure `/grill-me` bersama `ica-analyst`)

### Resolved Date

2026-11-30

---

## GAP-003

Status: CLOSED

### Decision

Mencakup seluruh tiga disiplin laboratorium pada `a054_emr25_api`: **Patologi Klinik (PK — Label `06`)**, **Patologi Anatomi (PA — Label `11`)**, dan **Mikrobiologi (Micro — Label `22`)**. Untuk PK (`06`), endpoint push di `a054_emr25_api` membentuk representasi HTML (`KetHtml`) setara `GenHTMLFromHasilLab` dari payload terstruktur Bilreg; sedangkan PA (`11`) dan Mikrobiologi (`22`) membentuk `KetJson` + `KetFile` yang selaras dengan format jalur Oware dan viewer `c001_emr2_frontend` lalu menyimpannya ke `EMREC_Label`.

### Rationale

Ketiga disiplin laboratorium sudah didukung pada MyHospital Web dan jalur bridging Oware; pemusatan ketiganya di `a054_emr25_api` menjaga konsistensi stack modern dan mencegah kesenjangan tampilan di Timeline/Arsip EMR.

### Impact

Seluruh hasil lab non-Oware (PK, PA, dan Mikrobiologi) akan tampil di EMR pada kategori label dan format tampilan yang konsisten dengan hasil dari jalur bridging Oware tanpa perubahan pada `a005_emr2backend`.

### Architecture Impact

Perlu pemetaan kontrak DTO dari `LabResultDocumentModel` + `LabOrderModel` (berdasarkan `LaboratoryServiceType`) ke kontrak endpoint `a054_emr25_api` serta builder domain label (`LabelAgg`) untuk PK (`06`), PA (`11`), dan Mikrobiologi (`22`).

### Resolved By

User (sesi Gap Closure `/grill-me` bersama `ica-analyst`)

### Resolved Date

2026-11-30

---

## GAP-004

Status: CLOSED

### Decision

Koeksistensi hybrid Oware + Non-Oware dijamin melalui: (1) guard pada `b09-bilreg-api` agar pemicu outbound EMR hanya aktif untuk hasil non-Oware (`ResultSource != ExternalLis`), dan (2) mekanisme *idempotent replace* di `a054_emr25_api` (`LabelWriter.Save`: `Delete(ReffId, LabelTypeId)` + `Insert`) yang aman terhadap pemanggilan ulang `LabelBL.GenerateFromMr` di `a005_emr2backend` (karena `GenerateFromMr` hanya menimpa `ReffID` yang ada pada tabel legacy atau sudah void).

### Rationale

Rumah sakit dapat menjalankan sebagian pemeriksaan via bridging Oware dan sebagian lain via input manual MyHospital Web secara bersamaan. Guard sumber hasil mencegah pengiriman ganda, dan pola `LabelWriter` pada `a054_emr25_api` sudah menjamin tidak ada duplikasi di `EMREC_Label`.

### Impact

Jalur bridging Oware eksisting tetap berjalan normal tanpa regresi maupun duplikasi label, berdampingan dengan jalur non-Oware dari MyHospital Web.

### Architecture Impact

Memanfaatkan `LabelWriter.Save` di `a054_emr25_api` dengan kunci `ReffId = BillingTindakanId` (`TU...`) + `LabelTypeId` (`06`/`11`/`22`) yang konsisten dengan konvensi `EMREC_Label`.

### Resolved By

User (sesi Gap Closure `/grill-me` bersama `ica-analyst`)

### Resolved Date

2026-11-30

---

## GAP-005

Status: CLOSED

### Decision

Setiap amandemen hasil laboratorium yang diverifikasi ulang (`VersionNo + 1`, status `Verified`) memicu kembali pengiriman push ke `a054_emr25_api` melalui antrean outbox yang sama, dan `LabelWriter.Save` di `a054_emr25_api` melakukan ***idempotent replace*** pada label eksisting berdasarkan `(ReffId, LabelTypeId)` sehingga selalu menampilkan versi terbaru tanpa duplikasi.

### Rationale

Menjamin klinisi di EMR selalu melihat versi hasil laboratorium terverifikasi terbaru tanpa menumpuk label duplikat untuk satu transaksi pemeriksaan yang sama.

### Impact

Hasil amandemen otomatis menyegarkan isi label di EMR begitu diverifikasi ulang oleh verifikator.

### Architecture Impact

Endpoint push di `a054_emr25_api` menggunakan `LabelWriter.Save` dengan kunci stabil `(ReffId = BillingTindakanId, LabelTypeId)` lintas versi dokumen.

### Resolved By

User (sesi Gap Closure `/grill-me` bersama `ica-analyst`)

### Resolved Date

2026-11-30

---

## GAP-006

Status: CLOSED

### Decision

**Notifikasi hasil lab ke EMR (`EMREC_Notif`)** disertakan dalam cakupan perubahan ini (dipicu oleh `a054_emr25_api` saat label hasil lab berhasil disimpan, setara perilaku Oware). Sedangkan fitur **popover histori pemeriksaan (`HasilLabController.ListHistoriPemeriksaan`)** untuk hasil non-Oware dicatat sebagai tindak lanjut terpisah (*out of scope* untuk perubahan ini).

### Rationale

Notifikasi hasil lab langsung memberikan nilai klinis kepada DPJP melalui `NotifContext` yang sudah tersedia di `a054_emr25_api` tanpa menambah coupling database ke Bilreg, sedangkan `ListHistoriPemeriksaan` membutuhkan integrasi baca lintas sistem tersendiri.

### Impact

DPJP di EMR menerima notifikasi hasil lab baru dan melihat label hasil lengkap di Timeline/Arsip; tren grafik popover khusus parameter non-Oware belum aktif pada tahap ini dan dicatat sebagai backlog terpisah.

### Architecture Impact

Command handler di `a054_emr25_api` memicu `NotifContext` (`NotifWriter` / `EMREC_Notif`) secara terintegrasi setelah label berhasil disimpan.

### Resolved By

User (sesi Gap Closure `/grill-me` bersama `ica-analyst`)

### Resolved Date

2026-11-30

---

## GAP-007

Status: CLOSED

### Decision

Menerapkan ***graceful skip*** (tidak mengantrekan pengiriman ke EMR dan tidak menimbulkan error) apabila order laboratorium berasal dari pasien eksternal (*walk-in* tanpa kunjungan EMR) atau tidak memiliki `BillingTindakanId` (`TU`) yang valid.

### Rationale

EMR hanya menampilkan label yang terikat pada kunjungan dan transaksi tindakan (`ta_trs_tdk_umum`) yang sah. Melakukan *graceful skip* mencegah kegagalan validasi `ID TU invalid` dan *retry loop* permanen pada outbox.

### Impact

Verifikasi hasil lab untuk pasien eksternal / non-TU tetap berjalan mulus di MyHospital Web tanpa error antrean EMR.

### Architecture Impact

Pemicu outbox di `b09-bilreg-api` wajib menerapkan aturan filter/guard terhadap `BillingTindakanId` (wajib terisi dan valid) serta konteks pasien eksternal sebelum membuat item antrean.

### Resolved By

User (sesi Gap Closure `/grill-me` bersama `ica-analyst`)

### Resolved Date

2026-11-30

---

## OQ-001

Status: CLOSED

### Decision

Label hasil lab ke EMR untuk input non-Oware **hanya digenerate saat status hasil mencapai `Verified`** (dan diperbarui kembali saat re-`Verified` setelah amandemen).

### Rationale

Menjamin klinisi di EMR hanya mengonsumsi hasil pemeriksaan laboratorium yang telah diverifikasi dan sah secara medis.

### Impact

Hasil yang masih berstatus `Recorded` (belum diverifikasi) tidak memunculkan label sementara di EMR.

### Architecture Impact

Titik integrasi pemicu outbox di `b09-bilreg-api` ditempatkan pada alur verifikasi hasil (`LabResultVerifyCmd`).

### Resolved By

User (sesi Gap Closure `/grill-me` bersama `ica-analyst`)

### Resolved Date

2026-11-30

---

## OQ-002

Status: CLOSED

### Decision

Cakupan mencakup seluruh disiplin laboratorium: **Patologi Klinik (PK — Label `06`)**, **Patologi Anatomi (PA — Label `11`)**, dan **Mikrobiologi (Micro — Label `22`)**.

### Rationale

Ketiga disiplin sudah didukung penuh di MyHospital Web dan jalur bridging Oware sehingga perilaku EMR harus seragam untuk semua jenis hasil lab.

### Impact

Seluruh hasil lab non-Oware (PK, PA, Micro) akan ter-generate sebagai label dengan tipe yang sesuai di EMR.

### Architecture Impact

Arsitektur integrasi perlu merancang pemetaan payload dan routing endpoint EMR berdasarkan `LaboratoryServiceType` (`ClinicalPathology`, `AnatomicalPathology`, `Microbiology`).

### Resolved By

User (sesi Gap Closure `/grill-me` bersama `ica-analyst`)

### Resolved Date

2026-11-30

---

## OQ-003

Status: CLOSED

### Decision

Memilih **Option B — Push granular terstruktur dari `b09-bilreg-api` ke API EMR `a054_emr25_api` (`D:\Project.Aktif\_emr\a054_emr25_api`)** untuk seluruh disiplin (PK `06`, PA `11`, Mikrobiologi `22`) dan notifikasi (`EMREC_Notif`), tanpa menyentuh `a005_emr2backend`, didukung mekanisme outbox non-blocking dengan retry otomatis di `b09-bilreg-api`.

### Rationale

Batas kepemilikan data lebih bersih (EMR tidak membaca langsung tabel `BILRG_LabResult*`), seluruh pengembangan sisi EMR terpusat pada codebase modern .NET (`a054_emr25_api` yang sudah berbagi `EMREC_Label` & `EMREC_Notif` serta memiliki `LabelWriter` idempoten), eksekusi ringan per transaksi lab, independen dari `HasilLabID` legacy, dan tahan terhadap gangguan sementara EMR.

### Impact

Perubahan dilakukan pada dua repositori modern .NET: `b09-bilreg-api` (outbox + HTTP gateway via `EmrOptions`) dan `a054_emr25_api` (`D:\Project.Aktif\_emr\a054_emr25_api`, endpoint push label & notifikasi). Tidak ada perubahan kode pada `a005_emr2backend`.

### Architecture Impact

Memerlukan spesifikasi kontrak API baru di `a054_emr25_api` (`LabelController` + `LabelAgg` + `NotifContext`), desain outbox + background worker di `b09-bilreg-api`, serta verifikasi kompatibilitas format `KetHtml` (PK) dan `KetJson` (PA/Micro) terhadap viewer `c001_emr2_frontend`.

### Resolved By

User (sesi Gap Closure `/grill-me` bersama `ica-analyst`)

### Resolved Date

2026-11-30

---

## OQ-004

Status: CLOSED

### Decision

**Notifikasi hasil lab ke EMR (`EMREC_Notif` melalui `a054_emr25_api`)** termasuk dalam cakupan perubahan ini; **popover histori pemeriksaan (`ListHistoriPemeriksaan`)** tidak termasuk dalam cakupan saat ini dan dicatat sebagai tindak lanjut terpisah.

### Rationale

Memberikan notifikasi klinis setara Oware dengan memanfaatkan `NotifContext` yang sudah tersedia di `a054_emr25_api` tanpa memperluas ruang lingkup ke integrasi query historis lintas database.

### Impact

DPJP mendapatkan notifikasi hasil lab baru di EMR, sementara fitur popover tren pemeriksaan untuk hasil non-Oware dijadwalkan terpisah.

### Architecture Impact

Command handler di `a054_emr25_api` memicu pembuatan notifikasi ke `EMREC_Notif` saat label hasil lab disimpan.

### Resolved By

User (sesi Gap Closure `/grill-me` bersama `ica-analyst`)

### Resolved Date

2026-11-30

---

## OQ-005

Status: CLOSED

### Decision

Menerapkan ***graceful skip*** tanpa error untuk hasil lab dari pasien eksternal (*walk-in*) atau order yang tidak memiliki `BillingTindakanId` (`TU`).

### Rationale

EMR hanya mengelola label untuk kunjungan pasien yang memiliki transaksi tindakan (`TU`) aktif; skip secara aman mencegah kegagalan berulang di antrean outbound.

### Impact

Proses verifikasi hasil lab pasien eksternal/non-TU tetap berhasil tanpa menghasilkan error atau item gagal di antrean outbox EMR.

### Architecture Impact

Validasi prasyarat sebelum enqueue di `b09-bilreg-api` mengecualikan order eksternal / tanpa `BillingTindakanId`.

### Resolved By

User (sesi Gap Closure `/grill-me` bersama `ica-analyst`)

### Resolved Date

2026-11-30

---

# 9. Architecture Applicability

## Decision

ARCHITECTURE-REQUIRED *(Dikonfirmasi oleh `ica-architect` pada 2026-11-30)*

## Rationale

Perubahan ini memperkenalkan batas integrasi baru lintas sistem antara `b09-bilreg-api` (`LabResultFeature`) dan `a054_emr25_api` (`D:\Project.Aktif\_emr\a054_emr25_api` — `LabelAgg` & `NotifContext`), melibatkan keputusan teknis signifikan terkait kontrak push terstruktur (PK `06`, PA `11`, Mikrobiologi `22`), kompatibilitas format `KetHtml`/`KetJson` dengan `c001_emr2_frontend`, koeksistensi hybrid Oware + non-Oware pada `EMREC_Label`, idempotensi amandemen versi hasil, serta isolasi kegagalan (*outbox* / *retry*).

---

# 10. Planning Readiness

## Readiness Checklist

- [x] All critical gaps resolved
- [x] All required decisions recorded
- [x] All blocking open questions resolved
- [x] Architecture can be finalized or updated

## Status

READY-FOR-PLANNING

## Notes

Seluruh kesenjangan (`GAP-001` s.d. `GAP-007`) dan pertanyaan terbuka (`OQ-001` s.d. `OQ-005`) telah ditutup (`CLOSED`) dengan keputusan lengkap. Gate **`READY-FOR-PLANNING`** dan keputusan **`ARCHITECTURE-REQUIRED`** telah disetujui oleh **`ica-architect`** pada 2026-11-30 sebagai dasar penyusunan [LAB-EMR-HASIL-LAB-LABEL-ARCHITECTURE.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/LAB-EMR-HASIL-LAB-LABEL-ARCHITECTURE.md).

READY-FOR-PLANNING means that feasibility is sufficiently resolved for the Architecture skill to finalize or update the target architecture. It does not mean that architecture is complete or that the architecture step may be skipped. Planning begins only after the required architecture work is complete.

---

# 11. References

Referenced artifacts:

- ISSUE: [LAB-EMR-HASIL-LAB-LABEL-ISSUE.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/LAB-EMR-HASIL-LAB-LABEL-ISSUE.md)
- DOMAIN: [lab-domain.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/lab-domain.md)
- FEATURE: [LAB-EMR-HASIL-LAB-LABEL-FEATURE.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/LAB-EMR-HASIL-LAB-LABEL-FEATURE.md)
- RELATED FEATURE: [OC-LAB-HASIL-LAB-FEATURE.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/OC-LAB-HASIL-LAB-FEATURE.md)

Referenced codebase locations:

- [GenLabelEmrService.cs](file:///D:/Project.Aktif/_hospital_web/a046_oware_ordermiddlewareapi/Oware.Infrastructure/ServicesEmr/GenLabelEmrService.cs)
- [ResultLabPaEmrService.cs](file:///D:/Project.Aktif/_hospital_web/a046_oware_ordermiddlewareapi/Oware.Infrastructure/ServicesEmr/ResultLabPaEmrService.cs)
- [ResultLabMicroEmrService.cs](file:///D:/Project.Aktif/_hospital_web/a046_oware_ordermiddlewareapi/Oware.Infrastructure/ServicesEmr/ResultLabMicroEmrService.cs)
- [ResultRepo.cs](file:///D:/Project.Aktif/_hospital_web/a046_oware_ordermiddlewareapi/Oware.Infrastructure/Repos/ResultRepo.cs)
- [LabelController.cs](file:///D:/Project.Aktif/_emr/a005_emr2backend/Emr2.Api/Controllers/LabelController.cs)
- [LabelV2Controller.cs](file:///D:/Project.Aktif/_emr/a005_emr2backend/Emr2.Api/Controllers/LabelV2Controller.cs)
- [LabelBL.cs](file:///D:/Project.Aktif/_emr/a005_emr2backend/Emr2.Domain/LegacyLib/LabelDomain/BL/LabelBL.cs)
- [HasilLabController.cs](file:///D:/Project.Aktif/_emr/a005_emr2backend/Emr2.Api/Controllers/HasilLabController.cs)
- [HasilLabBridgeDal.cs](file:///D:/Project.Aktif/_emr/a005_emr2backend/Emr2.Domain/LegacyLib/HasilLabDomain/Dal/HasilLabBridgeDal.cs)
- [HasilLabICSDal.cs](file:///D:/Project.Aktif/_emr/a005_emr2backend/Emr2.Domain/LegacyLib/HasilLabDomain/Dal/HasilLabICSDal.cs)
- [arsipKomponen.js](file:///D:/Project.Aktif/_emr/c001_emr2_frontend/assets/js/arsip/arsipKomponen.js)
- [LabResultRecordCmd.cs](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/src/bilreg/Bilreg.Application/LabContext/LabResultFeature/UseCases/LabResultRecordCmd.cs)
- [LabResultVerifyCmd.cs](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/src/bilreg/Bilreg.Application/LabContext/LabResultFeature/UseCases/LabResultVerifyCmd.cs)
- [LabResultAmendCmd.cs](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/src/bilreg/Bilreg.Application/LabContext/LabResultFeature/UseCases/LabResultAmendCmd.cs)
- [LabResultDocumentDal.cs](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/src/bilreg/Bilreg.Infrastructure/LabContext/LabResultFeature/LabResultDocumentDal.cs)
- [LabOrderModel.cs](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/src/bilreg/Bilreg.Domain/LabContext/LabOrderFeature/LabOrderModel.cs)
- [LabelController.cs (emr25)](file:///D:/Project.Aktif/_emr/a054_emr25_api/Emr25.Api/Controllers/LabelController.cs)
- [LabelDal.cs (emr25)](file:///D:/Project.Aktif/_emr/a054_emr25_api/Emr25.Infrastructure/ChartContext/LabelAgg/LabelDal.cs)
- [LabelWriter.cs (emr25)](file:///D:/Project.Aktif/_emr/a054_emr25_api/Emr25.Application/ChartContext/LabelAgg/Workers/LabelWriter.cs)
- [NotifDal.cs (emr25)](file:///D:/Project.Aktif/_emr/a054_emr25_api/Emr25.Infrastructure/NotifContext/NotifAgg/NotifDal.cs)
- [Emr25Options.cs](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/src/bilreg/Bilreg.Infrastructure/Shared/Helpers/Emr25Options.cs)
- [EmrLabelGateway.cs](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/src/bilreg/Bilreg.Infrastructure/IgdContext/Integration/EmrLabelGateway.cs)

Referenced documents:

- [lab-integration.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/lab-integration.md)
- [OC-LAB-HASIL-LAB.md](file:///D:/Project.Aktif/_hospital_web/b21-myhosweb-system/outcomes/OC-LAB-HASIL-LAB.md)
