# ISSUE

## Metadata

ID: ISSUE-BILREG-ADMISI-RAJAL-IMPLICIT-DISTRIBUTED-TRANSACTION-BUG-001
Type: BUG
Status: OPEN
Title: Gagal Menyimpan Registrasi Rawat Jalan dengan Error Implicit Distributed Transactions

## Source

Reported By: Arf (Laporan Pengujian / Operasional Registrasi Rawat Jalan - MyHospital Web)
Reported Date: 2026-12-08

## Description

Pada proses penyimpanan Registrasi Rawat Jalan (Registrasi Langsung melalui halaman Registration Assistance di MyHospital Web), sistem gagal menyimpan data registrasi dan menampilkan pesan error bahwa implicit distributed transactions belum diaktifkan (`Implicit distributed transactions have not been enabled. If you're intentionally starting a distributed transaction, set TransactionManager.ImplicitDistributedTransactions to true.`).

## Desired Outcome

1. Proses penyimpanan Registrasi Rawat Jalan (Registrasi Langsung maupun alur registrasi terkait) dapat diselesaikan dan tersimpan dengan sukses tanpa error transaksi terdistribusi.
2. Pengguna menerima konfirmasi bahwa registrasi berhasil disimpan sesuai alur operasional normal.

## Current Situation

1. Pengguna membuka halaman **Registration Assistance** (`Registrasi Langsung` — tidak membuat antrean atau klaim Loket) pada MyHospital Web (`Tanggal Bisnis: 06 Juni 2024`, `Tanggal Sistem: 08 Desember 2026`).
2. Konteks pasien telah dipilih (`ALEX RUDIANTORO, TN`, `Patient: 337502200003556`, `MR: 00-00-35-56`), beserta data kunjungan (`POLI BEDAH`, dokter `dr. NATASHA AURELLIA HARTANTO, Sp.B, M.Biomed`, jadwal `10:00 - 15:30`) dan data administrasi (`Cara Masuk Pasien: DATANG SENDIRI`, `Karcis: POLIKLINIK DOKTER SPES`, `Rp 1.000`).
3. Saat pengguna melakukan aksi simpan registrasi, muncul notifikasi error merah di kanan atas:
   `Gagal menyimpan registrasi. Implicit distributed transactions have not been enabled. If you're intentionally starting a distributed transaction, set TransactionManager.ImplicitDistributedTransactions to true.`
4. Registrasi tidak berhasil disimpan.

## Evidence

1. **Tangkapan layar MyHospital Web (`Registration Assistance` - `Registrasi Langsung`)**:
   - Menampilkan toast error: `Gagal menyimpan registrasi. Implicit distributed transactions have not been enabled. If you're intentionally starting a distributed transaction, set TransactionManager.ImplicitDistributedTransactions to true.`
   - Konteks form pada saat kejadian:
     - Pasien: `ALEX RUDIANTORO, TN` (`337502200003556` / `00-00-35-56`)
     - Layanan: `POLI BEDAH`
     - Dokter Pemeriksa: `dr. NATASHA AURELLIA HARTANTO, Sp.B, M.Biomed` (`10:00 - 15:30`)
     - Cara Masuk Pasien: `DATANG SENDIRI`
     - Karcis: `POLIKLINIK DOKTER SPES` (`Rp 1.000`)

## Notes

- Pesan toast `Gagal menyimpan registrasi.` dipicu pada alur penyimpanan registrasi di frontend (`useRegistrasiActions.ts`) dengan pesan error yang dikembalikan oleh backend API.
