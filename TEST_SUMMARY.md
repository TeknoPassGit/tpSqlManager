# 1.0.0 final test özeti

Tarih: 3 Aralık 2026. Referans `cadb13d`. Ürün: TeknoPass SQL Manager 1.0.0.

## Sonuçlar

| Otomatik test grubu | Başarılı | Başarısız |
|---|---:|---:|
| GÖREV 01 | 8 | 0 |
| GÖREV 02 | 27 | 0 |
| GÖREV 03 | 25 | 0 |
| GÖREV 04 | 27 | 0 |
| GÖREV 05 | 30 | 0 |
| GÖREV 06 | 9 | 0 |
| Toplam | **126** | **0** |

Debug ve Release uygulama/test derlemeleri: **0 hata, 0 uyarı**. Ek bağımsız paket doğrulaması: **2 kaynak geçti, 0 başarısız**; bu iki kaynak 126 otomatik gruba dahil sayılmaz.

## Gerçek entegrasyon ve E2E

Ortam: Windows 11 Pro 10.0.26300; SQL Server 2019 Express 64 bit `15.0.2000.5`; Windows Authentication. Normal Windows tokeni yönetici değil. SQL yönetim test hesabı sysadmin'dir; Windows yükseltmesi yapılmadı. Yalnız çalıştırıcıların oluşturduğu `TpSqlManager_Test_` veritabanlarında yazıldı.

- **A:** WinForms bağlantı, veritabanı/tablo/kolon/PK gezgini, SELECT, WHERE'li UPDATE, sonucu kontrol, aynı görüntülenen kümeden Türkçe CSV, bağlantı kesme ve metin koruma.
- **B:** gerçek Detach, iki dosyanın kopyaları üzerinden Attach, veri eşliği ve detached orijinal MDF/LDF'nin SHA-256 eşliği.
- **C:** tam backup, VERIFYONLY, HEADERONLY ve FILELISTONLY, yeni ad/WITH MOVE, kaynak/hedef veri eşliği ve restore hedefinde tam CHECKDB.
- **D:** kapalı yerel portta geçersiz sunucu, var olmayan SQL login ile gerçek kimlik reddi (başarılı SQL Authentication iddiası değildir), geçersiz SQL, gerçek WAITFOR iptali, olmayan MDF, bozuk BAK, izinsiz mevcut hedef restore reddi, açık oturumla detach reddi, ikinci yönetim işlemi engeli ve kullanıcı onayının iptali.
- **E:** üç bağlantı/kesme döngüsü, ayrı SPID/geçici tablo oturumları, bir sekmede uzun sorgu sürerken diğerinde sorgu, iptal, kirli metin koruma, normal kapanış/yeniden açılma, ayar ve log erişimi.
- **Yayın testleri:** Windows FileVersionInfo ile Company/Product/Description/Copyright/Assembly/File/InformationalVersion ve ICO; sunucu geçmişinde bağlantı dizesi/parola biçimi reddi; tüm final form görüntüleri.

Önceki 117 test; GO/kaçışlar, satır ve bellek sınırları, açık transaction davranışı, aktif oturumlar, kopya/orijinal koruması, rebuild, backup/restore onayları, WITH REPLACE/FULL sınırlaması, kayıp yanıt doğrulaması, özellikler, CHECKDB, CSV, log ve ayar regresyonlarını kapsar.

## Paket doğrulamasının yöntemi

1. `dist/TpSqlManager-1.0.0` kendi çalışma dizininden doğrulandı.
2. Son ZIP, `%TEMP%/TpSqlManager_Release_<GUID>/FinalApplication` dizinine açıldı; geliştirme dizininden farklı çalışma dizininde doğrulandı. EXE özetleri eşleşti.

`Build/PortableProbe.csproj` geliştirme uygulamasına derleme referansı içermez. Seçilen paketin EXE'sini açık dosya yolundan yükler, gerçek `Program.Main` / normal WinForms mesaj döngüsünü çalıştırır; UI sınıflarının kendi metotlarıyla bağlantı, listeleme, SELECT, LocalAppData ayar/log ve kesme/kapanışı doğrular. Her kaynakta ayrıca **gerçek TpSqlManager.exe ayrı OS sürecinde** açılır; sürümlü pencere/yanıt ve normal exit 0 kapanışı denetlenir. Ayrı OS sürecinde SQL düğmelerine robot girişi yapılmaz; SQL/ayar/log doğrulaması giriş noktası test düzeneğindedir. Test düzeneği dağıtıma konmaz.

