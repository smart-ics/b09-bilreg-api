# BUG-INVESTIGATION

## Context

Issue: [ADMISI-RAJAL-WALKIN-DOUBLE-ANTRIAN-BUG-ISSUE.md](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/docs/contexts/admisi/ADMISI-RAJAL-WALKIN-DOUBLE-ANTRIAN-BUG-ISSUE.md) (`ISSUE-BILREG-ADMISI-RAJAL-WALKIN-DOUBLE-ANTRIAN-BUG-001`)  
Problem Summary: Pada registrasi langsung Rawat Jalan (walk-in, tanpa booking) melalui MyHospital Web (`RG00891618`, pasien `AROFIQ, TN`), sistem mengalokasikan nomor antrian `1` (`T1`) yang sudah digunakan pasien lain (`TARMI, NY`), dan di EMR 2.0 terbentuk dua entri antrian pada layanan Poliklinik tujuan maupun Periksa Awal — yaitu entri `T1` (`NoAntrianLain = 1`, `RegID = ''`, `BookingID = '-'`, tampil badge `Booking`) dan entri `T5` (`NoAntrianLain = 5`, `RegID = 'RG00891618'`, `BookingID = ''`).

---

## Current State

1. **Alokasi Nomor Antrian Bersama (`ta_no_antrian_map`)**:
   - Baik MyHospital Web (`b09-bilreg-api`) maupun FO Desktop menggunakan tabel detail `ta_no_antrian_map` sebagai sumber utama alokasi nomor antrian per kombinasi dokter, layanan, tanggal jadwal, dan jam jadwal.
   - FO Desktop membuat baris detail pada `ta_no_antrian_map` tanpa membuat baris header pada `ta_no_antrian_map_hdr` (kolom `fs_kd_antrian_map` kosong).
   - Saat registrasi langsung Rawat Jalan (`RegJalanWalkInCommand`) di `b09-bilreg-api` berjalan untuk jadwal yang belum memiliki header di `ta_no_antrian_map_hdr`, resolver antrian (`AntrianMapWithRegResolver`) membuat objek header baru melalui factory `AntrianMapModel`, yang langsung mengisi slot kosong dari 1 hingga `MaxPasien` (*seeding*) sebelum memeriksa detail yang sudah tersimpan di `ta_no_antrian_map`.
   - Saat penyimpanan (`SaveChanges`), repositori menghapus detail `ta_no_antrian_map` berdasarkan composite key `(dokter, layanan, tanggal, jam)` lalu menuliskan ulang seluruh slot dari objek baru tersebut.
2. **Pengiriman Data Antrian ke EMR (`b09-bilreg-api` → `a054_emr25_api`)**:
   - Setelah registrasi walk-in berhasil, `b09-bilreg-api` mengantrekan pengiriman data antrian ke `Emr25` (`POST /api/Dashboard/addReg`) dengan membawa `NoAntrian` hasil alokasi (`1`) dan `BookingId` bernilai string strip literal `"-"`.
   - `Emr25` (`AddRegHandler`, `DasboardBuilder`, dan `AddAntrianAwalWorker`) menyimpan nilai `BookingId = "-"` apa adanya ke kolom `BookingID` pada tabel `EMREC_AntrianDetil` untuk antrian poliklinik tujuan (`StatusAntrian = 1` / Daftar) dan layanan Periksa Awal (`_AWAL`, `StatusAntrian = 2` / Hadir).
3. **Pengolahan Data Antrian di EMR (`a005_emr2backend`)**:
   - `Emr20` mengolah antrian setelah data masuk ke EMR.
   - Di `Emr20`, mekanisme `RevertRegBooking` pada agregat antrian memeriksa apakah suatu baris merupakan antrian booking dengan pengecekan `detil.BookingID.Trim() == string.Empty`. Jika tidak kosong, sistem menganggap baris tersebut berasal dari booking dan mengosongkan `RegID` (`CleanRegId()`), bukan mencabut baris antrian tersebut.
   - Ketika proses registrasi antrian di `Emr20` (`QueAddRegHandler`) berjalan ulang terhadap `RG00891618` dengan data antrian legacy (`ta_trs_antrian` bernomor `5`), baris awal yang `RegID`-nya sudah dikosongkan tidak lagi cocok dengan `RG00891618`, sehingga `Emr20` menambahkan baris antrian baru dengan `NoAntrianLain = 5` dan `BookingID = ''`.

---

## Problem Analysis

