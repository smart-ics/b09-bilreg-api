---
Title: Test Package - Generasi Label Hasil Laboratorium ke EMR untuk Input Non-Bridging Oware
Code: LAB-EMR-HASIL-LAB-LABEL
Artifact: TEST-PACKAGE
Version: 1.1
LastUpdated: 2026-12-01
Status: READY-FOR-EXECUTION
Target Plan: LAB-EMR-HASIL-LAB-LABEL-IMPLEMENTATION-PLAN.md
---

# 1. Overview & Objective

Dokumen ini merupakan **TEST-PACKAGE** resmi untuk memvalidasi implementasi fitur **Generasi Label Hasil Laboratorium ke EMR untuk Input Non-Bridging Oware** (`LAB-EMR-HASIL-LAB-LABEL`) pada ekosistem MyHospital Web (`c012_myhospital_web` / `b09-bilreg-api`) dan EMR (`a054_emr25_api` / `c001_emr2_frontend`).

### Tujuan Pengujian

Memastikan secara menyeluruh bahwa:
1. Hasil pemeriksaan laboratorium yang diinput melalui MyHospital Web tanpa *bridging* Oware (untuk disiplin **Patologi Klinik / PK**, **Patologi Anatomi / PA**, dan **Mikrobiologi / Micro**) otomatis ter-generate menjadi label hasil laboratorium pada lini masa (*timeline*) dan arsip pasien di EMR saat hasil berstatus **`Verified`**, disertai notifikasi klinis untuk DPJP.
2. Hasil yang masih berstatus `Recorded` (belum diverifikasi) tidak memunculkan label sementara di EMR.
3. Amandemen hasil yang diverifikasi ulang memperbarui label EMR secara idempoten tanpa menimbulkan duplikasi label.
4. Pemeriksaan untuk pasien eksternal (*walk-in*) atau tanpa transaksi tindakan kunjungan (`TU`) ditangani dengan *graceful skip* tanpa error.
5. Gangguan ketersediaan layanan EMR tidak menggagalkan proses verifikasi di MyHospital Web, dan label tetap terkirim otomatis setelah EMR kembali pulih.
6. Jalur *bridging* Oware tetap berjalan normal tanpa regresi maupun duplikasi label.

Dokumen ini disusun agar dapat dieksekusi oleh penguji manusia (*QA, Trainer, Dokter Penguji, Analis Lab, atau Product Owner*) tanpa memerlukan pengetahuan arsitektur internal.

---

# 2. Scope & Testing Principles

## 2.1 Lingkup Pengujian

- **In-Scope**:
  - Verifikasi hasil laboratorium non-Oware di MyHospital Web (`PK`, `PA`, `Mikrobiologi`) dan kemunculan label (`06`, `11`, `22`) di Timeline/Arsip EMR serta notifikasi hasil lab (`N2`).
  - Perilaku saat status `Recorded` (sebelum `Verified`), saat amandemen & re-`Verified`, serta saat status tagihan *Blocked by Billing*.
  - *Graceful skip* untuk pasien eksternal (*walk-in*) / order tanpa nomor tindakan (`TU`).
  - Pemulihan pengiriman (*retry* otomatis) saat layanan EMR sempat tidak aktif.
  - Koeksistensi dengan hasil laboratorium dari jalur *bridging* Oware.
- **Out-of-Scope**:
  - Fitur *popover* grafik histori per parameter pemeriksaan di EMR untuk hasil non-Oware (dicatat sebagai tindak lanjut terpisah).
  - Perubahan proses pada aplikasi desktop/legacy `a005_emr2backend`.

## 2.2 Prinsip Pengujian

- **Berorientasi Perilaku yang Teramati (*Observable Behavior*)**: Penguji memverifikasi tampilan label di EMR, rincian parameter, status *Verified*, penanda nilai abnormal/kritis, serta notifikasi dokter.
- **Tester-Agnostic**: Langkah pengujian dapat dijalankan melalui antarmuka MyHospital Web dan EMR, serta dibantu pengecekan data di database bila diperlukan.

---

# 3. Environment & Prerequisites

## 3.1 Kebutuhan Lingkungan

