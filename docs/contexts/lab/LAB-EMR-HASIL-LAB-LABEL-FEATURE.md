---
Title: Generasi Label Hasil Laboratorium ke EMR untuk Input Non-Bridging Oware
Code: LAB-EMR-HASIL-LAB-LABEL
Artifact: FEATURE
Version: 1.2
LastUpdated: 2026-12-01
---

# 1. Purpose

Rumah sakit membutuhkan keterbukaan informasi klinis yang konsisten pada Electronic Medical Record (EMR) untuk seluruh hasil pemeriksaan laboratorium pasien, terlepas dari apakah hasil tersebut berasal dari *bridging* LIS via Oware maupun diinput langsung melalui MyHospital Web (non-bridging Oware).

Fitur ini memastikan bahwa hasil pemeriksaan laboratorium yang diinput melalui MyHospital Web tanpa *bridging* Oware tetap ter-generate menjadi label hasil laboratorium pada lini masa (*timeline*) dan arsip klinis pasien di EMR, sehingga klinisi (DPJP/PPA) dapat meninjau hasil laboratorium secara tepat waktu sebagaimana hasil yang diproses melalui jalur *bridging* Oware.

# 2. Business Outcome

Setiap hasil pemeriksaan laboratorium pasien yang diinput melalui MyHospital Web tanpa *bridging* Oware dan telah memenuhi syarat publikasi klinis tersedia secara otomatis sebagai label hasil laboratorium di EMR pasien dengan informasi klinis yang akurat, mutakhir (mengikuti versi hasil terbaru), dan setara dengan hasil yang berasal dari jalur *bridging* Oware.

# 3. Participating Domains

- **Laboratory (`LAB`)** — *Existing DOMAIN artifact*: [lab-domain.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/lab-domain.md)
  - Bertanggung jawab atas siklus hidup pemeriksaan laboratorium, pencatatan nilai analitik, evaluasi rentang rujukan (*auto-flagging*), verifikasi medis, amandemen versi hasil, serta penerbitan fakta hasil laboratorium yang sah.
- **EMR Clinical Timeline / Label (`EMR-LABEL`)** — *Existing business capability (no formal DOMAIN artifact yet; tercatat sebagai knowledge debt)*
  - Bertanggung jawab atas pembentukan, pembaruan, klasifikasi jenis label (Patologi Klinik, Patologi Anatomi, Mikrobiologi), dan penyajian label hasil laboratorium pada lini masa (*timeline*) dan arsip rekam medis pasien di EMR.