Investigasi terhadap kode sumber lintas repository (`b09-bilreg-api`, `a054_emr25_api`, `a005_emr2backend`) dan bukti data `EMREC_AntrianDetil` mengidentifikasi **tiga temuan yang saling berantai**:

### Temuan 1 — Detail `ta_no_antrian_map` dari FO Tidak Pernah Dibaca Sebelum Seeding (`b09-bilreg-api`)
- **Bukti**:
  - Pada `AntrianMapWithRegResolver` (dan pola identik pada `AntrianMapWithBookingResolver`), kode sudah merencanakan fallback untuk memuat detail dari DB (`ListDetil`) apabila `antrianMap.ListMap` masih kosong, baru kemudian memanggil `SeedingMap()` jika detail di DB juga kosong.
  - Namun, factory `AntrianMapModel.CreateFromJadwal` dan `AntrianMapModel.CreateFromEffective` **langsung memanggil `SeedingMap()` di dalam factory**.
  - Akibatnya, saat header `ta_no_antrian_map_hdr` belum ada (karena 4 pasien sebelumnya `BO0163332A`, `BO0163336A`, `BO0163338A`, `BO0163356A` dibuat lewat FO), `antrianMap.ListMap.Any()` sudah bernilai `true` sejak awal. Blok pemuatan `ListDetil` menjadi *dead code* dan tidak pernah dieksekusi.
  - Resolver menganggap slot `1` kosong, memberikan `NoUrut = 1` (`T1`) kepada `AROFIQ, TN` (`RG00891618`), lalu `SaveChanges` menimpa detail `ta_no_antrian_map` pada jadwal tersebut.
- **Risiko Tambahan pada Pencocokan `ListDetil`**:
  - Query `ListDetil` dan `DeleteByComposite` membandingkan `fs_jam_jadwal` secara eksak dengan format `"HH:mm"` (5 karakter), sedangkan definisi kolom `ta_no_antrian_map.fs_jam_jadwal` bertipe `VARCHAR(8)` dengan default `'00:00:00'`. Jika FO menyimpan format `"HH:mm:ss"` atau terdapat spasi tepi pada kode dokter/layanan/jam, data detail FO tetap berisiko tidak terbaca meskipun bug *dead code* sudah diperbaiki.

### Temuan 2 — Nilai Sentinel `BookingId = "-"` pada Registrasi Non-Booking Disimpan Mentah ke EMR (`b09-bilreg-api` → `a054_emr25_api`)
- **Bukti**:
  - Pada bukti `EMREC_AntrianDetil`, baris pertama yang masuk (`NoAntrian = 5` di Poli dan `NoAntrian = 147` di Periksa Awal) memiliki `NoAntrianLain = 1`, `StatusAntrian = 1` (Poli) / `2` (Periksa Awal), dan **`BookingID = '-'`** (strip literal).
  - Pada `RegJalanWalkInCommand` (serta `RegDaruratCreateCmd` dan `RegJalanUbahKunjunganCmd`), payload `AddAntrianEmrByRegCommand` mengisi `BookingId` dengan `"-"` untuk registrasi tanpa booking.
  - Pada `Emr25` (`DasboardBuilder.Add(RegBilregDto)` dan `AddAntrianAwalWorker`), meskipun `isValidBooking` sudah mengecualikan `"-"` untuk keperluan pencocokan, nilai `BookingId = "-"` tetap ditulis mentah ke properti `DashboardPasienModel.BookingId` dan tersimpan ke `EMREC_AntrianDetil`.
  - Di UI EMR 2.0, keberadaan nilai non-kosong pada `BookingID` (`'-'`) disertai `RegID` kosong menyebabkan kartu antrian tampil dengan badge **`Booking`**.