1. **MyHospital Web Frontend (`c012_myhospital_web`)** berjalan aktif (misal `http://localhost:5173`).
2. **Bilreg Backend (`b09-bilreg-api`)** berjalan aktif dengan konfigurasi:
   - `Emr:BaseApiUrl` mengarah ke instance `a054_emr25_api` yang aktif.
   - `EmrLabelOutbound:WorkerEnabled = true`.
3. **EMR 2.5 Backend (`a054_emr25_api`)** berjalan aktif dan terhubung ke database operasional yang sama.
4. **EMR Frontend (`c001_emr2_frontend`)** berjalan aktif untuk melihat Timeline/Arsip pasien dan notifikasi dokter.
5. **Target Database** (`hospital_pkl` atau `hospital` di `dev.smart-ics.com`) sudah memiliki tabel `BILRG_LabEmrLabelOutboundQueue`.
6. **Akun Uji**:
   - Akun **Analis Laboratorium** (hak akses input hasil lab di MyHospital Web).
   - Akun **Dokter Sp.PK / Verifikator Lab** (hak akses `doktersppk` atau `lab.result.verify`).
   - Akun **Dokter Pengirim / DPJP** di EMR (untuk melihat Timeline/Arsip dan notifikasi hasil lab).

## 3.2 Kebutuhan Data Uji (Test Data)

| ID Data Uji | Skenario | Keterangan |
|---|---|---|
| `DATA-PK-NON-OWARE` | Order Lab PK Internal (Rawat Jalan/Inap/IGD) | Order lab PK berstatus `Collected` dengan `BillingTindakanId` (`TU...`) aktif, mencakup parameter bernilai Normal dan Abnormal/Kritis (misal `L`, `H`, atau `CR`). |
| `DATA-PA-NON-OWARE` | Order Lab PA Internal | Order lab PA berstatus `Collected` dengan `BillingTindakanId` (`TU...`) aktif. |
| `DATA-MICRO-NON-OWARE` | Order Lab Mikrobiologi Internal | Order lab Mikrobiologi berstatus `Collected` dengan `BillingTindakanId` (`TU...`) aktif. |
| `DATA-WALKIN-EXT` | Order Pasien Eksternal (*Walk-In*) | Order lab pasien luar tanpa kunjungan EMR. |
| `DATA-BLOCKED-BILL` | Order Lab PK dengan Tagihan Belum Lunas | Order lab PK pada kunjungan dengan status tagihan *Blocked* di Tata Rekening. |
| `DATA-OWARE-LIS` | Order Lab dengan Hasil dari Bridging Oware | Order lab yang hasilnya masuk melalui middleware Oware. |

---

# 4. Test Execution Sequence

```mermaid
flowchart TD
    T1["TC-LEHL-04: Status Recorded (Belum Verified)"] --> T2["TC-LEHL-01: Verifikasi PK Non-Oware -> Label 06 + Notif N2"]
    T2 --> T3["TC-LEHL-05: Amandemen & Re-Verifikasi PK -> Idempoten"]
    T4["TC-LEHL-02: Verifikasi PA Non-Oware -> Label 11 + Notif N2"]
    T5["TC-LEHL-03: Verifikasi Micro Non-Oware -> Label 22 + Notif N2"]
    T6["TC-LEHL-06: Graceful Skip Pasien Eksternal / Non-TU"]
    T7["TC-LEHL-07: Tagihan Blocked -> Label Tetap Tampil di EMR"]
    T8["TC-LEHL-08: Resiliensi EMR Down -> Retry Otomatis"]
    T9["TC-LEHL-09: Regresi Jalur Bridging Oware"]
```

---

# 5. Test Cases

### TC-LEHL-01: Verifikasi Hasil Lab Patologi Klinik (PK) Non-Oware Menghasilkan Label `06` dan Notifikasi EMR

- **Traceability**: AC-01, AC-02, AC-03
- **Objective**: Memastikan hasil pemeriksaan Patologi Klinik (PK) yang diinput manual di MyHospital Web dan diverifikasi menghasilkan label `06` di EMR dengan tampilan lengkap serta notifikasi untuk dokter pengirim.
- **Preconditions**:
  1. Gunakan data uji `DATA-PK-NON-OWARE` (status `Collected`, memiliki nomor `TU...` dan dokter pengirim).
  2. Layanan `b09-bilreg-api` dan `a054_emr25_api` aktif.
