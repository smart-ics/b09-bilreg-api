# ISSUE

## Metadata

ID: ISSUE-LAB-EMR-ORDER-UPDATE-001
Type: CHANGE-REQUEST
Status: OPEN
Title: Sinkronisasi Perubahan Item Order Laboratorium dari EMR ke Bilreg (`fromEmr`) Sebelum Proses Sampling/Charge OWARE

## Source

Reported By: User
Reported Date: 2026-12-04

## Description

Saat dokter mengubah item pemeriksaan laboratorium pada Medical Chart di EMR (menambah, menghapus, atau mengubah item tes maupun tingkat urgensi / catatan klinis) lalu menyimpan ulang chart (`Chart/Update`), perubahan item pemeriksaan tersebut tidak ikut tersinkronisasi ke order laboratorium di Bilreg (`b09-bilreg-api`), sehingga ketika order diproses dan diteruskan ke OWARE (`a046_oware_ordermiddlewareapi`), item pemeriksaan yang tercatat di OWARE masih menggunakan daftar item lama.

Perubahan perilaku yang diminta adalah memastikan perubahan item pemeriksaan lab dari EMR saat simpan ulang chart dapat memperbarui order eksisting di Bilreg selama order masih berstatus awal (`Ordered`), serta menolak perubahan item secara jelas apabila order sudah melewati tahap pengambilan sampel (`>= SampleCollected` / `Charged` / sudah terkirim ke OWARE) dengan tetap menjaga idempotensi apabila tidak ada perubahan item.

## Desired Outcome

1. **Sinkronisasi Perubahan Item Order Lab Saat Status Masih `Ordered`**:
   - Ketika dokter mengubah item pemeriksaan lab, urgensi, atau catatan klinis di EMR dan menyimpan ulang chart saat order di Bilreg masih berstatus `Ordered`, daftar item pada order Bilreg ikut diperbarui agar saat diproses/charge ke OWARE sudah membawa item terbaru.
2. **Idempotensi Saat Tidak Ada Perubahan Item**:
   - Ketika dokter menyimpan ulang chart di EMR (misal hanya mengubah teks SOAP) tanpa mengubah item order lab, pengiriman ulang dari EMR tetap berhasil (`200 OK`) tanpa error dan tanpa membuat order duplikat, meskipun order lab di Bilreg sudah berstatus `>= SampleCollected`.
3. **Proteksi Siklus Hidup Setelah Sampling / Charge (`>= SampleCollected`)**:
   - Ketika order lab di Bilreg sudah berstatus `>= SampleCollected` (atau selain `Ordered`) dan ada perubahan item dari EMR, sistem menolak perubahan item dengan pesan error yang jelas dan mengarahkan klinisi untuk membuat order lab baru.
4. **Penanganan Multi-`ServiceType` Saat Edit**:
   - Apabila perubahan item di EMR menambah atau menghapus `ServiceType` (misal PK, PA, Mikrobiologi) selama semua order terkait masih `Ordered`, Bilreg menanganinya secara konsisten (update untuk `ServiceType` yang sama, buat sub-order baru untuk `ServiceType` baru, dan batalkan sub-order untuk `ServiceType` yang dihapus habis).

## Current Situation

1. **EMR Frontend (`c001_emr2_frontend`)**:
   - Pada [chartNote.js](file:///D:/Project.Aktif/_emr/c001_emr2_frontend/assets/js/MedicalChart/chartNote.js#L3303-L3310), baik saat `Chart/Add` maupun `Chart/Update`, jika `config.medicalChart.order_lab_to_bilreg` bernilai `true`, frontend memanggil `sendOrderLabToBilreg(result)` yang mengirim `POST /api/LabContext/LabOrderFeature/fromEmr` dengan `emrOrderId = ChartOrderId`.
   - Pada [orderLab.js](file:///D:/Project.Aktif/_emr/c001_emr2_frontend/assets/js/MedicalChart/orderLab.js#L510-L525), modal edit order lab dikunci jika `orderStatus >= 3` (`SampleCollected`), tetapi tetap mengizinkan edit jika `orderStatus < 3`.
2. **Bilreg Backend (`b09-bilreg-api`)**:
   - Handler [`LabOrderCreateFromEmrHandler`](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/src/bilreg/Bilreg.Application/LabContext/LabOrderFeature/UseCases/LabOrderCreateFromEmrCmd.cs#L84-L118) langsung mengembalikan order eksisting (*early return*) apabila `EmrOrderId` sudah ditemukan di `ILabOrderRepo` (`LoadByEmrOrderId` atau `ListByEmrOrderIdPrefix`), tanpa membandingkan atau memperbarui `Items`, `Urgency`, maupun `ClinicalNote`.
   - Padahal, domain `LabOrderModel` sudah memiliki method [`UpdateItems`](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/src/bilreg/Bilreg.Domain/LabContext/LabOrderFeature/LabOrderModel.cs#L421) yang mengizinkan pembaruan item saat `LabOrderStatus == LabOrderStatusEnum.Ordered`, dan use case terpisah [`LabOrderUpdateCmd`](file:///D:/Project.Aktif/_hospital_web/b09-bilreg-api/src/bilreg/Bilreg.Application/LabContext/LabOrderFeature/UseCases/LabOrderUpdateCmd.cs) sudah tersedia tetapi tidak dipanggil oleh alur `fromEmr`.
3. **OWARE Middleware (`a046_oware_ordermiddlewareapi`)**:
   - Bilreg hanya meneruskan order ke OWARE (`LabOwareOutboundQueueModel`) pada saat `LabOrderChargeHandler` (`Charged`), dan [`CreateOrderLabFromBilregHandler`](file:///D:/Project.Aktif/_hospital_web/a046_oware_ordermiddlewareapi/Oware.Application/UseCases/Commands/CreateOrderLabFromBilregCommand.cs#L71-L83) bersifat idempoten untuk `OrderId` yang sudah berstatus `InProgress` atau memiliki `VendorReffId`.

## Evidence

- `D:\Project.Aktif\_emr\c001_emr2_frontend\assets\js\MedicalChart\chartNote.js` (baris 3303–3310, 7135–7438)
- `D:\Project.Aktif\_emr\c001_emr2_frontend\assets\js\MedicalChart\orderLab.js` (baris 510–525)
- `D:\Project.Aktif\_hospital_web\b09-bilreg-api\src\bilreg\Bilreg.Application\LabContext\LabOrderFeature\UseCases\LabOrderCreateFromEmrCmd.cs` (baris 84–118)
- `D:\Project.Aktif\_hospital_web\b09-bilreg-api\src\bilreg\Bilreg.Application\LabContext\LabOrderFeature\UseCases\LabOrderUpdateCmd.cs`
- `D:\Project.Aktif\_hospital_web\b09-bilreg-api\src\bilreg\Bilreg.Domain\LabContext\LabOrderFeature\LabOrderModel.cs` (baris 421–460)
- `D:\Project.Aktif\_hospital_web\a046_oware_ordermiddlewareapi\Oware.Application\UseCases\Commands\CreateOrderLabFromBilregCommand.cs` (baris 71–83)

## Notes

- Issue ini merupakan lanjutan dari integrasi dasar `LAB-EMR-ORDER-INTEGRATION` (status `COMPLETED`) pada jalur `order_lab_to_bilreg: true`.