### Temuan 3 — Salah Klasifikasi `BookingID = '-'` sebagai Booking oleh `RevertRegBooking` Memicu Entri Ganda (`a005_emr2backend`)
- **Bukti**:
  - Di seluruh codebase `Emr25` dan `Emr20`, satu-satunya jalur yang dapat mengosongkan `RegID` menjadi `''` sambil mempertahankan baris `EMREC_AntrianDetil` tetap aktif adalah `AntrianModel.RevertRegBooking` → `CleanRegId()` di `Emr20`.
  - Karena `BookingID` bernilai `'-'`, guard `detil.BookingID.Trim() == string.Empty` bernilai `false`. Baris walk-in `NoAntrian = 5` (Poli) dan `NoAntrian = 147` (Periksa Awal) diperlakukan sebagai antrian booking sehingga `RegID`-nya dikosongkan.
  - Pemanggilan `QueAddRegHandler` berikutnya tidak menemukan `RegID = 'RG00891618'` pada baris lama, lalu membuat baris baru `NoAntrian = 6` (Poli) dan `NoAntrian = 148` (Periksa Awal) dengan `NoAntrianLain = 5` (dari `ta_trs_antrian`) dan `BookingID = ''`.
  - Pada branch `master` `Emr20` terbaru, commit `33f42c9c` (2026-11-19) sudah mengganti pemanggilan `QueAddRegHandler` ke overload rekonsiliasi berbasis `Revoke` (tidak lagi memanggil `RevertRegBooking`), namun method `RevertRegBooking` sendiri masih belum menganggap `"-"` sebagai booking kosong, dan **terindikasi kuat** instance `Emr20` di lingkungan operasional saat kejadian masih menjalankan build sebelum `33f42c9c` atau terdapat jalur pemanggil `AddRegister` dari sistem legacy yang memicu `QueAddRegHandler`.

---

## Affected Components

1. **`b09-bilreg-api` (In-Scope — AdmisiContext: AntrianFeature & RegFeature)**:
   - Domain model alokasi antrian (`AntrianMapModel`)
   - Resolver alokasi antrian untuk registrasi dan booking (`AntrianMapWithRegResolver`, `AntrianMapWithBookingResolver`)
   - Repositori & DAL pemetaan antrian (`AntrianMapRepo`, `AntrianMapDetilDal`) serta tabel `ta_no_antrian_map` / `ta_no_antrian_map_hdr`
   - Use case registrasi non-booking yang mengirim payload ke EMR (`RegJalanWalkInCommand`, `RegDaruratCreateCmd`, `RegJalanUbahKunjunganCmd`)
2. **`a054_emr25_api` (In-Scope — DashboardContext: DashboardAgg, khusus alur `AddReg`)**:
   - Pemrosesan penerimaan registrasi dari Bilreg (`AddRegHandler`, `DasboardBuilder`, `AddAntrianAwalWorker`) yang menulis ke tabel `EMREC_AntrianDetil`
3. **`a005_emr2backend` (Out-of-Scope — DashboardContext: AntrianFeature) & FO Legacy (Out-of-Scope)**:
   - Terdampak secara hilir akibat menerima `BookingID = '-'` dari `Emr25`, namun tidak masuk cakupan modifikasi kode pada penyelesaian isu ini.
4. **UI & Operasional**:
   - Tampilan nomor antrian di MyHospital Web (`registrasi_rajal`)
   - Tampilan kartu antrian Poliklinik dan Periksa Awal di EMR 2.0

---

## Impact Assessment

- **Business Impact**:
  - Pasien menerima nomor antrian yang bentrok dengan pasien lain (`T1`), berpotensi menimbulkan kebingungan pemanggilan pasien dan ketidaknyamanan layanan di poliklinik.
  - Data antrian yang menumpuk/ganda pada Periksa Awal dan Poliklinik mengganggu akurasi pemantauan jumlah kunjungan dan status layanan pasien.
- **Operational Impact**:
  - Petugas Periksa Awal dan perawat poli melihat dua kartu antrian untuk satu pasien (`T1` berlabel `Booking` dan `T5`), sehingga rawan salah pilih kartu saat asesmen awal atau pemanggilan pasien.
  - Data detail `ta_no_antrian_map` milik pasien FO sebelumnya berisiko terhapus/tertimpa ketika registrasi MyHospital Web pertama kali membuat header jadwal yang sama.
- **Technical Impact**:
  - Terjadi inkonsistensi nomor antrian antar tabel (`ta_no_antrian_map` vs `ta_trs_antrian` vs `EMREC_AntrianDetil`).
  - Kontrak data `BookingId` tidak seragam antar layanan (`"-"` vs `""`), memicu perilaku salah tafsir pada layanan hilir (`Emr20`).

---

## Assumptions

- **ASM-001**: Registrasi yang dibuat melalui MyHospital Web tidak diedit melalui FO Desktop.
- **ASM-002**: Tabel `ta_no_antrian_map` merupakan sumber kebenaran bersama (*shared source of truth*) untuk slot nomor antrian antara FO Desktop dan MyHospital Web selama masa koeksistensi.
- **ASM-003**: Pengiriman data antrian dari `BilregApi` ke EMR selalu melalui `Emr25`, sedangkan `Emr20` mengolah antrian setelah data masuk ke EMR (serta menangani jalur integrasi legacy apabila masih aktif).
- **ASM-004**: Untuk registrasi tanpa booking (walk-in / darurat), semantik `BookingId` yang valid pada EMR (`EMREC_AntrianDetil`) adalah string kosong (`""`), bukan tanda strip (`"-"`).

