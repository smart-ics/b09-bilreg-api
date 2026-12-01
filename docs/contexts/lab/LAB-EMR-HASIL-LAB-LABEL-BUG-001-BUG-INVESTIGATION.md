# BUG-INVESTIGATION

## Context

Issue: [LAB-EMR-HASIL-LAB-LABEL-BUG-001-ISSUE.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/LAB-EMR-HASIL-LAB-LABEL-BUG-001-ISSUE.md) (`ISSUE-LAB-EMR-HASIL-LABEL-BUG-001`)
Problem Summary: Notifikasi hasil laboratorium EMR (`EMREC_Notif` dengan `NotifTypeId = 'N2'`) tidak terbentuk ketika hasil laboratorium non-bridging Oware disinkronkan melalui `POST /api/Label/syncHasilLab` pada `a054_emr25_api`, meskipun label pada `EMREC_Label` berhasil tersimpan.

## Current State

- Pada `b09-bilreg-api`, `LabEmrLabelPayloadBuilder` mengisi field `DokterPerujukId` dari `LabOrderModel.DokterPerujukId` yang bernilai kode pegawai/dokter (`td_peg.fs_kd_peg`, contoh: `'10002'`).
- Pada `a054_emr25_api`, `LabelSyncHasilLabHandler` meneruskan nilai `request.DokterPerujukId` secara langsung ke `INotifBuilder.UserrToSend(IUserrKey)`.
- Di dalam `NotifBuilder.UserrToSend(IUserrKey)`, pencarian dilakukan ke tabel `EMREC_Userr` berdasarkan kolom `UserrId` (`WHERE aa.UserrId = @UserrId`).
- Karena `EMREC_Userr.UserrId` berisi username/email pengguna EMR (contoh: `'dr.tommy'`), sedangkan kode pegawai `'10002'` tersimpan pada kolom `EMREC_Userr.PegId`, pencarian berdasarkan `UserrId` mengembalikan `null` dan melempar `KeyNotFoundException("Userr Id invalid")`.
- Exception tersebut ditangkap oleh blok *fault-isolation* (`try/catch`) di `LabelSyncHasilLabHandler`, sehingga label tetap tersimpan di `EMREC_Label` (`Status = 2 / Succeeded` di outbox), namun baris notifikasi di `EMREC_Notif` tidak pernah dibuat (`0` baris).

## Problem Analysis

1. **Ketidakcocokan Tipe Pengenal (*Identifier Mismatch*)**:
   - `DokterPerujukId` pada domain `LabOrder` (`b09-bilreg-api`) merupakan identitas pegawai/dokter (`PegId` / `IDokterKey`), bukan identitas akun login EMR (`UserrId` / `IUserrKey`).
   - `EMREC_Userr` di database EMR menyimpan pemetaan antara `UserrId` (akun pengguna EMR) dan `PegId` (`td_peg.fs_kd_peg`), dan repositori `IUserrDal` pada `a054_emr25_api` telah menyediakan kontrak pencarian berdasarkan `IDokterKey` (`WHERE aa.PegId = @PegId`) selain berdasarkan `IUserrKey` (`WHERE aa.UserrId = @UserrId`).
2. **Kurangnya Langkah Resolusi Sebelum Pembuatan Notifikasi**:
   - `LabelSyncHasilLabHandler` tidak melakukan resolusi dari `DokterPerujukId` (`PegId`) menjadi `UserrId` akun EMR terlebih dahulu sebelum memanggil `NotifBuilder`.
   - Selain itu, perlu ditangani skenario di mana seorang dokter pengirim pada `td_peg` belum memiliki akun di `EMREC_Userr` (atau input yang dikirim sudah berupa `UserrId` langsung).

## Affected Components

- **Services / Application Layer (`a054_emr25_api`)**:
  - `LabelSyncHasilLabHandler` (`ChartContext.LabelAgg`) — alur pemicu notifikasi `NotifContext`.
  - `IUserrDal` / `UserrDal` (`HelpersContext.Userr`) — penyedia lookup pengguna EMR berdasarkan `PegId` (`IDokterKey`) maupun `UserrId` (`IUserrKey`).
  - `INotifBuilder` / `NotifBuilder` (`NotifContext.NotifAgg`) — pembentuk entitas `NotifModel`.
