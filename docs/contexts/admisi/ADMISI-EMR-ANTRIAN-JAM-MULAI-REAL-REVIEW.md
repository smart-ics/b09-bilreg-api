---
Title: Review - Penggunaan Jam Mulai Praktek Real (fs_jam_mulai_real) pada Pembentukan Payload EmrAntrianOutbound
Code: ADMISI-EMR-ANTRIAN-JAM-MULAI-REAL
Artifact: REVIEW
Version: 1.0
LastUpdated: 2026-12-01
ReviewIteration: 0
---

# 1. Review Summary

| Slice ID | Phase | Decision | Findings |
|----------|-------|----------|----------|
| `P1-S01` | `P1` | `GO` | None (0 BLOCKER, 0 MAJOR, 0 MINOR) |
| `P2-S02` | `P2` | `GO` | None (0 BLOCKER, 0 MAJOR, 0 MINOR) |
| `P2-S03` | `P2` | `GO` | None (0 BLOCKER, 0 MAJOR, 0 MINOR) |

# 2. Slice Review: `P1-S01`

## Decision
**GO**

## Verification Evidence
1. **`IJadwalFoDal` & `JadwalFoDal`** ([JadwalFoDal.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Infrastructure/AdmisiContext/JadwalPraktekFeature/JadwalFoDal.cs)):
   - `IJadwalFoDal` mendeklarasikan `string GetJamMulaiReal(string dokterId, int fnHari, string jamMulai, string layananId = "");` (baris 14).
   - `JadwalFoDal.GetJamMulaiReal` (baris 46-67) mengeksekusi `SELECT TOP 1 fs_jam_mulai_real FROM ta_jadwal_dokter` dengan filter `fs_kd_dokter = @dokterId`, `fn_hari = @fnHari`, `fs_jam_mulai = @jamMulai`, `NULLIF(LTRIM(RTRIM(ISNULL(fs_jam_mulai_real, ''))), '') IS NOT NULL`, dan `ORDER BY CASE WHEN fs_kd_layanan = @layananId THEN 0 ELSE 1 END`.
   - Menggunakan `DynamicParameters`, `ConnStringHelper.Get(_opt)`, `ExecuteScalar<string>`, dan mengembalikan `result?.Trim() ?? string.Empty`.
   - Method eksisting `GetJamMulaiFromReal` tidak diubah.
2. **`IJadwalPraktekRepo`** ([IJadwalPraktekRepo.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/JadwalPraktekFeature/IJadwalPraktekRepo.cs)):
   - Mendeklarasikan `string GetJamMulaiReal(string dokterId, int fnHari, string jamMulai, string layananId = "");` (baris 20).
3. **`JadwalPraktekRepo`** ([JadwalPraktekRepo.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Infrastructure/AdmisiContext/JadwalPraktekFeature/JadwalPraktekRepo.cs)):
   - Mendelegasikan `GetJamMulaiReal` ke `_jadwalFoDal.GetJamMulaiReal(dokterId, fnHari, jamMulai, layananId)` (baris 98-99).
4. **Build Verification**:
   - `dotnet build D:\project_aktif\project_MyHospitalWeb\b09-bilreg-api\src\bilreg\b09-bilreg-api.sln --no-restore` berhasil dengan `0 Warning(s)` dan `0 Error(s)`.

## Findings
*(None)*

# 3. Slice Review: `P2-S02`

## Decision
**GO**

## Verification Evidence
1. **`EmrAntrianOutboundEnqueueService`** ([EmrAntrianOutboundEnqueueService.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Application/AdmisiContext/EmrAntrianOutboundFeature/EmrAntrianOutboundEnqueueService.cs)):
   - Constructor (baris 14-20) menerima `(IEmrAntrianOutboundQueueRepo queueRepo, IJadwalPraktekRepo? jadwalPraktekRepo = null)` untuk menjaga kompatibilitas test existing sekaligus DI runtime.
   - Helper `ResolveJamJadwalReal(string dokterId, string layananId, string tglBerobat, string jamJadwal)` (baris 110-129):
     - Mengembalikan `jamJadwal` asli bila `_jadwalPraktekRepo is null`, atau `dokterId`/`tglBerobat`/`jamJadwal` kosong/whitespace, atau `tglBerobat` gagal di-parse (`DateOnly.TryParseExact(..., "yyyy-MM-dd", CultureInfo.InvariantCulture, ...)` dengan fallback `DateOnly.TryParse`).
     - Menghitung `fnHari = (int)tgl.DayOfWeek + 1` (VB6 1-based).
     - Memanggil `_jadwalPraktekRepo.GetJamMulaiReal(dokterId, fnHari, jamJadwal, layananId)` dan mengembalikan `jamReal.Trim()` atau fallback ke `jamJadwal` asli bila kosong/whitespace.
   - `TryEnqueueAddBooking` (baris 25-42): mengecek idempotensi `FindActiveBySource` lebih dulu (baris 27-28) sebelum memanggil `ResolveJamJadwalReal` dan `SerializeBooking(resolvedCmd)`.
   - `TryEnqueueAddReg` (baris 47-64): mengecek idempotensi `FindActiveBySource` lebih dulu (baris 49-50) sebelum memanggil `ResolveJamJadwalReal` dan `SerializeReg(resolvedCmd)`.
   - `EnqueueOrUpdateAddReg` (baris 71-108): me-resolve `JamJadwal` sebelum `SerializeReg(resolvedCmd)` (baris 73-77).