---

## Open Questions

Seluruh pertanyaan terbuka telah ditutup:

- **OQ-001 (CLOSED — Codebase Evidence)**: Format `fs_jam_jadwal` pada tabel `ta_no_antrian_map` yang ditulis FO terkonfirmasi menggunakan format `"HH:mm"` (5 karakter), dibuktikan oleh pembacaan produksi pada layanan `b12-Jetli-JknTrustedLinkApi` (`AntrianMapDto` menggunakan `TimeOnly.ParseExact(fs_jam_jadwal, "HH:mm", ...)`). Pencocokan kunci jadwal tetap perlu menerapkan normalisasi spasi tepi secara defensif.
- **OQ-002 (CLOSED — Stakeholder Clarification)**: Pemanggilan `Emr20` dan pembentukan data `ta_trs_antrian` berasal dari sistem legacy FO yang tidak disentuh. Jalur resmi dari `BilregApi` ke EMR selalu melalui `Emr25` (`AddReg`), dan batas tanggung jawab perbaikan dibatasi pada `BilregApi` serta endpoint `AddReg` di `Emr25`.
- **OQ-003 (CLOSED — Scope Decision)**: `a005_emr2backend` (`Emr20`) dan sistem legacy FO ditetapkan **out-of-scope** dari perubahan kode. Dengan menghilangkan nilai sentinel `"-"` pada `BookingId` di `BilregApi` dan menormalisasinya secara defensif pada `Emr25` (`AddReg`), `Emr20` tidak lagi menerima `BookingID = '-'` untuk registrasi non-booking dari MyHospital Web. *(Catatan operasional non-blocking: verifikasi build `Emr20` mencakup commit `33f42c9c` dapat dilakukan terpisah oleh tim operasional EMR).*

---

## Alternative Evaluation

### Opsi A: Perbaikan Terbatas Hanya pada Alokasi `ta_no_antrian_map` di `b09-bilreg-api`
Memastikan `b09-bilreg-api` selalu memuat detail `ta_no_antrian_map` yang sudah ada sebelum melakukan *seeding* saat header belum terbentuk, tanpa menyentuh kontrak `BookingId` di `Emr25`.
- *Kelebihan*: Perubahan paling kecil dan terlokalisasi pada satu repository.
- *Kelemahan*: Tidak memberikan perlindungan defensif di sisi penerima `Emr25` terhadap klien/payload yang masih mengirimkan `BookingId = "-"`, sehingga masih menyisakan risiko label `Booking` palsu dan salah klasifikasi di hilir (`Emr20`).

### Opsi B: Perbaikan Terfokus pada `b09-bilreg-api` dan Pintu Masuk `Emr25` (`AddReg`) (Terpilih)
Menggabungkan dua arah koreksi dalam batas tanggung jawab `BilregApi` → `Emr25` tanpa menyentuh FO legacy maupun `Emr20`:
1. Menegakkan urutan alokasi antrian di `BilregApi`: periksa header `ta_no_antrian_map_hdr` → jika belum ada, muat detail yang sudah ada di `ta_no_antrian_map` berdasarkan tanggal, jam (`"HH:mm"`), dokter, dan layanan → baru lakukan *seeding* hanya jika detail benar-benar kosong.
2. Menyeragamkan kontrak `BookingId` non-booking sebagai string kosong (`""`, bukan `"-"`) pada sisi pengirim (`BilregApi`) dan menerapkan normalisasi defensif (`"-"` → `""`) pada sisi penerima `Emr25` (`AddReg`, baik untuk antrian poliklinik maupun Periksa Awal).
- *Kelebihan*: Menyelesaikan akar penyebab nomor bentrok di `ta_no_antrian_map` sekaligus menutup sumber `BookingID = '-'` di hulu dan pintu masuk EMR tanpa mengubah sistem legacy FO maupun `Emr20`.
- *Kelemahan*: Membutuhkan koordinasi rilis pada dua repository (`b09-bilreg-api` dan `a054_emr25_api`).

