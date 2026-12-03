# Tek sonuç raporu — TeknoPass SQL Manager 1.0.0

Bu rapor `v1.0.0` ilk yayınını kaydeder. Sonraki checkbox çizim düzeltmesi ve güncel paket özetleri `REPORT_UI_FIX.md` içindedir; ilk yayın etiketi korunmuştur.

Tarih: 3 Aralık 2026. Referans commit: `cadb13d`. GÖREV 01–06 tamamlandı. Kritik başarısız test veya çözümlenmemiş kritik veri kaybı bulgusu yoktur; yayın aşağıda açıkça belirtilen doğrulama kapsamıyla hazırlanmıştır. Yeni işlev geliştirmeye başlanmadı.

## Yayın özeti

| Bilgi | Sonuç |
|---|---|
| Uygulama / şirket | TeknoPass SQL Manager / TeknoPass |
| Ürün sürümü | 1.0.0 |
| AssemblyVersion / AssemblyFileVersion | 1.0.0.0 / 1.0.0.0 |
| Copyright | Copyright © 2026 TeknoPass |
| Debug / Release | Her biri 0 hata, 0 uyarı |
| Otomatik testler | 126 başarılı, 0 başarısız; önceki 117 + final 9 |
| İlave taşınabilirlik kontrolleri | dist ve ZIP'in ayrı geçici kopyası: 2 geçti, 0 başarısız |
| Gerçek ortam | Windows 11 Pro 10.0.26300; SQL Server 2019 Express 64 bit 15.0.2000.5 |
| Gerçek kimlik testi | Windows Authentication başarılı; geçersiz SQL login reddi başarılı |
| SQL Server 2008 R2 | Kaynak incelemesi yapıldı; gerçek instance doğrulaması yok |
| Yeni / toplam harici uygulama-DLL bağımlılığı | 0 / 0; Windows/.NET Framework ve ayrı SQL motoru gerekir |
| EXE / config / kılavuz | 372.224 / 330 / 9.050 bayt |
| Taşınabilir klasörün toplamı | 381.604 bayt; 3 dosya |
| ZIP boyutu | 135.800 bayt |
| EXE 500 KiB hedefi | 363,5 KiB; hedefin altında |
| Dijital imza | Authenticode NotSigned; imzasız |
| Git commit mesajı | Release TpSqlManager v1.0.0 |
| Git sürüm etiketi | Yerel v1.0.0 |
| Yayın commit kimliği | v1.0.0 etiketinin işaret ettiği commit; tam hash teslim mesajında ve `git rev-parse 'v1.0.0^{commit}'` ile alınır |
| Çalışma ağacı | Yayın commit/etiketinden sonra temiz olarak doğrulanır |
| Kalan test DB / operasyonel test dosyası | 0 / 0; kanıt ve derleme çıktıları bu sayıdan ayrıdır |

EXE: `F:\ProjeC\TpSqlManager\dist\TpSqlManager-1.0.0\TpSqlManager.exe`

ZIP: `F:\ProjeC\TpSqlManager\dist\TpSqlManager-1.0.0.zip`

SHA-256:

```text
EXE     792420B80A41123FDF22A9BE964A04295C1F1737FE447A1FD7200CBF79558AB1
config  A152157BCC45A4C99387D91C33AE3B4802E3540404C00586012E3DDE058E98F0
ZIP     DB5A2E2DF6118CB42248A73B9DAC1CFBE286D2AD7453C1BAC0C8353435184746
```

Kılavuz özeti dahil makineyle doğrulanabilir manifest: `dist/SHA256SUMS.txt`. EXE/config/kılavuz/ZIP yayın commit'ine alınır; başka dist dosyaları ve TestResults Git dışında kalır. Uzak depo, kaynak veya paket yüklemesi yapılmadı.

## Tamamlanan ürün

Bağlantı/kimlik seçenekleri ve nesne gezgini; sekmeli bağımsız sorgu oturumları, GO, iptal, SQL dosyaları ve sınırlı sonuçlar; kopya Attach/ayrı onaylı rebuild ve Detach; tam backup/VERIFYONLY ve backup set/WITH MOVE restore; salt okunur özellikler ve tam/fiziksel CHECKDB; CSV/Excel formül koruması; güvenli günlükler, ayarlar ve konum yönetimi tamamdır.