- **Steps**:
  1. Login sebagai **Analis Laboratorium** di MyHospital Web.
  2. Buka modul **Laboratorium → Hasil Lab**, pilih order `DATA-PK-NON-OWARE`.
  3. Input nilai parameter (minimal 1 nilai normal dan 1 nilai di luar rentang rujukan/kritis), lalu simpan (`Recorded`).
  4. Login sebagai **Dokter Sp.PK / Verifikator Lab**, buka order tersebut, isi catatan ekspertise (jika ada), lalu klik **Verifikasi** (`Verified`).
  5. Tunggu hingga siklus worker outbound berjalan (maksimal ±15–20 detik).
  6. Login sebagai **Dokter Pengirim / DPJP** di EMR (`c001_emr2_frontend`), buka **Timeline / Arsip** pasien terkait serta daftar notifikasi.
- **Expected Result**:
  1. Pada Timeline/Arsip EMR pasien muncul entri label baru bertipe **Lab (`06`)** untuk nomor transaksi `TU...` tersebut.
  2. Detail label menampilkan tabel hasil lab lengkap: nomor order/TU dengan tanda centang **Verified**, identitas pasien/registrasi, dokter pengirim, dokter verifikator, tanggal hasil, catatan/ekspertise, dan seluruh parameter uji beserta nilai, satuan, dan rentang rujukan.
  3. Parameter dengan flag abnormal/kritis (`L`, `H`, `LL`, `HH`, `CR`, `*`, `**`) tampil dengan penanda warna merah (*highlight* bahaya). *(Notifikasi `EMREC_Notif` `N2` ditunda ke fase terpisah sesuai keputusan Product Owner 2026-12-01.)*

---

### TC-LEHL-02: Verifikasi Hasil Lab Patologi Anatomi (PA) Non-Oware Menghasilkan Label `11` dan Notifikasi EMR

- **Traceability**: AC-01, AC-02, AC-03
- **Objective**: Memastikan hasil pemeriksaan Patologi Anatomi (PA) yang diinput manual dan diverifikasi di MyHospital Web menghasilkan label `11` di EMR.
- **Preconditions**: Gunakan data uji `DATA-PA-NON-OWARE`.
- **Steps**:
  1. Login sebagai **Analis Lab**, input hasil naratif PA (makroskopis, mikroskopis, kesimpulan, saran) untuk `DATA-PA-NON-OWARE`, lalu simpan.
  2. Login sebagai **Verifikator Lab**, lakukan **Verifikasi** hasil PA tersebut.
  3. Tunggu ±15–20 detik, lalu buka **Timeline / Arsip** pasien di EMR.
- **Expected Result**:
  1. Pada Timeline/Arsip EMR muncul label hasil PA (`LabelTypeId = 11`) dengan `ReffId` sesuai nomor `TU...` dan `KetFile` berisi ID dokumen hasil.
  2. Isi detail label memuat ringkasan/JSON laporan PA sesuai data yang diinput di MyHospital Web.

---

### TC-LEHL-03: Verifikasi Hasil Lab Mikrobiologi (Micro) Non-Oware Menghasilkan Label `22` dan Notifikasi EMR

- **Traceability**: AC-01, AC-02, AC-03
- **Objective**: Memastikan hasil pemeriksaan Mikrobiologi yang diinput manual dan diverifikasi di MyHospital Web menghasilkan label `22` di EMR.
- **Preconditions**: Gunakan data uji `DATA-MICRO-NON-OWARE`.
- **Steps**:
  1. Login sebagai **Analis Lab**, input hasil Mikrobiologi (spesimen, observasi/kultur/kepekaan antibiotik, kesimpulan, saran) untuk `DATA-MICRO-NON-OWARE`, lalu simpan.
  2. Login sebagai **Verifikator Lab**, lakukan **Verifikasi** hasil Mikrobiologi tersebut.
  3. Tunggu ±15–20 detik, lalu buka **Timeline / Arsip** pasien di EMR.