### Opsi C: Mengubah Otoritas Penomoran Sepenuhnya ke `ta_trs_antrian` atau `BILRG_AntrianEntry`
Mengganti sumber alokasi nomor antrian dari `ta_no_antrian_map` ke tabel lain.
- *Kelemahan*: Bertentangan dengan kesepakatan operasional bahwa `ta_no_antrian_map` adalah sumber utama bersama antara MyHospital Web dan FO, serta menimbulkan risiko regresi tinggi pada alur booking dan antrian yang sudah berjalan.

---

## Recommended Decision

Mengadopsi **Opsi B**:
1. Memastikan proses alokasi nomor antrian pada registrasi langsung maupun booking di layanan admisi (`BilregApi`) selalu memuat detail antrian yang sudah tersedia di `ta_no_antrian_map` sebelum melakukan *seeding* slot baru ketika header belum terbentuk, dengan pencocokan kunci jadwal yang tahan terhadap spasi tepi.
2. Menyeragamkan semantik `BookingId` kosong (tanpa nilai sentinel `"-"`) pada pengiriman antrian non-booking dari `BilregApi` ke EMR serta menambahkan normalisasi defensif pada endpoint penerimaan registrasi (`AddReg`) di `Emr25`.
3. Menetapkan FO legacy dan `Emr20` di luar cakupan perubahan kode.

---

## Decision

Menetapkan arah perbaikan berdasarkan **Opsi B** dengan seluruh *open questions* tertutup (`OQ-001`, `OQ-002`, `OQ-003` CLOSED):
1. Memperbaiki alur resolusi antrian bersama (`ta_no_antrian_map`) di `b09-bilreg-api` agar data detail existing dari FO selalu dimuat terlebih dahulu saat header belum terbentuk dan *seeding* hanya dijalankan bila detail memang tidak ditemukan.
2. Menghilangkan penggunaan nilai sentinel `"-"` untuk `BookingId` pada seluruh alur registrasi non-booking menuju EMR di `b09-bilreg-api`, serta menambahkan normalisasi defensif `BookingId` (`"-"` → `""`) pada endpoint `AddReg` di `a054_emr25_api` (mencakup antrian poliklinik tujuan dan Periksa Awal).
3. Tidak melakukan perubahan kode pada FO legacy maupun `a005_emr2backend` (`Emr20`).

---

## Decision Rationale

1. **Konsistensi Sumber Tunggal Antrian**: Menjaga `ta_no_antrian_map` tetap menjadi sumber kebenaran bersama antara MyHospital Web dan FO sehingga nomor antrian tidak bentrok dan data pasien FO tidak tertimpa.
2. **Defense in Depth pada Batas Integrasi Resmi (`BilregApi` → `Emr25`)**: Menghilangkan nilai sentinel `"-"` di pengirim (`BilregApi`) dan menormalisasinya di penerima (`Emr25` `AddReg`) mencegah munculnya `BookingID = '-'` di `EMREC_AntrianDetil`, sehingga mencegah badge `Booking` palsu dan mencegah salah klasifikasi booking di `Emr20` tanpa perlu memodifikasi `Emr20` atau FO legacy.
3. **Risiko Regresi Rendah & Zero Schema Impact**: Tidak ada perubahan skema database maupun perubahan pada sistem legacy FO dan `Emr20`.

---

## Architecture Applicability

### Decision

**ARCHITECTURE-NOT-REQUIRED**

### Rationale

Ditetapkan oleh `ica-architect` (2026-12-03):
- Tidak ada penambahan entitas domain baru, komponen/layanan baru, atau perubahan batas tanggung jawab layanan (`BilregApi` tetap mengirim antrian ke EMR melalui `Emr25` `AddReg`; `Emr20` dan FO legacy berada di luar cakupan perubahan).
- Tidak ada perubahan skema fisik basis data (zero DDL/migration pada `ta_no_antrian_map*` maupun `EMREC_AntrianDetil`).
- Seluruh open questions (`OQ-001`, `OQ-002`, `OQ-003`) sudah CLOSED dan arah perbaikan (Opsi B) sudah jelas serta dapat direalisasikan langsung menggunakan struktur teknis yang ada di `b09-bilreg-api` dan `a054_emr25_api`.
- Perubahan murni merupakan koreksi cacat pemuatan detail `ta_no_antrian_map` sebelum *seeding* (beserta `.Trim()` defensif) dan penyeragaman/normalisasi `BookingId` non-booking (`"-"` → `""`).

Tahapan SDLC dapat langsung melangkah ke penyusunan **IMPLEMENTATION-PLAN**.