Bu görev yayın metadata'sı, Hakkında, geçici ikon, final testleri, iki küçük güvenlik düzeltmesi ve dağıtım/kılavuz işlerini içerir. Kullanıcının ek isteğiyle okunmayan checkbox yazıları da düzeltildi: etkin yazı RGB 225/232/242, devre dışı yazı 174/187/205; native checkbox işareti ve miras alınan seçim/klavye davranışı korunur. Var olan tasarım yeniden kurulmadı. Windows dosya özelliklerini besleyen Win32 version resource, `FileVersionInfo` ile tam değer eşliğiyle doğrulandı. Mevcut kurumsal logo/ikon bulunmadı; `Build/TemporaryDatabaseIcon.cs` ile üretilen 16/32/48 piksel sade ICO geçicidir; kurumsal logo gibi sunulmaz.

## Final güvenlik ve veri bütünlüğü incelemesi

SQL üreten servis/yardımcılar, bağlantı/oturum yaşam döngüsü ve tüm form çağrı/onay yolları incelendi; ilgili davranışlar regresyonlarla kontrol edildi.

| İnceleme | Bulgu / korunmuş davranış |
|---|---|
| Nesne adları / parametreler | SqlNames.Quote boş/NUL/aşırı uzun adları reddeder, ] kaçar. Metadata değerleri SqlParameter; üretilen SQL dosya/logical ad literal'leri tek tırnak kaçar |
| Dosya yolları | Mutlak Windows/UNC normalleştirme; göreli/aygıt yolları reddi. Yerel/uzak ayrımı, sahiplik ve tekrar hedef denetimleri |
| Parolalar / geçmiş / loglar | ConnectionStringBuilder, PersistSecurityInfo=False, kullanıcı parolası JSON/loga aktarılmaz. Yeni düzeltme: sunucu geçmişi API'si bağlantı dizesi/anahtar=değer biçimlerini reddeder/filtreler; regresyonu geçti |
| Günlük gizliliği | Tipli işlem/sonuç/numara ve sabit güvenli açıklama; SQL metni, sonuçlar veya özgün SQL hata açıklaması log API'sine verilmez. Şüpheli kimlik alanları gizlenir; yazma hatası işlemi durdurmaz |
| Bağlantı / transaction | Metadata using ile kapanır; sorgu oturumları sekmeye aittir, kayıpta sessiz yeniden açılmaz. COMMIT/ROLLBACK otomatik verilmez; kapanış/iptal etkileri ve bilinmeyen transaction uyarılır |
| İptal / eşzamanlılık / kapanış | Gerçek SqlCommand.Cancel; tek yönetim kilidi; kapanışta oturum iptal/dispose ve log kuyruğuna sınırlı bekleme. Önceden tamamlanan SQL geri alındı sayılmaz |
| Attach / kopyalar | Tüm dosya/manifest/sahiplik kontrolleri, açık onay, CreateNew ile kopya ve kaynak SHA-256 koruması. Orijinal/rebuild ayrı onay ister; log silme/otomatik kurtarma yok |
| Detach | Aktif dış bağlantıda reddedilir; yalnız ilgili uygulama oturumları ayrı onayla kapanır; metinler korunur. KILL/SINGLE_USER/erişim modu değişimi yok |
| Backup | Mevcut medyaya izinsiz yazma reddi; APPEND ayrı onay, NOINIT/NOFORMAT. Backup ve VERIFYONLY durumları ayrı |
| Restore / REPLACE | Varsayılan yeni DB; mevcut SIMPLE hedef, birebir ad ve veri kaybı onayı gerekir. Sistem/başka DB dosyası/bağımsız mevcut dosya hedefi korunur. FULL/BULK_LOGGED üzerine restore engeli korundu |
| Belirsiz sonuç | Bağımsız metadata/geçmiş/dosya doğrulaması; doğrulanamayan sonuç BELİRSİZ, otomatik tekrar ve başarısızlıkta DB/dosya silme yok |
| CHECKDB | Hata numarası/mesaj kanıtı ile sınıflandırma; tanınmayan çıktı temiz sayılmaz. Yeni düzeltme: Microsoft'un belirttiği 2537/2570 bozuk veri/byte ordering kanıtları bütünlük hatası sayılır; sentetik test geçti. REPAIR/EMERGENCY eklenmedi |
| CSV | Tırnak/CRLF/ayırıcı kaçışları; başlık ve metinlerde varsayılan formül koruması ve veri değişimi bildirimi; sayısal negatifler korunur. Görüntülenen küme aktarılır, SQL tekrarlanmaz |
| İzinler | Manifest asInvoker; normal token ile iki paket testi geçti. SQL yetkisi Windows yöneticiliğiyle karıştırılmaz. ACL/servis/güvenlik ayarı değiştirilmedi |

