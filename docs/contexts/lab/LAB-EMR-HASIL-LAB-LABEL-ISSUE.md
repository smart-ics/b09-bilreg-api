# ISSUE

## Metadata

ID: ISSUE-LAB-EMR-HASIL-LABEL-001
Type: CHANGE-REQUEST
Status: OPEN
Title: Generasi Label Hasil Laboratorium ke EMR untuk Hasil Lab Non-Bridging Oware dari MyHospital Web

## Source

Reported By: User
Reported Date: 2026-11-30

## Description

Permintaan agar hasil pemeriksaan laboratorium yang diinput melalui MyHospital Web (`c012_myhospital_web` / `b09-bilreg-api`) tanpa melalui mekanisme *bridging* Oware (`a046_oware_ordermiddlewareapi`) tetap dapat ter-generate ke sistem EMR (`D:\Project.Aktif\_emr`) sebagai label hasil laboratorium, setara dengan perilaku ketika hasil laboratorium diproses melalui *bridging* Oware.

## Desired Outcome

1. **Generasi Label Hasil Lab ke EMR untuk Input Non-Oware**:
   - Setiap hasil pemeriksaan laboratorium yang diinput dan diproses dari MyHospital Web tanpa *bridging* Oware dapat ter-generate menjadi label hasil lab di EMR.
2. **Konsistensi Perilaku dengan Jalur Bridging Oware**:
   - Label hasil lab yang terbentuk di EMR dari input non-Oware memiliki perilaku dan ketersediaan yang setara dengan label hasil lab yang terbentuk melalui jalur *bridging* Oware.

## Current Situation

1. **Jalur Bridging Oware (`a046_oware_ordermiddlewareapi`)**:
   - Pada mekanisme *bridging* menggunakan Oware, terdapat layanan pengiriman/generasi label hasil laboratorium ke EMR (`GenLabelEmrService`).
2. **Jalur Input MyHospital Web (`c012_myhospital_web` & `b09-bilreg-api`)**:
   - Hasil laboratorium yang diinput langsung dari MyHospital Web (tanpa *bridging* Oware) belum menghasilkan/men-trigger generasi label hasil lab ke EMR.
3. **Sistem EMR (`D:\Project.Aktif\_emr`)**:
   - Repositori dan konteks terkait hasil lab serta label di EMR berada pada folder kerja `D:\Project.Aktif\_emr` (antara lain `a005_emr2backend` pada `HasilLabController`, `LabelContext`, dan `b22-emid-emr-middleware`).

## Evidence

- **MyHospital Web Frontend (`c012_myhospital_web`)**:
  - [HasilLab.vue](file:///D:/Project.Aktif/_hospital_web/c012_myhospital_web/src/modules/Laboratory/views/HasilLab.vue) — Antarmuka pengelolaan/input hasil laboratorium di MyHospital Web.
- **Core Backend (`b09-bilreg-api`)**:
  - [LabResultFeature](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/src/bilreg/Bilreg.Application/LabContext/LabResultFeature) — Fitur pengelolaan hasil laboratorium di Bilreg API.
  - [OC-LAB-HASIL-LAB-ISSUE.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/OC-LAB-HASIL-LAB-ISSUE.md) — Dokumen issue implementasi hasil laboratorium.
- **Middleware Oware (`a046_oware_ordermiddlewareapi`)**:
  - [IGenLabelEmrService.cs](file:///D:/Project.Aktif/_hospital_web/a046_oware_ordermiddlewareapi/Oware.Application/Contracts/IServices/IGenLabelEmrService.cs) dan [GenLabelEmrService.cs](file:///D:/Project.Aktif/_hospital_web/a046_oware_ordermiddlewareapi/Oware.Infrastructure/ServicesEmr/GenLabelEmrService.cs) — Referensi mekanisme generasi label ke EMR pada jalur *bridging* Oware.
- **EMR Workspace (`D:\Project.Aktif\_emr`)**:
  - [HasilLabController.cs](file:///D:/Project.Aktif/_emr/a005_emr2backend/Emr2.Api/Controllers/HasilLabController.cs) — Controller hasil lab pada backend EMR.
  - [LabelContext](file:///D:/Project.Aktif/_emr/a005_emr2backend/Emr2.Application/LabelContext) — Konteks pengelolaan label pada backend EMR.

## Notes

- ISSUE ini bersifat *solution-neutral* dan hanya mendokumentasikan kebutuhan fungsional serta kondisi saat ini tanpa menentukan desain teknis atau mekanisme integrasi (misalnya apakah melalui pemanggilan API langsung, event/messaging, atau middleware).
- Detail teknis, pemetaan data label, serta analisis dampak lintas sistem (`c012_myhospital_web`, `b09-bilreg-api`, dan `D:\Project.Aktif\_emr`) akan ditindaklanjuti pada tahap analisis berikutnya.
