# BUG-INVESTIGATION

## Context

- **Issue:** `ISSUE-BILREG-ADMISI-RAJAL-IMPLICIT-DISTRIBUTED-TRANSACTION-BUG-001` (`docs/contexts/admisi/ADMISI-RAJAL-IMPLICIT-DISTRIBUTED-TRANSACTION-BUG-ISSUE.md`)
- **Problem Summary:** Penyimpanan Registrasi Rawat Jalan (Registrasi Langsung pada halaman *Registration Assistance* di MyHospital Web) gagal dengan error `Implicit distributed transactions have not been enabled. If you're intentionally starting a distributed transaction, set TransactionManager.ImplicitDistributedTransactions to true.` setelah perubahan pola manajemen koneksi database pada sebagian DAL di backend `b09-bilreg-api`.

---

## Current State

1. Ketika petugas melakukan penyimpanan Registrasi Langsung Rawat Jalan di MyHospital Web (`Registration Assistance`), frontend mengirimkan permintaan simpan registrasi ke backend `b09-bilreg-api` (alur `RegJalanWalkInCommand`).
2. Di dalam backend, seluruh operasi persistensi registrasi dibungkus dalam satu `TransactionScope` (`TransHelper.NewScope()`).
3. Saat proses persistensi mengeksekusi penyimpanan billing karcis/tindakan melalui `TrsBillingRepo`, koneksi database dibuka melalui `ISqlConnectionScope` (`SqlConnectionScope` dengan lifetime *Scoped* per HTTP request) dan **tetap terbuka (`Open`)** hingga akhir request.
4. Segera setelah itu, masih dalam `TransactionScope` yang sama, alur registrasi memanggil repository berikutnya (seperti tindakan, jurnal akuntansi, remote cetak, dan antrean outbound EMR) yang membuka koneksi baru secara langsung (`new SqlConnection(...)`).
5. Karena terdapat dua koneksi `SqlConnection` yang aktif bersamaan dalam satu ambient `TransactionScope`, .NET `System.Transactions` mencoba menaikkan transaksi lokal menjadi *Distributed Transaction* (MSDTC). Karena `TransactionManager.ImplicitDistributedTransactions` secara default bernilai `false`, sistem melempar `System.NotSupportedException` dan seluruh registrasi gagal disimpan.

---

## Problem Analysis

### 1. Observasi Alur Eksekusi (`RegJalanWalkInCommand`)
Di dalam blok `using (var trans = TransHelper.NewScope())` pada alur simpan registrasi rawat jalan:
1. Persistensi awal (`Reg`, `RegAktif`, `Antrian`, `PasienTracker`, `AntrianMap`) menggunakan pola koneksi berumur pendek (*open-on-demand, close-after-use* via `using var conn = new SqlConnection(...)`). Setiap koneksi ditutup dan dikembalikan ke *connection pool* sebelum operasi berikutnya dimulai, sehingga transaksi tetap berupa transaksi lokal (*Lightweight Transaction Manager*).
2. Persistensi billing (`TrsBillingRepo` -> `TrsBillingDal` dan `TrsBilling2Dal`) memanggil `ISqlConnectionScope.GetConnection()`. Koneksi yang diperoleh di-enlist ke `Transaction.Current` dan **tidak ditutup** setelah perintah SQL selesai dieksekusi (koneksi baru ditutup saat `SqlConnectionScope.Dispose()` di akhir HTTP request).
3. Persistensi lanjutan di dalam `TransactionScope` yang sama (`TindakanRepo`, `JurnalRepo`, `RemoteCetakRepo`, `EmrAntrianOutboundEnqueueService`) masih menggunakan pola `using var conn = new SqlConnection(...)`. Pembukaan koneksi baru sementara koneksi milik `SqlConnectionScope` masih dalam keadaan `Open` langsung memicu eskalasi ke MSDTC.