Sunucu geçmişi açığı, doğrudan API'ye bağlantı dizesi verilerek güvenli test girdisiyle gösterildi; düzeltme tüm okuma/kaydetme/Remember yollarına uygulandı. DBCC 2537/2570 önce “tamamlanamadı” kalabiliyordu; önceden de “sağlıklı” sunulmuyordu. Otomatik onarım davranışı eklenmedi. Yalnız bu iki gerçek bulgu için dar kapsamlı servis değişikliği yapıldı.

## SQL Server 2008 R2 kaynak uyumluluğu

Bu bölüm bir kaynak/sözdizimi incelemesidir; **2008 R2 entegrasyon sertifikası değildir**. Yeni motor kurulmadı. İncelenen sistem SQL'inde koşulsuz THROW, STRING_AGG, CONCAT, IIF, OFFSET/FETCH, DROP IF EXISTS veya yeni SERVERPROPERTY sürüm parçaları kullanılmıyor.

| Yüzey | Kaynak incelemesi |
|---|---|
| Bağlantı / sunucu bilgisi | System.Data.SqlClient; ServerName/ProductVersion/Edition/MachineName/ComputerNamePhysicalNetBIOS. Nullable makine bilgisi ele alınır; sürüm dizesi .NET Version ile ayrılır |
| DB / tablo / kolon / PK | sys.databases/tables/objects/schemas/columns/types/indexes/index_columns, HAS_DBACCESS ve EXISTS; SQL Server 2008 R2 ortak katalog yüzeyleri. Parametreli değerler |
| Şablonlar / oturum | SELECT TOP, COUNT_BIG, INSERT/UPDATE/DELETE, @@SPID/@@TRANCOUNT; yeni sözdizimi eklenmez. Kullanıcının serbest SQL'inin eski sürümde çalışacağını uygulama garanti edemez |
| Attach / Detach | CREATE DATABASE FOR ATTACH / FOR ATTACH_REBUILD_LOG ve sp_detach_db; sys.master_files ve sys.sysprocesses ile görünürlük. Ön kontrol DBCC CHECKPRIMARYFILE / xp_fileexist belgelenmemiş/ortama bağlı yüzeylerdir; erişim veya metadata hatasında denetimsiz işlem denenmez; 2008 R2'de ayrıca doğrulanmalıdır |
| Backup | BACKUP DATABASE, COPY_ONLY, CHECKSUM, NOINIT/NOFORMAT, STATS ve NAME ortak sözdizimi. COMPRESSION yalnız sürüm/edisyon koşuluyla; Express/Web kapalı, Standard 10.50+ ve uygun yüksek edisyonlar. Olumlu eski edisyon testi birim matrisidir |
| Medya bilgisi | RESTORE LABELONLY/HEADERONLY/FILELISTONLY/VERIFYONLY; @path ve @position parametreleri. Kolon adından okuma; opsiyonel yeni kolonlar zorunlu yapılmaz. Zorunlu/eksik metadata güvenli hatayla durur |
| Restore | RESTORE DATABASE, FILE, RECOVERY, STATS, MOVE ve onaylı REPLACE. msdb.restorehistory/backupset ortak geçmiş alanları. Yeni medya/özel dosya düzenleri ve yeni kaynaktan eski hedefe restore reddedilir |
| CHECKDB | NO_INFOMSGS/ALL_ERRORMSGS ve opsiyonel PHYSICAL_ONLY; yeni MAXDOP gibi ek seçenek kullanılmaz. Hata sınıflandırması dil/sürümde bilinmeyen kanıtı temiz saymaz |
| Özellikler | sys.databases/sys.master_files, SERVERPROPERTY, DATABASEPROPERTYEX, SUSER_SNAME, HAS_PERMS_BY_NAME ve msdb.backupset D/I/L; eksik görünürlük ve geçmiş açıkça ayrılır |
| Varsayılan klasörler | InstanceDefaultDataPath/InstanceDefaultLogPath eski sürümde desteklenmeyebilir; SERVERPROPERTY bilinmeyen özellikte NULL döndürür, master fiziksel dosyalarından öneri fallback'i var. Registry yazma veya yeni özellik varsayımı yok |
| Şifreleme / kimlik | Windows ve SQL kimliği ConnectionStringBuilder ile; Encrypt/TrustServerCertificate kullanıcı seçimi. Eski sunucuda TLS/sertifika uyumu sunucu/Windows/.NET güncellemelerine bağlı; sürüm uyumu uğruna güvenlik seçenekleri sessiz düşürülmez |