- **Database Objects**:
  - `EMREC_Userr` (kolom `UserrId`, `PegId`) — referensi pemetaan akun EMR.
  - `EMREC_Notif` — target penyimpanan notifikasi tipe `'N2'`.

## Impact Assessment

- **Business Impact**: Dokter pengirim / DPJP tidak menerima notifikasi hasil laboratorium baru di EMR untuk hasil yang diinput dari MyHospital Web tanpa *bridging* Oware (tidak memenuhi `AC-02` pada [LAB-EMR-HASIL-LAB-LABEL-FEATURE.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/LAB-EMR-HASIL-LAB-LABEL-FEATURE.md)).
- **Operational Impact**: Klinisi harus memeriksa Timeline/Arsip pasien secara manual karena tidak ada pemberitahuan masuk.
- **Technical Impact**: Tidak merusak penyimpanan `EMREC_Label` maupun transaksi `b09-bilreg-api` karena *fault isolation* bekerja, namun log warning pada `a054_emr25_api` terus tercatat setiap kali sinkronisasi hasil lab dipicu.

## Assumptions

| ID | Assumption |
|---|---|
| ASM-BUG-01 | Setiap dokter pengirim yang aktif menggunakan EMR memiliki pemetaan `PegId` (`td_peg.fs_kd_peg`) ke `UserrId` pada tabel `EMREC_Userr`. |
| ASM-BUG-02 | Apabila seorang dokter pengirim (misalnya dokter perujuk eksternal atau dokter non-pengguna EMR) tidak memiliki entri pada `EMREC_Userr`, notifikasi EMR dilewati secara aman (*graceful skip*) tanpa menggagalkan penyimpanan label. |

## Open Questions

- Tidak ada pertanyaan terbuka yang memblokir (*0 OPEN*); kontrak data dan pemetaan `EMREC_Userr.PegId` → `EMREC_Userr.UserrId` telah terverifikasi langsung pada codebase `a054_emr25_api` dan database `HOSPITAL_PKL`.

## Recommended Decision

Lakukan resolusi identitas penerima notifikasi pada proses sinkronisasi label hasil lab di `a054_emr25_api` dari `DokterPerujukId` (`PegId` / `UserrId`) menjadi `UserrId` akun EMR yang sah sebelum membentuk notifikasi `N2`, serta lewati pembuatan notifikasi secara aman apabila dokter pengirim tidak memiliki akun EMR terdaftar.

## Decision

**SUPERSEDED / WONT-DO (Keputusan Product Owner 2026-12-01)**: Pengiriman notifikasi hasil lab ke EMR (`EMREC_Notif` tipe `N2`) **dihilangkan/ditunda** dari cakupan rilis saat ini; `LabelSyncHasilLabHandler` pada `a054_emr25_api` hanya menyimpan label ke `EMREC_Label` tanpa memicu `NotifContext`.

## Decision Rationale

- Product Owner memutuskan pada 2026-12-01 bahwa notifikasi EMR dihilangkan terlebih dahulu agar fokus pada ketersediaan label hasil lab di Timeline/Arsip EMR (`EMREC_Label`).
- Keputusan investigasi sebelumnya (resolusi `PegId` → `UserrId` pada `IUserrDal`) tetap terdokumentasi sebagai referensi apabila notifikasi EMR diaktifkan kembali di masa mendatang.

## Architecture Applicability

### Decision

ARCHITECTURE-NOT-REQUIRED *(Rekomendasi Analyst — keputusan final dimiliki oleh peran `ica-architect`)*

### Rationale

Perbaikan ini berada sepenuhnya di dalam komponen penerima `a054_emr25_api` (`LabelSyncHasilLabHandler`) menggunakan kapabilitas repositori `IUserrDal` yang sudah ada, tanpa mengubah kontrak integrasi, batas komponen, kepemilikan data, maupun skema database yang telah ditetapkan pada [LAB-EMR-HASIL-LAB-LABEL-ARCHITECTURE.md](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/docs/contexts/lab/LAB-EMR-HASIL-LAB-LABEL-ARCHITECTURE.md).