- **Tata Rekening / Tindakan (`TRK`)** — *Existing DOMAIN capability*: [13-TATA-REKENING.md](file:///D:/Project.Aktif/_hospital_web/b21-myhosweb-system/domain/13-TATA-REKENING.md)
  - Menyediakan referensi transaksi tindakan laboratorium yang mengkorelasikan pemeriksaan dengan kunjungan pasien pada EMR.

# 4. Trigger

1. Hasil pemeriksaan laboratorium (Patologi Klinik, Patologi Anatomi, atau Mikrobiologi) yang diinput melalui MyHospital Web (sumber non-bridging Oware) mencapai status terverifikasi secara medis (`Verified`).
2. Hasil pemeriksaan laboratorium non-bridging Oware yang sebelumnya telah terverifikasi mengalami amandemen dan mencapai kembali status `Verified` dengan versi dokumen terbaru.

# 5. Preconditions

1. Order pemeriksaan laboratorium dan dokumen hasil laboratorium yang sah telah tercatat pada domain Laboratory (`LAB`).
2. Pemeriksaan laboratorium berasal dari alur input MyHospital Web dan tidak melalui jalur *bridging* Oware.
3. Pemeriksaan laboratorium terikat pada identitas pasien dan kunjungan/registrasi yang valid di rumah sakit.

# 6. Operational Flow

1. **Pencatatan dan Validasi Hasil di MyHospital Web**:
   - Petugas laboratorium menginput nilai hasil pemeriksaan (Patologi Klinik, Patologi Anatomi, atau Mikrobiologi) melalui MyHospital Web tanpa melalui *bridging* Oware.
   - Dokter penanggung jawab / verifikator laboratorium memverifikasi hasil sesuai aturan domain Laboratory.
2. **Pemicu Generasi Label ke EMR**:
   - Saat hasil laboratorium mencapai tahap publikasi klinis yang ditetapkan, domain Laboratory meneruskan pemberitahuan/data hasil laboratorium yang relevan ke kapabilitas EMR Clinical Timeline / Label.
3. **Pembentukan atau Pembaruan Label di EMR**:
   - EMR memvalidasi referensi pasien dan transaksi pemeriksaan, kemudian membentuk label hasil laboratorium baru sesuai kategori pemeriksaannya (atau memperbarui label yang sudah ada jika merupakan revisi/amandemen).
4. **Konsumsi Klinis oleh DPJP/PPA di EMR**:
   - Dokter/PPA membuka lini masa (*timeline*) atau arsip pasien di EMR dan melihat label hasil laboratorium lengkap beserta detail parameter, indikator abnormal/kritis, status verifikasi, dan catatan klinis.

# 7. Domain Orchestration

1. **Laboratory (`LAB`) → EMR Clinical Timeline / Label (`EMR-LABEL`)**:
   - Domain Laboratory menjadi pemilik kebenaran (*source of truth*) atas isi dan versi hasil pemeriksaan laboratorium non-Oware, lalu menginisiasi sinkronisasi ke EMR saat hasil siap dikonsumsi secara klinis.
   - Kapabilitas EMR Label bertanggung jawab membentuk dan memelihara representasi label pada lini masa pasien secara idempoten berdasarkan identitas transaksi/hasil pemeriksaan.
2. **Tata Rekening (`TRK`) ↔ Laboratory (`LAB`) & EMR Label (`EMR-LABEL`)**:
   - Referensi transaksi tindakan yang sah menjadi kunci korelasi antara pemeriksaan di Laboratory dan penempatan label pada kunjungan pasien di EMR.

# 8. Constraints

1. **Kepatuhan Aturan Domain Laboratory**:
   - Seluruh aturan pencatatan hasil, *auto-flagging*, otoritas verifikasi medis, *immutability*, dan *full snapshot versioning* tunduk pada [lab-domain.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/lab-domain.md) dan [OC-LAB-HASIL-LAB-FEATURE.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/OC-LAB-HASIL-LAB-FEATURE.md).
2. **Kesetaraan Perilaku dengan Jalur Bridging Oware**:
   - Label hasil laboratorium non-Oware harus tampil pada kategori label yang sesuai di EMR dan tidak menimbulkan duplikasi dengan jalur *bridging* Oware.
3. **Isolasi Kegagalan (*Fault Isolation*)**:
   - Gangguan ketersediaan pada sistem EMR tidak boleh menggagalkan atau membatalkan proses pencatatan maupun verifikasi hasil laboratorium di MyHospital Web.
4. **Pemisahan Akses Klinis dan Tagihan**:
   - Ketersediaan label hasil laboratorium untuk konsumsi klinis di EMR tidak boleh terhalang oleh status kelayakan rilis administratif/tagihan pasien (selaras dengan prinsip pemisahan validitas klinis dan finansial).

# 9. Exceptions

- **EX-01: Sistem EMR Tidak Tersedia saat Generasi Label**:
  - Proses pencatatan/verifikasi hasil laboratorium di MyHospital Web tetap berhasil tersimpan; kegagalan pengiriman ke EMR dicatat untuk pemulihan/pengiriman ulang (*retry*) agar label tetap terbentuk setelah EMR pulih.
- **EX-02: Pasien Eksternal (Walk-In tanpa Kunjungan EMR)**:
  - Pemeriksaan laboratorium bagi pasien eksternal yang tidak memiliki konteks kunjungan EMR tidak boleh menyebabkan kegagalan proses di MyHospital Web dan ditangani sesuai aturan cakupan EMR.
- **EX-03: Amandemen Hasil Laboratorium Terverifikasi**:
  - Ketika hasil laboratorium direvisi dan diverifikasi ulang dengan versi baru, label pada EMR diperbarui agar merefleksikan versi terbaru tanpa meninggalkan duplikasi label untuk pemeriksaan yang sama.
- **EX-04: Pembatalan / Void Transaksi Pemeriksaan**:
  - Jika transaksi tindakan laboratorium dibatalkan (*void*), label terkait tidak boleh menyesatkan klinisi di EMR.

# 10. Acceptance Criteria

- **AC-01**: Hasil pemeriksaan laboratorium (Patologi Klinik, Patologi Anatomi, dan Mikrobiologi) yang diinput melalui MyHospital Web tanpa *bridging* Oware secara otomatis menghasilkan label hasil laboratorium pada lini masa/arsip pasien di EMR saat mencapai status `Verified`.
- **AC-02**: Label hasil laboratorium yang terbentuk di EMR memuat identitas pemeriksaan, daftar hasil parameter beserta satuan, rentang rujukan, indikator abnormal/kritis, status verifikasi, dan catatan/kesimpulan yang akurat sesuai data di MyHospital Web *(notifikasi hasil lab ke EMR ditunda ke fase terpisah sesuai keputusan Product Owner)*.
- **AC-03**: Klasifikasi label di EMR sesuai dengan disiplin pemeriksaan laboratorium yang berlaku (Patologi Klinik, Patologi Anatomi, Mikrobiologi) setara dengan jalur *bridging* Oware.
- **AC-04**: Pengulangan proses atau amandemen hasil laboratorium yang diverifikasi ulang memperbarui label secara idempoten tanpa menimbulkan duplikasi label di EMR.
- **AC-05**: Apabila sistem EMR sedang tidak dapat dijangkau, verifikasi hasil laboratorium di MyHospital Web tetap berhasil tanpa terblokir, dan pengiriman label dipulihkan secara otomatis ketika EMR kembali tersedia.
- **AC-06**: Hasil laboratorium untuk pasien eksternal (*walk-in*) atau pemeriksaan tanpa referensi tindakan kunjungan EMR ditangani dengan *graceful skip* tanpa menimbulkan error.
- **AC-07**: Hasil laboratorium yang diproses melalui jalur *bridging* Oware tetap berjalan normal tanpa regresi maupun duplikasi label.
