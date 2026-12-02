# GÖREV 03 sonuç raporu

## Sonuç

GÖREV 03 tamamlandı. Referans commit **83c6186** üzerine Attach/Detach, güvenli dosya kopyalama, log rebuild ve sorgu oturumu koruması eklendi. GÖREV 04'e başlanmadı.

**Son Debug ve Release derlemeleri: 0 hata, 0 uyarı. Son tam test turu: 60 başarılı, 0 başarısız test grubu (GÖREV 01: 8, GÖREV 02: 27, GÖREV 03: 25).**

Release: `bin/Release/TpSqlManager.exe` — **187.392 bayt / 183 KiB**. Ayrı süreçte başlatıldı, yanıt verdi ve kapatıldı. Yeni NuGet, SMO, SSMS veya editör bağımlılığı eklenmedi. Gerçek referanslar yine mscorlib, System, System.Core, System.Data, System.Drawing, System.Windows.Forms, System.Runtime.Serialization. Disk alanı için Windows'un yerleşik kernel32 API'si kullanılır; ek dağıtım dosyası gerekmez. Mevcut `.exe.config` EXE yanında taşınmalıdır. dist/yayın aşamasına geçilmedi.

## Uygulanan davranışlar

Attach ve Detach araç çubuğu düğmeleri etkin; uygun kullanıcı veritabanlarında sağ tık Detach menüsü var. Yeni formlar mevcut koyu renkli tasarımı izler; dosya/oturum tabloları, SQL önizlemesi, sonuç/hata ayrıntıları ve iptal kontrolleri bulunur.

Attach ekranında aktif sunucu/sürüm, veritabanı adı, MDF/NDF/LDF tür/yol/boyutları, ekleme/kaldırma ve aynı klasördeki LDF adayları vardır. MDF adından veritabanı önerilir. Adaylar otomatik eklenmez ve kesin eşleşme olarak sunulmaz. Listeden kaldırma fiziksel dosyayı silmez. Çoklu NDF ve çoklu LDF desteklenir.

Yerel sunucuda varsayılan kopyalarla çalışmadır. İstemci ve SQL Server makinesi, SERVERPROPERTY makine bilgileriyle karşılaştırılır. Kopyalamada disk alanı kontrol edilir, CreateNew ile mevcut dosyaların üzerine yazılmaz; tüm dosyalar bitmeden SQL gönderilmez. İlerleme gerçek bayt sayısıdır. Kaynaklar yalnızca okunur açılır; SQL yalnızca kopyalara uygulanır. Başarısız/iptal edilmiş kopyaların konumu raporlanır, kısmi dosyalar dahi otomatik silinmez.

Orijinal dosyalar ayrıca onaylanır. Sürüm yükseltmesi/eski sürüme dönememe ve yedek gerekliliği açıklanır. Rebuild varsayılan kapalıdır, ayrıca seçilmeli ve onaylanmalıdır; standart attach hatasından sonra otomatik denenmez. Log silme, yeniden adlandırma, REPAIR_ALLOW_DATA_LOSS veya EMERGENCY gibi kurtarma yöntemleri yoktur. Mevcut özgün log yolu hâlâ kullanılabilir görünüyorsa rebuild engellenir; SQL Server'ın özgün logu kullanması önlenir. Mevcut logların kullanılabilmesi davranışı [Microsoft CREATE DATABASE belgesinde](https://learn.microsoft.com/en-us/sql/t-sql/statements/create-database-transact-sql?view=sql-server-ver17) açıklanır.

Yönetim SQL'i master üzerinden çalışır. Adlar güvenli köşeli parantezle işlenir; parametreye uygun değerler parametrelenir, CREATE DATABASE dosya sabitlerinde tek tırnaklar kaçışlanır. Aynı ad, sistem adı, tekrar dosya ve bağlı veritabanının dosyaları engellenir. MDF'nin iç dosya listesi okunarak gerekli dosyaların eksiksiz ve tekil eşleşmesi zorunlu tutulur; eksik dosyanın özgün konumundan açılması denenmez.