SQL Server 2019'da Compatibility Level 100 kontrolü geçti; motor, katalog veya TLS açısından gerçek 2008 R2 testinin yerini tutmaz. Resmî kaynaklar: [SERVERPROPERTY ve desteklenmeyen özellikte NULL](https://learn.microsoft.com/en-us/sql/t-sql/functions/serverproperty-transact-sql), [DBCC CHECKDB seçenekleri ve veri saflığı hataları](https://learn.microsoft.com/en-us/sql/t-sql/database-console-commands/dbcc-checkdb-transact-sql), [2008 R2 PHYSICAL_ONLY için Microsoft desteği](https://support.microsoft.com/en-us/servicing/sql/performance-query/kb2634571-improvements-for-the-dbcc-checkdb-command-may-result-in-faster-performance-when-you-use-th), [Microsoft 2011 belgesinde 2008 R2 Standard sıkıştırma desteği](https://download.microsoft.com/download/0/3/e/03e118bc-b686-440b-8c54-e46cc7043d53/managing-multi-terabyte-databases-sharepoint-2010.pdf), [RESTORE yardımcı komutları ve 2008+ izinleri](https://learn.microsoft.com/en-us/sql/t-sql/statements/restore-statements-for-restoring-recovering-and-managing-backups-transact-sql).

## Test, görsel kontrol ve taşınabilirlik

A–E'nin tüm adımları geçti; ayrıntılı grup/kanıt/simülasyon ayrımı `TEST_SUMMARY.md` içindedir. Kopya Attach orijinal MDF/LDF SHA-256 değerlerini korudu. Restore sonrası veri eşliği ve gerçek tam CHECKDB geçti. Geçersiz SQL kimliği reddi başarılı SQL Authentication testi gibi sunulmaz.

Tüm istenen formlar, sorgu editörü/sonuçlar ve Hakkında görsel olarak incelendi. 1366×768 ekran için 1300×700, 1920×1080 ekran için 1850×1000 pencere boyutlarında 28 final PNG `TestResults/Release` altına alındı. İşlem düğmeleri erişilebilir; uzun metin/yollarda kaydırma/kopyalama korunur. Fiziksel çözünürlük değişimi, gerçek DPI ve çoklu monitör geçişi yapılmadı; önceki %125 Control.Scale/monitör geometrisi simülasyonu bunlarla eş tutulmaz.

Paket testi bin/Release ile sınırlı kalmadı: dist ve ZIP'ten açılmış ayrı %TEMP% klasöründeki EXE'nin **kendisinin** gerçek giriş noktası test düzeneğinde çalıştırıldı; SQL bağlantısı/liste/SELECT, LocalAppData ayar kaydı ve log doğrulandı. Ayrıca her iki kaynaktan gerçek EXE ayrı süreçte açıldı, sürümlü pencere/yanıt ve normal exit 0 kapanışı geçti. Test düzeneği kaynak/ürün assembly eşliğini ve `WindowsAdmin=False` değerini kontrol eder; paket yolu dışında geliştirici DLL'si yüklenmedi. Ayrı süreç SQL robot tıklama testi değildir; SQL UI metotları test düzeneğindeki normal WinForms döngüsünde çağrıldı.

Computer Use yardımcısı iki başlatmada `windows sandbox failed: helper_unknown_error: setup refresh had errors` hatası verdi; klavye/fare robotu kullanılmadı. Bu araç arızası ürün testi başarısızlığı olarak veya robot testinin geçtiği biçiminde sunulmaz. Ana paket/ZIP ve gerçek ürün süreci kontrolleri bağımsız C# düzeneğiyle tamamlandı.