### 2. Konteks Historis & Akar Penyebab (Root Cause)
- **Sebelum commit `ad87cad3` dan `48d1c36a`**: Seluruh DAL di `b09-bilreg-api` menggunakan pola `using var conn = new SqlConnection(ConnStringHelper.Get(_opt))`. Dengan eksekusi berurutan (*sequential*) dan *connection string* yang seragam, ADO.NET memakai ulang koneksi dan transaksi lokal dari *connection pool* sehingga tidak pernah terjadi eskalasi MSDTC.
- **Asal-usul `ISqlConnectionScope` (commit `ad87cad3`)**: Pada `BedReadinessTransactionDal` dan `BedReadinessCorrectionDal`, sebelumnya terdapat penggunaan `SqlBulkCopy` di dalam `TransactionScope` yang memicu eskalasi MSDTC. Pada commit `ad87cad3`, `SqlBulkCopy` sebenarnya sudah diganti menjadi eksekusi batch Dapper biasa, namun bersamaan dengan itu diperkenalkan `ISqlConnectionScope` pada 5 DAL `BedUsageContext` serta 3 command (`PakaiBedTransferCommand`, `TransferToWardWaitingListCommand`, dan kemudian `PakaiBedVoidCommand`).
- **Pada masalah sebelumnya (`INPATIENT-BATAL-BED-DISTRIBUTED-TRANSACTION-BUG`)**: Karena 5 DAL di `BedUsageContext` (`BedOperationalDal`, `BedReadinessCorrectionDal`, `BedReadinessTransactionDal`, `WaitingListDal`, `PakaiBedDal`) menahan koneksi tetap terbuka melalui `ISqlConnectionScope`, ketika `PakaiBedVoidCommand` memanggil `RoomChargeDal` (yang memakai `using var conn = new SqlConnection(...)`) di dalam `TransactionScope` yang sama, terjadi bentrok dua koneksi aktif bersamaan yang memicu error MSDTC.
- **Pada commit `48d1c36a` (*fix(pakai-bed): void active room charge on cancelled bed using single connection scope (#389)*)**: Untuk mengatasi bentrok di `PakaiBedVoidCommand`, 7 DAL tambahan—termasuk DAL lintas-konteks yang dipakai luas seperti `TrsBillingDal`, `TrsBilling2Dal`, dan `AuditLogDal`—ikut diubah ke `ISqlConnectionScope` (total 12 DAL).
- **Efek domino**: Karena `TrsBillingDal`, `TrsBilling2Dal`, dan `AuditLogDal` digunakan bersama oleh banyak konteks lain (Admisi Rawat Jalan, IGD, Penjualan Poli, Tata Rekening, BHP Ranap), perubahan parsial tersebut memindahkan bentrok pola koneksi (*mixed connection lifecycle*: long-lived `ISqlConnectionScope` vs short-lived `using var conn`) ke seluruh alur transaksi lain yang mencampur DAL tersebut dengan DAL reguler.

### 3. Verifikasi Keamanan Pola Koneksi Berumur Pendek pada Seluruh 12 DAL
Hasil verifikasi terhadap seluruh 12 DAL berbasis `ISqlConnectionScope` dan command pemanggilnya menunjukkan:
- **Tidak ada eksekusi paralel**: Tidak ditemukan penggunaan `Task.WhenAll` atau eksekusi DB paralel di dalam `TransactionScope` pada `BedUsageContext`, `ChargeContext`, maupun `PaymentContext`.
- **Tidak ada `#TempTable` lintas method DAL**: Tabel sementara (`#RevertedBangsals` dan `#RoomingInPairs` pada `PakaiBedDal`) dibuat, digunakan, dan langsung dihapus (`DROP TABLE`) di dalam satu batch SQL tunggal pada satu eksekusi query yang sama.
- **Penanganan transaksi lokal manual**: Terdapat operasi di `PakaiBedDal` (`VoidBedAndRoomChargeAsync` dan `VoidRoomingInBabyAsync`) yang membuka transaksi lokal (`conn.BeginTransaction()`). Ketika dipanggil di dalam ambient `TransactionScope` (`Transaction.Current != null`), operasi tersebut tidak boleh memulai `BeginTransaction()` lokal (agar tidak terjadi error *parallel transactions*), melainkan cukup mengeksekusi query langsung menggunakan koneksi berumur pendek (`using var conn`) di bawah kendali ambient `TransactionScope`.

---

## Affected Components

### 1. Bounded Contexts / Modules
- **AdmisiContext** (`b09-bilreg-api`): Registrasi Rawat Jalan (walk-in, booking, ubah kunjungan, ubah jaminan) dan Registrasi IGD (`RegJalanWalkInCommand`, `RegJalanByBookingCmd`, `RegJalanUbahKunjunganCmd`, `RegJalanUbahJaminanCmd`, `RegDaruratCreateCmd`).
- **PaymentContext** (`b09-bilreg-api`): `TrsBillingFeature` (`TrsBillingDal`, `TrsBilling2Dal`), `TataRekeningFeature` (`BilrgTataRekeningDal`, `TaRegistrasi3Dal`), `AlokasiPembayaranFeature`.
- **BedUsageContext & ChargeContext** (`b09-bilreg-api`): `PakaiBedFeature`, `BedOperationalFeature`, `WaitingListFeature`, `RoomChargeFeature`, `BhpRanapFeature`.
- **SalesContext** (`b09-bilreg-api`): Alur yang memanggil `TrsBillingRepo` di dalam `TransactionScope` (misalnya `PenjualanPoliVoidCmd`).
- **Shared Infrastructure** (`b09-bilreg-api`): `ISqlConnectionScope` / `SqlConnectionScope`, `AuditLogDal`.

### 2. Komponen yang Saat Ini Memakai `ISqlConnectionScope` (12 DAL & 3 Command)
- **12 DAL**:
  - `BedOperationalDal`, `BedReadinessCorrectionDal`, `BedReadinessTransactionDal`, `PakaiBedDal`, `WaitingListDal`
  - `RoomChargeDal`, `RoomChargeKomponenDal`
  - `BilrgTataRekeningDal`, `TaRegistrasi3Dal`
  - `TrsBillingDal`, `TrsBilling2Dal`
  - `AuditLogDal`
- **3 Application Command (`BedUsageContext`)**:
  - `PakaiBedTransferCommand`, `PakaiBedVoidCommand`, `TransferToWardWaitingListCommand`
- **Infrastruktur & Registrasi DI**:
  - `ISqlConnectionScope`, `SqlConnectionScope`, registrasi DI di `InfrastructureService`, serta unit test khusus koneksi scoped.

### 3. UI Areas
- **MyHospital Web (`c012_myhospital_web`)**: Halaman *Registration Assistance* (`Registrasi Langsung` maupun alur registrasi rawat jalan lain yang memanggil `useRegistrasiActions.ts`), serta layar operasional lain yang memicu command transaksi yang mencampur kedua pola DAL tersebut.

---

## Impact Assessment

- **Business Impact (Tinggi / Blocker):** Pasien rawat jalan tidak dapat didaftarkan melalui MyHospital Web (*Registrasi Langsung*), menghentikan operasional loket admisi dan berpotensi berdampak pada alur registrasi booking, IGD, dan transaksi billing lainnya.
- **Operational Impact (Tinggi):** Petugas admisi tidak dapat menyelesaikan pendaftaran pasien dan hanya menerima pesan error teknis (`Implicit distributed transactions have not been enabled`) tanpa solusi workaround di sisi UI.
- **Technical Impact (Tinggi — Cross-Cutting):** Ketidakkonsistenan pola lifecycle koneksi (`ISqlConnectionScope` vs `using var conn`) menciptakan defect sistemik yang akan terus berulang setiap kali sebuah use case menggabungkan DAL berbasis `ISqlConnectionScope` (terutama DAL bersama seperti `TrsBillingDal` dan `AuditLogDal`) dengan DAL berbasis `new SqlConnection` di dalam satu `TransactionScope`.

---

## Assumptions

- **ASM-001:** Seluruh DAL di `b09-bilreg-api` yang terlibat dalam satu `TransactionScope` mengakses database SQL Server yang sama menggunakan *connection string* yang identik (`ConnStringHelper.Get(_opt)`).
- **ASM-002:** Pemanggilan DAL di dalam `TransactionScope` pada alur admisi, billing, dan bed usage dilakukan secara berurutan (*sequential*), bukan paralel (`Task.WhenAll`).
- **ASM-003:** Sistem tidak bertujuan menggunakan *Distributed Transaction* (MSDTC) untuk transaksi internal dalam satu database tunggal.

---

## Open Questions

- **OQ-001 [CLOSED]:** Apakah terdapat alur di dalam `BedUsageContext`, `ChargeContext`, atau `TataRekeningFeature` (termasuk `PakaiBedVoidCommand` dan fitur bed operasional lainnya) yang menjalankan operasi database secara **paralel** atau membutuhkan *session-scoped temporary table* lintas panggilan DAL yang secara eksplisit mewajibkan satu koneksi terbuka panjang (`ISqlConnectionScope`)?
  - **Decision:** Tidak ada alur yang membutuhkan koneksi terbuka panjang lintas panggilan DAL. Seluruh operasi DB di dalam `TransactionScope` berjalan berurutan (*sequential*), penggunaan `#TempTable` bersifat lokal dalam satu batch query tunggal, dan penyebab historis eskalasi MSDTC (`SqlBulkCopy`) sudah tidak digunakan lagi. Operasi DAL yang memiliki transaksi manual lokal cukup melewati pembukaan transaksi manual ketika sudah berada di dalam ambient `TransactionScope`.
  - **Rationale:** Terverifikasi langsung melalui inspeksi codebase pada seluruh 12 DAL dan command di `BedUsageContext`, `ChargeContext`, serta `PaymentContext`.
  - **Impact:** Seluruh 12 DAL dan 3 command `PakaiBed` aman dikembalikan ke pola koneksi standar *open-on-demand & close-after-use*.
  - **Architecture Impact:** Tidak memerlukan mekanisme *scoped long-lived connection* khusus.
  - **Resolved By:** Hasil eksplorasi codebase & konfirmasi Arf
  - **Resolved Date:** 2026-12-08

- **OQ-002 [CLOSED]:** Apakah `ISqlConnectionScope` tetap dipertahankan sebagai utilitas opsional untuk kasus khusus, atau dipensiunkan sepenuhnya agar seluruh codebase konsisten memakai satu pola lifecycle koneksi?
  - **Decision:** Kembalikan seluruh 12 DAL dan 3 command `PakaiBed` ke pola standar *open-on-demand & close-after-use*, serta **hapus penuh** abstraksi `ISqlConnectionScope`, implementasi `SqlConnectionScope`, beserta registrasi DI dan test khususnya.
  - **Rationale:** Mempertahankan sebagian DAL dengan `ISqlConnectionScope` atau membiarkan utilitas tersebut tetap terdaftar di DI berisiko memicu kembali error eskalasi MSDTC yang sama apabila di masa depan dipakai bersama DAL standar dalam satu `TransactionScope`.
  - **Impact:** Seluruh codebase `b09-bilreg-api` kembali memiliki satu konvensi tunggal manajemen koneksi database.
  - **Architecture Impact:** Mengembalikan konvensi akses data ke pola standar Bilreg yang sudah mapan tanpa memperkenalkan komponen arsitektur baru.
  - **Resolved By:** Arf
  - **Resolved Date:** 2026-12-08

---

## Alternative Evaluation

### Opsi A: Menyeragamkan DAL ke Pola Koneksi Berumur Pendek (*Open-on-Demand & Close-After-Use*)
Menyeragamkan DAL yang saat ini memakai `ISqlConnectionScope` (dimulai dari DAL bersama dan DAL yang terlibat dalam transaksi lintas modul) kembali ke pola buka-eksekusi-tutup per operasi, dengan tetap menjaga agar transaksi lokal manual (`BeginTransaction`) tidak dibuka ketika sudah berada di dalam ambient `TransactionScope`.
- **Kelebihan:**
  - Langsung konsisten dengan mayoritas besar codebase `b09-bilreg-api` (ratusan DAL lain tidak perlu disentuh).
  - Menghilangkan bentrok koneksi terbuka ganda secara menyeluruh baik di Admisi Rawat Jalan, IGD, Penjualan, maupun `PakaiBedVoidCommand`.
  - Tidak menahan koneksi database terbuka sepanjang durasi HTTP request (lebih hemat *connection pool*).
- **Kelemahan / Risiko:**
  - Perlu verifikasi bahwa tidak ada use case di `BedUsageContext`/`ChargeContext` yang menjalankan query paralel di dalam `TransactionScope` atau bergantung pada `#TempTable` lintas method DAL (lihat `OQ-001`).

### Opsi B: Memigrasikan Seluruh DAL di `b09-bilreg-api` ke `ISqlConnectionScope`
Mengubah ratusan DAL di seluruh bounded context agar semuanya memakai `ISqlConnectionScope`.
- **Kelebihan:** Pola koneksi seragam di seluruh sistem.
- **Kelemahan / Risiko:**
  - Cakupan perubahan sangat masif, berisiko regresi tinggi, dan memakan waktu lama.
  - Menahan satu koneksi tetap terbuka sepanjang seluruh HTTP request (termasuk saat ada panggilan HTTP eksternal/SignalR/proses non-DB), yang dapat menurunkan skalabilitas *connection pool*.

### Opsi C: Mengaktifkan `TransactionManager.ImplicitDistributedTransactions = true` (MSDTC)
Mengizinkan eskalasi transaksi terdistribusi pada runtime .NET.
- **Kelebihan:** Tidak perlu mengubah DAL.
- **Kelemahan / Risiko:**
  - Menyembunyikan cacat manajemen koneksi (anti-pattern untuk satu database).
  - Membutuhkan konfigurasi layanan MSDTC di level OS/server SQL (dan tidak didukung secara native di lingkungan non-Windows/container tertentu), serta menambah overhead performa yang signifikan.

### Opsi D: Workaround Mengubah Urutan Panggilan di `RegJalanWalkInCommand`
Memindahkan pemanggilan `_trsBillingRepo.SaveChanges(...)` ke posisi paling akhir sebelum `trans.Complete()`.
- **Kelebihan:** Perubahan sangat kecil untuk satu use case.
- **Kelemahan / Risiko:**
  - Sangat rapuh dan tidak menyelesaikan akar masalah.
  - Alur lain yang memanggil `TrsBillingRepo` atau `AuditLogDal` sebelum DAL lain (seperti `RegJalanByBookingCmd`, `RegDaruratCreateCmd`, `RegJalanUbahKunjunganCmd`, dll.) akan tetap gagal.

---

## Recommended Decision

Mengadopsi **Opsi A** secara menyeluruh:
1. Menyeragamkan seluruh akses data yang berpartisipasi dalam ambient `TransactionScope` ke pola koneksi tunggal **buka saat dibutuhkan dan tutup segera setelah operasi selesai** (*open-on-demand, close-after-use*).
2. Mempensiunkan dan menghapus mekanisme *scoped long-lived connection* agar tidak terjadi lagi percampuran pola lifecycle koneksi di seluruh modul.
3. Memastikan operasi akses data yang memiliki pengelolaan transaksi lokal mandiri menghormati ambient `TransactionScope` yang sedang aktif tanpa membuka transaksi lokal bertumpuk.

---

## Decision

Menetapkan **Opsi A** dengan seluruh *open questions* tertutup (`OQ-001` CLOSED, `OQ-002` CLOSED):
1. Mengembalikan seluruh 12 DAL dan 3 command pada konteks `BedUsageContext`, `ChargeContext`, `PaymentContext`, dan `Shared` yang saat ini bergantung pada *scoped long-lived connection* ke pola standar *open-on-demand & close-after-use* dalam transaksi berurutan.
2. Memastikan seluruh operasi di `BedUsageContext` yang memiliki mekanisme transaksi lokal mandiri tetap kompatibel ketika dijalankan di dalam ambient `TransactionScope` (tidak memulai transaksi lokal ganda dan langsung menutup koneksi seusai operasi).
3. Menghapus penuh komponen *scoped long-lived connection* beserta registrasi dependency injection-nya agar pola koneksi di seluruh `b09-bilreg-api` kembali seragam dan mencegah terulangnya defect eskalasi MSDTC di masa mendatang.
4. Menolak Opsi B (migrasi masif ratusan DAL dan menahan koneksi terlalu lama), Opsi C (mengaktifkan MSDTC untuk satu database), dan Opsi D (workaround urutan pemanggilan yang rapuh).

---

## Decision Rationale

1. **Menghilangkan Akar Masalah secara Sistemik & Permanen:** Menghapus percampuran dua pola lifecycle koneksi di seluruh 12 DAL dan menghapus komponen *scoped long-lived connection* memastikan baik modul Admisi Rawat Jalan, IGD, Penjualan, Tata Rekening, maupun Rawat Inap (`PakaiBed` transfer/void/waiting list) berjalan konsisten di atas transaksi lokal ADO.NET *connection pooling* tanpa eskalasi MSDTC.
2. **Terbukti Aman terhadap Alur Rawat Inap (`PakaiBed`):** Hasil verifikasi menunjukkan tidak ada eksekusi paralel maupun `#TempTable` lintas panggilan DAL, sehingga pola *open-on-demand & close-after-use* dengan penghormatan terhadap ambient `TransactionScope` menjaga sifat atomik pembatalan/transfer bed dan void *room charge*.
3. **Kembali ke Konvensi Standar Tanpa Beban Arsitektur Baru:** Selaras dengan ratusan DAL lain di `b09-bilreg-api`, lebih hemat penggunaan *connection pool*, dan memiliki cakupan perubahan yang terukur serta mudah diverifikasi.

---

## Architecture Applicability

### Decision

**ARCHITECTURE-NOT-REQUIRED**

### Rationale

Ditetapkan oleh `ica-architect` (2026-12-08):
- Seluruh *open questions* (`OQ-001` dan `OQ-002`) telah berstatus `CLOSED` dengan keputusan terverifikasi terhadap codebase.
- Perbaikan tidak memperkenalkan komponen baru, entitas domain baru, skema database baru (zero DDL/migration), maupun batas integrasi baru; perubahan murni mengembalikan 12 DAL dan 3 command ke pola koneksi standar *open-on-demand & close-after-use* (`using var conn = new SqlConnection(ConnStringHelper.Get(_opt))`) di bawah ambient `TransactionScope` serta mempensiunkan `ISqlConnectionScope` / `SqlConnectionScope`.
- Dokumen `ARCHITECTURE` existing pada fitur Rawat Inap yang sebelumnya mencantumkan `ISqlConnectionScope` (`INPATIENT-TRANSFER-BED-TIMEOUT-DESYNC-ARCHITECTURE.md` dan `INPATIENT-BATAL-BED-KEMBALI-BANGSAL-LAMA-ARCHITECTURE.md`) diselaraskan oleh `ica-architect` agar tidak bertentangan dengan penghapusan `ISqlConnectionScope`.
- Tidak diperlukan dokumen `ARCHITECTURE` target-state baru untuk perbaikan bug ini; tahapan SDLC langsung dilanjutkan ke penyusunan **IMPLEMENTATION-PLAN**.