Detach, sp_detach_db kullanır. Durum, erişim modu, dosya yolları/boyutları, aktif SQL oturumları ve ilgili uygulama sekmeleri gösterilir. İlgili sorgu oturumlarının kapatılması ayrıca onaylanır. Çalışan sorgu ve açık/bilinmeyen transaction belirtilir; onaydan sonra yalnızca ilgili oturumlar kapanır. Kaydedilmemiş metinler sekmelerde kalır. Diğer veritabanlarının sorgu oturumları ve veritabanı seçimleri korunur. Eski sekmeler geçersiz kılınır; başka veritabanında çalıştırılamaz.

Aktif dış bağlantılar zorla kapatılmaz. KILL, SINGLE_USER ve ROLLBACK IMMEDIATE seçeneği eklenmedi. Erişim modu hiç değiştirilmediği için başarısızlıkta geri alınacak uygulama kaynaklı erişim modu değişikliği yoktur. Aktif bağlantılar devam ediyorsa detach reddedilir. Fiziksel dosyalar silinmez, yollar sonuç alanından ve tablodan kopyalanabilir.

İki yönetim işlemi ortak kapıyla eşzamanlı başlatılamaz. İşlemler asenkron; SQL aşamasında yapay yüzde yerine marquee gösterilir. Kapanış sırasında uyarı ve iptal isteği sunulur; sonuç doğrulanana kadar pencere açık kalır. Hata/timeout/yanıt kaybı sonrası ayrı bağlantıyla gerçek durum sorgulanır. Attach başarısı için ONLINE durum ve dosyaların tam eşleşmesi gerekir (rebuild'de yeni LDF'ler ayrıca kabul edilir). Detach başarısı için veritabanının artık bağlı olmaması gerekir. Belirsizlikte otomatik tekrar yapılmaz, işlem düğmesi kilitlenir; yeniden sorgulama düğmesi yalnızca okur.

SQL hata koleksiyonundaki tüm hata numarası/durum/satır/orijinal mesajlar ve bilgi mesajları gösterilir. Parola veya bağlantı dizesi dosyaya yazılmaz.

## Gerçek ortam ve izinler

Gerçek sunucu `.\SQL2019`, SQL Server 2019 Express (64-bit), **15.0.2000.5**. Windows Authentication ve sysadmin yetkili mevcut hesap kullanıldı. .NET Framework 4.8 / AnyCPU, Visual Studio 18 Community MSBuild ve mevcut Windows ortamında doğrulandı.

İlk kopya attach turlarında gerçek **SQL 5120 / Windows hata 5** görüldü; uygulama yanlış başarı raporlamadı, kopya yollarını ve özgün hatayı gösterdi. Kullanıcıdan izin alınmadan ACL değiştirilmedi. Kullanıcının ayrı açık onaylarıyla yalnızca **F:\ProjeC\TpSqlManager\TestResults\SqlAccess03** klasöründe şu hesaplara kalıtılabilir Tam Denetim sağlandı:

- `NT Service\MSSQL$SQL2019`
- `KNNVENTO\TEKNOUSER`