- **Expected Result**:
  1. Pada Timeline/Arsip EMR muncul label hasil Mikrobiologi (`LabelTypeId = 22`) dengan `ReffId` sesuai nomor `TU...` dan `KetFile` berisi ID dokumen hasil.
  2. Isi detail label memuat data hasil Mikrobiologi sesuai data yang diinput di MyHospital Web.

---

### TC-LEHL-04: Hasil Masih Berstatus `Recorded` (Belum Diverifikasi) Tidak Membentuk Label di EMR

- **Traceability**: AC-01 (Trigger Gate)
- **Objective**: Memastikan hasil yang baru diinput oleh analis (`Recorded`) dan belum diverifikasi oleh Sp.PK/verifikator tidak memunculkan label di EMR.
- **Preconditions**: Order lab PK/PA/Micro non-Oware berstatus `Collected`.
- **Steps**:
  1. Login sebagai **Analis Lab**, input nilai hasil pemeriksaan dan simpan (status menjadi **`Recorded`**). Jangan lakukan verifikasi.
  2. Tunggu ±30 detik, lalu periksa **Timeline / Arsip** pasien di EMR dan tabel antrean `BILRG_LabEmrLabelOutboundQueue`.
- **Expected Result**:
  1. Tidak ada label baru yang terbentuk di Timeline/Arsip EMR untuk pemeriksaan tersebut.
  2. Tidak ada item antrean baru yang masuk ke `BILRG_LabEmrLabelOutboundQueue` selama status masih `Recorded`.

---

### TC-LEHL-05: Amandemen Hasil Terverifikasi Memperbarui Label EMR Secara Idempoten Tanpa Duplikasi

- **Traceability**: AC-04
- **Objective**: Memastikan ketika hasil yang sudah `Verified` diamandemen dan diverifikasi ulang (`VersionNo + 1`), label di EMR diperbarui ke versi terbaru tanpa menghasilkan entri ganda.
- **Preconditions**: Order dari `TC-LEHL-01` (atau `TC-LEHL-02`/`TC-LEHL-03`) sudah berstatus `Verified` dan labelnya sudah tampil di EMR.
- **Steps**:
  1. Di MyHospital Web, lakukan **Amandemen** pada hasil yang sudah `Verified` tersebut dengan mengisi alasan amandemen.
  2. Ubah salah satu nilai parameter atau catatan ekspertise, lalu simpan (`Recorded`).
  3. Login sebagai **Verifikator Lab** dan lakukan **Verifikasi** ulang terhadap versi baru tersebut.
  4. Tunggu ±15–20 detik, lalu periksa **Timeline / Arsip** pasien di EMR.
- **Expected Result**:
  1. Di Timeline/Arsip EMR hanya terdapat **1 (satu)** label untuk nomor `TU...` dan tipe label tersebut (tidak ada duplikasi).
  2. Nilai/catatan pada detail label EMR menampilkan nilai terbaru hasil amandemen.

---

### TC-LEHL-06: *Graceful Skip* untuk Pasien Eksternal (*Walk-In*) dan Order Tanpa `BillingTindakanId` (`TU`)

- **Traceability**: AC-06
- **Objective**: Memastikan verifikasi hasil lab untuk pasien eksternal (*walk-in*) tetap berhasil di MyHospital Web tanpa memicu pengiriman gagal/error ke EMR.
- **Preconditions**: Gunakan data uji `DATA-WALKIN-EXT`.
- **Steps**:
  1. Login sebagai **Analis Lab**, input hasil pemeriksaan untuk `DATA-WALKIN-EXT` dan simpan.
  2. Login sebagai **Verifikator Lab**, lakukan **Verifikasi** hasil tersebut.
  3. Periksa respons verifikasi di UI serta cek tabel `BILRG_LabEmrLabelOutboundQueue`.
- **Expected Result**:
  1. Proses verifikasi di MyHospital Web **berhasil** tanpa pesan error.
  2. Tidak ada item antrean gagal atau *retry loop* di `BILRG_LabEmrLabelOutboundQueue` untuk order pasien eksternal tersebut.

---

### TC-LEHL-07: Hasil Terverifikasi dengan Tagihan Belum Lunas (*Blocked by Billing*) Tetap Membentuk Label di EMR