Tek EXE için config kaldırılmadı: 330 baytlık dosya .NET çalışma zamanı ve PerMonitorV2 DPI ayarını içerir. EXE+config+kılavuz kurulumsuz paket; PDB, test uygulaması, kaynak kod, kullanıcı JSON/logları veya müşteri verisi yoktur. Paketleme hedefi beklenmeyen dosya görürse durur; yabancı dosyaları sessizce silmez. Yalnız .NET Framework referansları vardır; SQL motoru ayrıca gereklidir. İmza sertifikası oluşturulmadı/satın alınmadı.

## Bilinen sınırlamalar

Gerçek SQL 2008 R2 ve diğer SQL sürüm/edisyonları, başarılı SQL Authentication, uzak/UNC, TLS/sertifika birleşimleri, Windows 10, gerçek DPI ve fiziksel çoklu monitör test edilmedi. Büyük bir CHECKDB taramasının ortasında iptal ayrıca denenmedi; WAITFOR adaptöründe gerçek iptal ve muhafazakâr sınıflandırma test edildi. DBCC bozulma girdileri sentetik; gerçek dosyalar bozulmadı. Sıkıştırmanın olumlu edisyonları bu Express ortamında gerçek test görmedi.

Differential/log restore, striped medya, FILESTREAM/özel dosyalar ve FULL/BULK_LOGGED mevcut hedef üzerine restore kapsam dışıdır. Attach/detach/backup/restore için sysadmin sınırlaması korunur. Sorgu uyarıları tam T-SQL güvenlik garantisi değildir. İptal önceki işlemleri geri almaz; kaynak dosyaları yeni SQL sürümüne taşımadan bağımsız yedek alınmalıdır. Yeni sürümdeki DB/yedek eski sürüme geri döndürülemeyebilir. Uygulama otomatik onarım aracı değildir.

## Temizlik, değişen dosyalar ve kapanış

Son metadata kontrolünde `TpSqlManager_Test_` sayısı 0; TestResults altında MDF/NDF/LDF/BAK sayısı 0. Yeni fixture CSV/ayar/log dosyaları ve yalnız bu görevin oluşturduğu %TEMP% paket kökü temizlendi. Görseller, test sonuçları ve SQL Server'ın otomatik msdb geçmişi korunur. Gerçek uygulama LocalAppData ayarları/logları amaçlanan kullanıcı verisidir; paket dışında kalır. Bu görevde müşteri DB'sine yazma, ACL değişikliği, SQL/Windows kurulumu veya güvenlik politikası değişikliği yoktur.

Yeni: `Properties/AssemblyInfo.cs`, `Helpers/ProductInfo.cs`, `Forms/AboutForm.cs`, `Controls/DarkCheckBox.cs`, `Resources/SqlDatabase.ico`, `Build/TemporaryDatabaseIcon.cs`, `Build/PackageRelease.proj`, `Build/PortableProbe.cs`, `Build/PortableProbe.csproj`, `Docs/KULLANIM_KILAVUZU.txt`, `Tests/ReleaseTests.cs`, `RELEASE_NOTES.md`, `TEST_SUMMARY.md`, `REPORT_TASK06.md` ve dist altındaki beş yayın dosyası.

Değişen: `.gitignore`, `AGENTS.md`, `TASKS.md`, `README.md`, `TpSqlManager.csproj`, `Forms/MainForm.Designer.cs`, `Forms/ManagementFormBase.cs`, `Forms/UtilityForms.cs`, `Forms/AttachForm.cs`, `Forms/BackupForm.cs`, `Forms/RestoreForm.cs`, `Services/SettingsService.cs`, `Services/DatabaseHealthService.cs`, `Tests/TestRunner.cs`, `Tests/TpSqlManager.Tests.csproj`.

Yerel commit mesajı tam olarak `Release TpSqlManager v1.0.0`; ardından yerel `v1.0.0` etiketi oluşturulur. Commit hash'i kendisini içeren kaynak rapora gömmek yerine etiketle belirlenir ve teslim mesajında açıkça verilir. Son `git status --short` çıktısı boş olmalıdır. Bu aşamadan sonra durulur; yeni görev/özellik başlatılmaz.
