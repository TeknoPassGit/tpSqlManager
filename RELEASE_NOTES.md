# TeknoPass SQL Manager 1.0.0

Güncel pakete yayın sonrası checkbox çizim düzeltmesi eklenmiştir. Aşağıdaki ilk yayın bilgileri `v1.0.0` etiketine aittir; güncel paket/özet ve canlı ekran doğrulaması [REPORT_UI_FIX.md](REPORT_UI_FIX.md) içindedir. İlk yayın etiketi değiştirilmemiştir.

3 Aralık 2026 — ilk taşınabilir yayın. EXE adı `TpSqlManager.exe`; Assembly/File Version `1.0.0.0`, ürün sürümü `1.0.0`, Company `TeknoPass`. Altı görev tamamlandı; yeni geliştirme başlatılmadı.

## Kapsam

- Bağlantı testi ve nesne gezgini; Windows/SQL kimlik seçimi.
- Bağımsız sorgu sekmeleri, GO, iptal, SQL dosyaları ve sınırlı salt okunur sonuçlar.
- Orijinalleri koruyan kopya Attach, ayrı onaylı log rebuild ve bağlantı korumalı Detach.
- Tam/COPY_ONLY/CHECKSUM backup, VERIFYONLY, backup set/FILE seçimi ve WITH MOVE restore.
- Salt okunur özellikler, tam/fiziksel CHECKDB, CSV/BOM/Excel formül koruması.
- Güvenli günlükler, kullanıcı ayarları, pencere konumu ve Hakkında ekranı.

Yayın sonu iki küçük güvenlik düzeltmesi yapıldı: sunucu geçmişine bağlantı dizesi biçiminde değer yazılması engellendi; CHECKDB 2537/2570 veri bütünlüğü hataları ilgili sınıfa alındı. Kullanıcı isteğiyle checkbox metinleri koyu zeminde etkin ve devre dışı durumda okunur renklerle çizildi. Otomatik onarım veya yeni yönetim işlevi eklenmedi. Kurumsal logo kaynağı bulunmadığından kullanılan sade veritabanı ikonu **geçicidir**.

## Doğrulama

Debug/Release: 0 hata, 0 uyarı. Önceki 117 regresyon ve 9 final kontrolü: **126 başarılı, 0 başarısız**. Dist ve ZIP'ten açılan ayrı geçici klasörde ek paket testleri geçti. Windows 11 Pro build 26300, SQL Server 2019 Express 64 bit `15.0.2000.5`, Windows Authentication gerçek ortamda doğrulandı; geçersiz SQL kimliği reddi ayrıca denendi.

**SQL Server 2008 R2 gerçek instance üzerinde doğrulanmadı.** Kaynak SQL ve metadata incelemesi yapıldı; SQL Server 2019 Compatibility 100 testi gerçek 2008 R2 testinin yerine geçmez. Yeni SQL Server kurulumu yapılmadı. Başarılı SQL Authentication, uzak/UNC erişimi, diğer SQL sürüm/edisyonları, Windows 10, fiziksel çoklu monitör ve gerçek DPI geçişi ayrıca ortam testi gerektirir.

## Dağıtım ve sınırlar

Windows 10/11, .NET Framework 4.8 veya uyumlu çalışma zamanı ve ayrıca SQL Server motoru gerekir. SSMS/SMO/Office veya harici DLL gerekmez. Paket: EXE, gerekli `.exe.config` ve Türkçe kılavuz. Config DPI/çalışma zamanı ayarları için korundu; tek EXE iddiası yoktur. EXE **372.224 bayt (363,5 KiB)**; ZIP **135.800 bayt**.

Dağıtım **Authenticode imzasızdır**. SmartScreen uyarısı oluşabilir. Sertifika oluşturulmadı/satın alınmadı; Windows güvenlik ayarları değiştirilmedi. [SHA-256 özetleri](dist/SHA256SUMS.txt) ve [kılavuzu](dist/TpSqlManager-1.0.0/KULLANIM_KILAVUZU.txt) inceleyin.

Attach/Detach ve Backup/Restore bu sürümde SQL sysadmin, CHECKDB sysadmin/db_owner gerektirir; Windows yönetici yetkisi ayrı bir konudur. Dosya izinleri değiştirilmez. FULL/BULK_LOGGED üzerine restore, differential/log restore, striped medya, FILESTREAM/özel dosya düzenleri desteklenmez. WITH REPLACE yalnız açık SIMPLE hedef, birebir ad ve veri kaybı onayıyla üretilir. Belirsiz sonuç otomatik tekrarlanmaz. REPAIR/EMERGENCY/SINGLE_USER/KILL veya veri dosyası silme yoktur.

Eski MDF/BAK yeni SQL Server'da kullanıldıktan/yedeklendikten sonra eski sürüme geri döndürülemeyebilir. Orijinal dosyaları değişmeden saklayın. İptal önceden tamamlanan SQL ifadelerini geri almaz. Ayrıntılar [test özeti](TEST_SUMMARY.md) ve [sonuç raporunda](REPORT_TASK06.md).

Yalnız yerel Git commit ve `v1.0.0` etiketi oluşturuldu; kaynak/paket İnternete yüklenmedi.