Hizmet hesabına Değiştirme izni tek başına yeterli olmadı; hizmet hesabı Tam Denetim de tek başına yeterli olmadı. Windows Authentication hesabının dosya erişimi de gerekliydi. Windows hesabının taklit edilmesi [Attach belgesinde](https://learn.microsoft.com/en-us/sql/relational-databases/databases/attach-a-database?view=sql-server-ver16), hizmet hesabı dosya izinleri [dosya sistemi erişim belgesinde](https://learn.microsoft.com/en-us/sql/database-engine/configure-windows/configure-file-system-permissions-for-database-engine-access?view=sql-server-ver17) açıklanır. Yeni hesap, sunucu rolü, SQL yapılandırması, servis hesabı veya proje dışındaki ACL değiştirilmedi. Everyone'a izin verilmedi. **Bu izin değişiklikleri yalnızca onaylı test hazırlığıdır; uygulama ve test kaynaklarında ACL veren kod yoktur.** Test klasörünün bu onaylı izinleri gelecekteki testler için korunuyor.

İlk test çalıştırıcısındaki UI senkronizasyon beklemesi düzeltildi; takılan yalnızca kendi test süreci kapatıldı ve o GUID köküne ait dosya/veritabanları temizlendi. Son tam koşumların hepsi tamamlandı. Üretim/müşteri veritabanlarına hiçbir yazma, silme, attach, detach veya restore uygulanmadı.

## Zorunlu 30 senaryonun karşılığı

25 yeni grup bazı senaryoları birlikte doğrular. Aşağıdaki tablo istek numaralarına göre kapsamı gösterir.

| No | Senaryo | Son doğrulama |
|---|---|---|
| 1 | Standart MDF/LDF attach | FOR ATTACH, ONLINE ve dosya eşleşmesi doğrulandı. |
| 2 | Çoklu veri dosyası | MDF + NDF ile başarılı. |
| 3 | Çoklu log | İki LDF ile başarılı; sunucu dosya listesi kontrol edildi. |
| 4 | Detach ve tekrar attach | Aynı özgün dosyalarla yeniden bağlandı ve ayrıldı. |
| 5 | Tablo/veri erişimi | Probe tablosundaki Türkçe kayıt okundu. |
| 6 | Detach sonrası dosyalar | Tüm MDF/NDF/LDF dosyalarının varlığı korundu. |
| 7 | Kopyadan attach | Dört dosya yalnızca hedef kopya dizininden bağlandı. |
| 8 | SHA-256 | Tüm kaynak dosyaların attach ve detach öncesi/sonrası hash'leri aynı. Rebuild kopyasının kaynak MDF hash'i de aynı. |
| 9 | Üzerine yazma | Mevcut hedef dosyaları reddedildi; hedef hash'leri aynı kaldı. |
| 10 | Aynı veritabanı adı | SQL gönderilmeden reddedildi. |
| 11 | Başka veritabanının dosyası | Sahiplik kontrolü reddetti. |
| 12 | Olmayan MDF | Dosya kontrolünde reddedildi. |
| 13 | Bozuk MDF | Gerçek SQL dosya inceleme hatası numarası ve açıklaması alındı. |
| 14 | Eksik LDF ile standart | Eksik yol veya listeden eksik log reddedildi; otomatik rebuild denenmedi. |
| 15 | Uygun log rebuild | Temiz ayrılmış test MDF'sinin kopyası ile yeni log oluşturuldu; ONLINE/veri erişimi doğrulandı. Kaynak log yalnızca test düzeneğinde kayıtlı bir yola taşındı; ürün bunu yapmaz. |
| 16 | Rebuild başarısızlığı | Test kopyası MDF'ye salt okunur dosya özniteliği verilerek gerçek FOR ATTACH_REBUILD_LOG hatası üretildi; SQL hatası ve başarısız durum doğrulandı. Öznitelik test sonunda geri alındı. |
| 17 | Eksik NDF | Listeden eksik NDF ve olmayan NDF yolu reddedildi. |
| 18 | Özel veritabanı adı | `]`, Türkçe ve SQL benzeri metin içeren gerçek test adı güvenle bağlandı/ayrıldı. |
| 19 | Türkçe/boşluklu yollar | Türkçe, boşluk ve tek tırnak içeren test dizinleriyle başarılı. |
| 20 | Injection | Gerçek özel ad/yol testi ve üretilen komut kaçış kontrolleri başarılı. |
| 21 | Sistem detach | master/model/msdb/tempdb reddedildi; sistem veritabanlarına komut gönderilmedi. |
| 22 | Aktif bağlantı | Dış test bağlantısı korunarak detach reddedildi. |
| 23 | Açık transaction | Dış oturumun transaction sayısı 1 kaldı; uygulama müdahale etmedi. Kullanıcı onaylı uygulama oturumu kapatma da UI'da doğrulandı. |
| 24 | Kullanıcı reddi | Genel onay ve uygulama oturumu kapatma reddinde komut/oturum kapatma yapılmadı. |
| 25 | Bağımsız sorgular | İlgili çalışan WAITFOR sorgusu ve transaction onayla kapandı; kaydedilmemiş metin kaldı. Diğer test veritabanının sorgusu ve seçimi korundu, sonraki sorgusu çalıştı. |
| 26 | Gezgin | Attach sonrası yenilendi ve yeni DB seçildi; detach sonrası kaldırıldı. |
| 27 | Eşzamanlı işlem | Gerçek kopyalama sürerken ikinci yönetim çağrısı engellendi; gerçek kopyalanan toplam bayt doğrulandı. |
| 28 | Belirsiz sonuç | Gerçek attach/detach komutu tamamlandıktan sonra yanıt kaybı **enjekte edilerek** gerçek sunucu durumu okundu ve başarı doğrulandı. Gönderim sonucu bilinmiyor enjeksiyonunda ise BELİRSİZ kaldı. Fiziksel ağ kablosu kesilmedi. |
| 29 | Uzak yol mantığı | UNC / uzak C: ayrımı, kopyalama koşulları ve cihaz/bağıl yol reddi birim testleri geçti. Gerçek uzak sunucu testi değildir. |
| 30 | Mevcut regresyon | Önceki 35 grubun tamamı başarılı. |

Ek kontroller: kopya iptalinde kısmi dosya korunması/raporlanması, mükerrer dosya ekleme, listeden kaldırmanın fiziksel dosyayı koruması, LDF adaylarının otomatik eklenmemesi, rebuild onayı verilmemesi, mevcut özgün logun korunması, kaynak/hedef tür bilgileri ve başarılı detach sonrasında eski aktif bağlantı görünümünün temizlenmesi. İlk turlardaki gerçek erişim hatası 5'e ek olarak, son turda ACL değiştirmeden yalnızca test MDF'sini paylaşım kilidiyle tutarak gerçek SQL/Windows paylaşım hatası 32 de doğrulandı.

## Görsel ve derleme çıktıları

Yeni formlar gerçek SQL bağlantısı ve test dosyalarıyla açıldı. Varsayılan pencere 1076x719 olarak mevcut 1366x768 alanına sığıyor; önceki 1366x768 ve 1920x1080 ana ekran regresyonları da geçti. Görseller DrawToBitmap ile üretildi; dosyalar, SQL önizleme/uyarılar, aktif sorgu/transaction ve sonuç ekranları incelendi. Dosya ekleme satırındaki gereksiz kaydırma ve uyarı metni kesilmesi giderildi.

- `TestResults/task03-debug-build.log`, `TestResults/task03-release-build.log`
- `TestResults/task03-tests-final.txt`
- `TestResults/task03-attach-files.png`, `task03-attach-preview.png`, `task03-attach-result.png`
- `TestResults/task03-detach-files.png`, `task03-detach-sessions.png`, `task03-detach-result.png`

Son regresyon Release uygulamasını referans alan test çalıştırıcısıyla yapıldı. Native onay pencerelerinde insan tıklaması yerine aynı onay yollarını kullanan test callback'leri çalıştırıldı. SQL hata/yanıt kaybı enjeksiyonları gerçek ağ kesintisi olarak raporlanmaz.

## Test dosyaları ve temizlik

Yalnızca oluşturulduğu kayıtlı `TpSqlManager_Test_` veritabanları ve projeye özel GUID kökleri kullanıldı. Son tur kökü: `TestResults/SqlAccess03/task03-0f2f24144fd54ed5b2449d64c412a550`. Test düzeneği kendi veritabanlarını DROP ile temizledi; sunucunun ürettiği yeni loglar da yalnızca o test veritabanlarıyla birlikte silindi. Ardından yalnızca kayıtlı ve ilgili kök içinde olduğu kontrol edilen kendi dosyaları temizlendi. Ürünün Attach/Detach/kopyalama hizmetleri dosya silmez.

Son salt okunur kontrolde:

- Sunucuda kalan `TpSqlManager_Test_` veritabanı: **0**.
- TestResults altında kalan MDF/NDF/LDF veya `.test-saved` dosyası: **0**.
- Son turda dosya sistemi üzerinden temizlenen kayıtlı dosya: **24**; bağlı dosyaların bir kısmını test DROP komutları önceden temizledi.
- Görseller, derleme/test sonuçları, sunucu geçmişi test JSON'u, `owned-files.txt` / `owned-databases.txt` sahiplik kayıtları ve boş test dizinleri denetim için tutuldu. TestResults Git dışında kalır.

## Sınırlar ve test edilemeyenler

- **Gerçek SQL Server 2008 R2 test edilmedi; uyumluluğu doğrulandı olarak sunulmaz.** Mevcut gerçek entegrasyon yalnızca SQL Server 2019 Express'tir. Diğer sürümler/edisyonlar ayrıca test edilmelidir.
- SQL dışı dosya manifesti için DBCC CHECKPRIMARYFILE ve log varlığı için xp_fileexist kullanılır. Bunlar dokümantasyon garantili taşınabilir API'ler olarak sunulmaz; desteklenmez/erişilemezse güvenlik kontrolleri atlanmadan attach reddedilir. SMO/harici parser kullanılmadı.
- Bu sürüm Attach/Detach için sysadmin gerektirir. Daha dar yetkili hesaplarda tüm dosya/oturumların görünür olduğu ispatlanmadan işlem yapılmaz; uygulama rol/izin vermez.
- FILESTREAM/özel dosya kapsayıcıları, yeniden adlandırılmış ikincil/log dosyaları ve aynı adlı ikincil/log dosyalarının farklı dizinlerde bulunduğu düzenler desteklenmez. MDF dosya adı değişebilir. Yol karşılaştırması normalleştirilmiş adlarla yapılır; farklı junction/hardlink takma adlarının aynı fiziksel dosyaya işaret etmesi ayrıca çözülmez. SQL Server'ın kendi dosya kontrolleri ve hata raporlaması geçerlidir.
- Gerçek uzak SQL Server/UNC paylaşımı, gerçek SQL Authentication, TLS sertifikaları, fiziksel ağ kesintisi ve gerçek sorgu/bağlantı timeout'u sırasında yönetim sonucunun değişmesi doğrulanmadı. Kayıp yanıt testi yukarıda açıklandığı gibi hata enjeksiyonudur.
- Disk doluluğu yaratılmadı; gerçek yeterli boş alan kontrolü çalıştı, yetersiz alan koşulu gerçek diski doldurarak test edilmedi. Çok büyük dosyalar, yoğun üretim eşzamanlılığı, Windows 10, farklı DPI ve fiziksel çoklu monitör geçişi test edilmedi.
- Rebuild başarısı temiz test dosyalarıyla doğrulandı; bozuk/temiz kapanmamış tüm müşteri dosyalarında çalışacağı vaat edilmez. Rebuild'in yeni LDF yolu SQL Server tarafından belirlenebilir; oluşan gerçek yol doğrulama sonucunda gösterilir.
- Erişim modu değiştirilmedi; ROLLBACK IMMEDIATE/zorla oturum sonlandırma kapsam dışıdır. Sunucuda başka oturumlar kalırsa işlemin engellenmesi beklenen davranıştır.

## Değişen dosyalar

Güncellenenler:

- `AGENTS.md`, `TASKS.md`, `README.md`
- `Models/ServerInfo.cs`
- `Services/SqlConnectionService.cs`, `Services/QueryExecutionService.cs`
- `Forms/MainForm.cs`, `Forms/MainForm.Designer.cs`, `Forms/MainForm.Explorer.cs`
- `TpSqlManager.csproj`
- `Tests/TestRunner.cs`, `Tests/TpSqlManager.Tests.csproj`

Yeni dosyalar:

- `Models/ManagementModels.cs`, `Helpers/ServerFilePaths.cs`
- `Services/AttachDetachService.cs`, `Services/FileCopyService.cs`
- `Forms/ManagementFormBase.cs`, `Forms/AttachForm.cs`, `Forms/DetachForm.cs`, `Forms/MainForm.Management.cs`
- `Tests/ManagementTests.cs`, `REPORT_TASK03.md`

Yerel commit başlığı: `Complete task 03: safe database attach and detach`. Kesin hash teslim mesajında ve Git geçmişindedir. Uzak depo oluşturulmadı. GÖREV 04 kullanıcı onayını bekliyor.