Computer Use düğme/klavye robotu iki başlangıç denemesinde `windows sandbox failed: helper_unknown_error: setup refresh had errors` nedeniyle çalışmadı. Bu yöntem manuel/robot tıklama testi olarak raporlanmaz. Asıl uygulamanın paket içindeki kodu, giriş noktası ve ayrı ürün süreci gerçekten çalıştırılmıştır. Her iki paket kontrolünde `WindowsAdmin=False`; ayarların mevcut değerleri korunmuş, EXE dizinine ayar/log yazılmamıştır.

## Simülasyonlar ve test edilmeyenler

- DBCC bozulma kanıtları (2537/2570 dahil), bilinmeyen çıktı/taşıma sınıfları ve kayıp yanıt enjeksiyonları sentetik; sağlıklı tam/fiziksel CHECKDB ve yetki reddi gerçektir. Gerçek dosya bozma/onarım yapılmadı.
- CHECKDB iptali için deterministik WAITFOR adaptöründe gerçek SqlCommand.Cancel kullanıldı; büyük DBCC taramasının ortasında iptal ayrıca doğrulanmadı. E2E D/E'nin normal sorgu iptalleri gerçek WAITFOR sorgularıdır.
- Sıkıştırma sürüm/edisyon matrisi birim testidir; gerçek Express sıkıştırma reddi test edildi. Olumlu sıkıştırma farklı edisyonda denenmedi.
- Çoklu monitör koordinatları ve %125 Control.Scale önceki regresyon simülasyonlarıdır. Fiziksel monitör geçişi, işletim sistemi DPI değişimi ve çözünürlük değişimi yapılmadı.
- SQL Server 2008 R2/2012/2014/2016/2017/2022 ve diğer sürümler, başarılı SQL Authentication, uzak SQL/UNC, TLS/sertifika kombinasyonları ve Windows 10 gerçek ortam testine dahil değildir.

## Kanıtlar ve temizlik

`TestResults/Release/debug-build.log`, `release-build.log`, `all-tests-final.txt`, `dist-probe.txt`, `temp-probe.txt`. Final formlar 1300×700 ve 1850×1000 pencerelerde, sırasıyla 1366×768 ve 1920×1080 ekranlara sığacak biçimde incelendi; 28 PNG `TestResults/Release` altındadır. Uzun ad/yollar için metin alanı ve tablo kaydırma/kopyalama davranışı korunur.

Son durumda test DB: **0**; TestResults altında operasyonel MDF/NDF/LDF/BAK: **0**; yeni fixture CSV/geçici ayar/log artığı: **0**. Ayrı oluşturulan `%TEMP%` paket kopyaları temizlendi. Görseller/raporlar ve SQL Server'ın otomatik msdb geçmişi korunur. Mevcut kullanıcı ayarları/logları uygulamanın amaçlanan LocalAppData konumunda kalır; bunlar dağıtım paketinde değildir. ACL veya SQL hizmeti yapılandırması değiştirilmedi.

## 29 Aralık 2026 — tablo/view SQL erişimi

- Son tam regresyon: 132 başarılı, 0 başarısız (mevcut 126 + yeni 6). Debug/Release: 0 hata, 0 uyarı.
- Yeni çevrimdışı kontrol: view başlığında CREATE/ALTER/CREATE OR ALTER, yorumlar, kaçış ve yeniden adlandırma.
- Yeni gerçek SQL Server 2019 Windows Authentication kontrolleri: tablo CREATE roundtrip ve kolon/kısıt eşliği; yorumlu ALTER şablonları; view CREATE/ALTER/yeniden adlandırma ve ANSI ayarları; şifreli/eksik nesne ve iptal; gerçek WinForms ağacında Tag/menü görünürlüğü ve doğru veritabanında yürütülmemiş yeni sekmeler.
- WinForms kontrolü C# test düzeneğiyle programatik olarak yapıldı; fiziksel sağ tık otomasyonu değildir. Yeni entegrasyon testleri sadece TpSqlManager_Test_Script_ veritabanında çalıştı. Son tüm test DB sayısı: 0.
- Gerçek SQL Server 2008 R2 ve diğer motor sürümleri, başarılı SQL Authentication, ayrı kısıtlı kullanıcıyla VIEW DEFINITION reddi test edilmedi. Kullanılan katalog alanları SQL Server 2008 R2 uyumludur; kaynak incelemesi gerçek sürüm testi sayılmaz.
- Paket: 4 dosya; 5/5 SHA-256 eşleşti. EXE 419.840, ZIP 172.869 bayt. Ayrıntılar REPORT_OBJECT_SQL.md; yerel ayrıntılı çıktı TestResults/script-regression.log.
