# ISSUE

## Metadata

ID: ISSUE-LAB-EMR-HASIL-LABEL-BUG-001
Type: BUG
Status: CLOSED (WONT-DO / SUPERSEDED)
Title: Notifikasi Hasil Laboratorium EMR (EMREC_Notif Tipe N2) Tidak Terbentuk Saat Sinkronisasi Label Non-Oware

## Source

Reported By: Tester (TEST-EXECUTION `TC-LEHL-01`)
Reported Date: 2026-11-30

## Description

Pada pengujian integrasi *end-to-end* untuk fitur generasi label hasil laboratorium non-bridging Oware (`LAB-EMR-HASIL-LAB-LABEL`), label hasil laboratorium berhasil terbentuk pada tabel `EMREC_Label`, namun notifikasi klinis hasil laboratorium untuk dokter pengirim pada tabel `EMREC_Notif` (`NotifTypeId = 'N2'`) tidak terbentuk.

## Desired Outcome

Setiap hasil pemeriksaan laboratorium non-Oware yang berhasil disinkronkan ke EMR dan memiliki referensi dokter pengirim/penerima yang sah menghasilkan:
1. Label hasil laboratorium pada `EMREC_Label` sesuai disiplin pemeriksaan (`06`, `11`, atau `22`).
2. Notifikasi klinis hasil laboratorium (`NotifTypeId = 'N2'`) pada `EMREC_Notif` untuk dokter pengirim/DPJP yang sesuai.

## Current Situation

Berdasarkan rekaman hasil pengujian **`TC-LEHL-01`** pada [LAB-EMR-HASIL-LAB-LABEL-TEST-EXECUTION.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/LAB-EMR-HASIL-LAB-LABEL-TEST-EXECUTION.md):
- Order PK `LBO0AKYPLULJ` (`LAB00000019`, `ReffId = TULBO0AKYP`, `DokterPerujukId = '10002'`) berhasil diverifikasi dan diproses oleh `LabEmrLabelOutboundWorker` (`Status = 2 / Succeeded`).
- Tabel `EMREC_Label` mencatat 1 baris label (`LabelTypeId = '06'`, `KetHtml` terisi lengkap dengan status `Verified`).
- Tabel `EMREC_Notif` mencatat **0 baris** untuk `NotifTypeId = 'N2'` dan `ReffId = 'TULBO0AKYP'`.
- Observasi data pada `HOSPITAL_PKL` menunjukkan kolom `EMREC_Notif.UserrId` menyimpan username/email akun EMR (contoh: `dr.tommy`, `HospitalX`), sedangkan `DokterPerujukId` yang dikirim dalam payload sinkronisasi adalah kode pegawai `td_peg.fs_kd_peg` (`10002`), sehingga proses pembuatan notifikasi pada `a054_emr25_api` gagal secara *fault-isolated*.

## Evidence

- **Originating TEST-EXECUTION (FAIL Record)**: [LAB-EMR-HASIL-LAB-LABEL-TEST-EXECUTION.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/LAB-EMR-HASIL-LAB-LABEL-TEST-EXECUTION.md) (`TC-LEHL-01`, Status: `FAIL`).
- **Verification Script & Screenshot**:
  - [test-lab-emr-label.js](file:///D:/Project.Aktif/_hospital_web/puppeteer-runner/test-lab-emr-label.js)
  - [TC-LEHL-00-lab-workflow.png](file:///D:/Project.Aktif/_hospital_web/puppeteer-runner/screenshots/TC-LEHL-00-lab-workflow.png)
- **Database Observation (`HOSPITAL_PKL@dev.smart-ics.com`)**:
  - `BILRG_LabEmrLabelOutboundQueue`: `QueueStatus = 2 (Succeeded)` untuk `OrderId = 'LBO0AKYPLULJ'`.
  - `EMREC_Label`: 1 baris (`LabelTypeId = '06'`, `ReffId = 'TULBO0AKYP'`).
  - `EMREC_Notif`: 0 baris untuk `ReffId = 'TULBO0AKYP'` dan `NotifTypeId = 'N2'`; data historis `EMREC_Notif` menggunakan format `UserrId` berupa username/email (mis. `dr.tommy`).

## Notes

- ISSUE ini bersifat *solution-neutral* dan bersumber langsung dari rekaman `FAIL` `TC-LEHL-01` pada `TEST-EXECUTION` tanpa mengubah isi `TEST-EXECUTION`.
- Analisis akar masalah dan penentuan arah perbaikan (misalnya mekanisme resolusi `DokterPerujukId` ke `UserrId` EMR yang valid atau penyesuaian di pengirim/penerima) akan dilakukan pada tahap **`BUG-INVESTIGATION`**.
- **Penutupan (2026-12-01)**: Ditutup sebagai **`CLOSED (WONT-DO / SUPERSEDED)`** berdasarkan keputusan Product Owner bahwa pengiriman notifikasi ke EMR (`EMREC_Notif` `N2`) dihilangkan/ditunda dari cakupan rilis saat ini.