- **Traceability**: Constraint #4 (Pemisahan Akses Klinis dan Tagihan)
- **Objective**: Memastikan penahanan tagihan di Tata Rekening tidak menghalangi terbentuknya label hasil lab untuk konsumsi klinis DPJP di EMR.
- **Preconditions**: Gunakan data uji `DATA-BLOCKED-BILL`.
- **Steps**:
  1. Input dan verifikasi hasil lab untuk `DATA-BLOCKED-BILL` di MyHospital Web.
  2. Tunggu ±15–20 detik, lalu periksa **Timeline / Arsip** pasien di EMR.
- **Expected Result**:
  1. Label hasil laboratorium tetap terbentuk dan dapat dibaca oleh DPJP di Timeline/Arsip EMR meskipun status rilis administratif/billing pasien masih tertahan (*Blocked*).

---

### TC-LEHL-08: Resiliensi saat Layanan EMR Tidak Tersedia (*Downtime*) & Pemulihan Otomatis

- **Traceability**: AC-05
- **Objective**: Memastikan verifikasi hasil lab di MyHospital Web tetap berhasil ketika `a054_emr25_api` sedang mati/tidak dapat dijangkau, dan label otomatis terkirim setelah `a054_emr25_api` hidup kembali.
- **Preconditions**: Order lab PK non-Oware siap diverifikasi; penguji memiliki akses untuk menghentikan dan menyalakan kembali layanan `a054_emr25_api` di lingkungan uji.
- **Steps**:
  1. Hentikan sementara layanan `a054_emr25_api`.
  2. Di MyHospital Web, input dan lakukan **Verifikasi** hasil lab.
  3. Amati UI MyHospital Web dan status antrean di `BILRG_LabEmrLabelOutboundQueue` setelah ±20 detik.
  4. Nyalakan kembali layanan `a054_emr25_api` dan tunggu 1–2 siklus worker (±30 detik).
  5. Periksa status antrean di `BILRG_LabEmrLabelOutboundQueue` dan **Timeline / Arsip** pasien di EMR.
- **Expected Result**:
  1. Pada langkah 2, verifikasi di MyHospital Web **tetap berhasil** tanpa error yang memblokir pengguna.
  2. Pada langkah 3, item antrean tercatat `Failed` dengan `RetryCount` bertambah dan `LastError` tercatat.
  3. Pada langkah 5 (setelah EMR pulih), status item berubah menjadi `Succeeded` dan label hasil lab muncul lengkap di Timeline/Arsip EMR.

---

### TC-LEHL-09: Regresi & Koeksistensi Jalur Bridging Oware (`ExternalLis`)

- **Traceability**: AC-07
- **Objective**: Memastikan hasil lab yang berasal dari *bridging* Oware (`ResultSource = ExternalLis`) tidak diproses ganda oleh antrean outbound baru dan tetap tampil normal di EMR.
- **Preconditions**: Gunakan data uji `DATA-OWARE-LIS`.
- **Steps**:
  1. Proses hasil lab melalui jalur *bridging* Oware untuk `DATA-OWARE-LIS`.
  2. Periksa tabel `BILRG_LabEmrLabelOutboundQueue` dan **Timeline / Arsip** pasien di EMR.
- **Expected Result**:
  1. Label hasil lab dari jalur Oware tampil normal seperti sebelumnya.
  2. Tidak terdapat duplikasi label untuk transaksi `TU...` tersebut di EMR, dan tidak ada item antrean ganda dari `b09-bilreg-api` untuk hasil `ExternalLis`.

---

# 6. Execution & Defect Reporting Guidance

- Saat pengujian dijalankan, setiap hasil dicatat pada artefak **`LAB-EMR-HASIL-LAB-LABEL-TEST-EXECUTION.md`** (`PASS` / `FAIL` beserta bukti screenshot/ID transaksi).
- Jika ditemukan kasus **`FAIL`**, laporkan temuan melalui **`ica-issuer`** untuk dibuatkan **`ISSUE (BUG)`** formal sebelum masuk ke investigasi dan perbaikan.
- Gate **`TEST PASSED`** hanya dapat diberikan apabila seluruh skenario (`TC-LEHL-01` s.d. `TC-LEHL-09`) berstatus **`PASS`**.