2. **Scope Isolation**:
   - `git status --short` mengonfirmasi tidak ada perubahan di luar scope pada handler registrasi/booking maupun `InfrastructureService.cs`.
3. **Build Verification**:
   - `dotnet build d:\project_aktif\project_MyHospitalWeb\b09-bilreg-api\src\bilreg\b09-bilreg-api.sln --no-restore` berhasil dengan `0 Warning(s)` dan `0 Error(s)`.

## Findings
*(None)*

# 4. Slice Review: `P2-S03`

## Decision
**GO**

## Verification Evidence
1. **`EmrAntrianOutboundEnqueueServiceTest`** ([EmrAntrianOutboundEnqueueServiceTest.cs](file:///d:/project_aktif/project_MyHospitalWeb/b09-bilreg-api/src/bilreg/Bilreg.Test/AdmisiContext/EmrAntrianOutboundFeature/EmrAntrianOutboundEnqueueServiceTest.cs)):
   - `TryEnqueueAddReg_WhenGetJamMulaiRealReturnsValue_TranslatesJamJadwalInPayload` (baris 157-180): memverifikasi translasi `"08:00"` -> `"08:30"` (di-trim) via `EmrAntrianOutboundPayloadBuilder.DeserializeReg` serta pemanggilan `GetJamMulaiReal("DR1", expectedHari, "08:00", "LY1")` tepat 1 kali.
   - `TryEnqueueAddReg_WhenGetJamMulaiRealReturnsEmptyOrWhitespace_FallsBackToOriginalJamJadwal` (baris 182-206): memverifikasi fallback ke `"08:00"` saat `GetJamMulaiReal` mengembalikan `""` atau `"   "`.
   - `EnqueueOrUpdateAddReg_WhenGetJamMulaiRealReturnsValue_SavesTranslatedJamJadwalInPayload` (baris 208-231): memverifikasi `PayloadJson` hasil update memuat `JamJadwal == "08:45"`.
   - `TryEnqueueAddBooking_WhenGetJamMulaiRealReturnsValue_TranslatesJamJadwalInPayload` (baris 233-256) & `TryEnqueueAddBooking_WhenGetJamMulaiRealReturnsEmptyOrWhitespace_FallsBackToOriginalJamJadwal` (baris 258-282): memverifikasi translasi `"08:30"` dan fallback `"08:00"` via `EmrAntrianOutboundPayloadBuilder.DeserializeBooking`.
   - `TryEnqueueAddReg_WhenActiveRowExists_DoesNotCallGetJamMulaiReal` (baris 284-303) & `TryEnqueueAddBooking_WhenActiveRowExists_DoesNotCallGetJamMulaiReal` (baris 305-324): memverifikasi `GetJamMulaiReal` tidak dipanggil (`Times.Never`) saat active row sudah ada.
2. **Test Verification**:
   - `dotnet test ... --filter "FullyQualifiedName~EmrAntrianOutboundEnqueueServiceTest" --no-build`: `Passed: 15, Failed: 0, Skipped: 0, Total: 15`.
   - `dotnet test ... --filter "FullyQualifiedName~EmrAntrianOutbound|FullyQualifiedName~RegJalanCreateHandlerTest|FullyQualifiedName~RegJalanByBookingHandlerTest|FullyQualifiedName~RegJalanUbahKunjunganHandlerTest|FullyQualifiedName~BookingCreateSoftDuplicateHandlerTest" --no-restore`: `Passed: 63, Failed: 0, Skipped: 0, Total: 63`.

## Findings
*(None)*
