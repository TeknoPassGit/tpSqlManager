# TpSqlManager

TeknoPass için taşınabilir SQL Server yönetim uygulaması. GÖREV 01–04 tamamlandı.

## Çalıştırma

Windows 10/11 ve .NET Framework 4.8 gerekir. `bin\Release\TpSqlManager.exe` ile yanındaki `TpSqlManager.exe.config` dosyasını birlikte taşıyın. Kurulum, SSMS, SMO veya NuGet paketi gerekmez. DPI ayarı config dosyasında bulunduğundan bu aşamada tek dosyalı dağıtım sunulmaz.

Sunucu adresini yazın veya bulunan yerel örneği seçin. Windows veya SQL Server kimlik doğrulamasını seçip **Bağlan** düğmesine basın. **Bağlantıyı test et** oturum açmadan erişimi doğrular. Şifreleme, sertifikaya güven ve bağlantı/metadata sorgusu zaman aşımı üst bölümden ayarlanır. Sertifikaya güven seçeneği sertifika doğrulamasını atlar; yalnızca bilinçli olarak etkinleştirin.

Soldaki veritabanını açınca kullanıcı tabloları yüklenir. Tablo açılınca kolonlar, veri tipleri, NULL/PK bilgileri; Views ve Stored Procedures klasörleri açılınca ilgili nesneler getirilir. Yetkiler nedeniyle görünmeyen nesneler olabilir. Tabloya sağ tıklayarak ilk 100/1000 kayıt ve kayıt sayısını sorgulayabilir, yapıyı inceleyebilir veya SQL şablonu oluşturabilirsiniz. INSERT/UPDATE/DELETE şablonları otomatik çalıştırılmaz. **Yenile** listeyi günceller. Metadata bağlantıları çağrı sonunda kapatılır; her sorgu sekmesi ise kendi fiziksel SQL oturumunu sekme kapanana veya sunucu bağlantısı kesilene kadar korur. Ağ kesintisi bir sonraki işlemde tespit edilir; kaybolan sorgu oturumu otomatik yeniden açılmaz.

Parolalar diske yazılmaz. Bağlantı bilgileri etkin oturumlar için bellekte tutulur. Son on başarılı sunucu adresi `%LOCALAPPDATA%\TeknoPass\TpSqlManager\servers.json` içinde saklanır. Sağlık kontrolü ve Ayarlar araçları henüz etkin değildir.

## Attach ve Detach

Bu sürümde Attach/Detach, dosya sahipliği ve tüm bağlantıların güvenilir görünürlüğü için SQL Server **sysadmin** hesabı gerektirir; uygulama yetki artırmaz. Yönetim bağlantısı master üzerinden açılır.

**Attach:** MDF, tüm NDF ve tüm LDF dosyalarını ekleyin. Yerel sunucu SQL Server'ın bildirdiği makine adına göre tanınır; dosya seçici ve dosya boyutları kullanılabilir. MDF adından veritabanı adı önerilir. Aynı klasördeki LDF adayları açılır listeden ayrıca eklenir; benzer dosya adı kesin eşleşme değildir. Listeden kaldırmak fiziksel dosyayı silmez. SQL önizlemesini ve uyarıları ikinci sekmeden inceleyin.

Yerelde varsayılan **B) Kopyaları oluşturup attach et** seçeneğidir. Hedef klasörü seçin. Uygulama tüm seçilen dosyaları, yeterli disk alanı kontrolünden sonra, mevcut dosyaların üzerine yazmadan kopyalar. İlerleme gerçek kopyalanan bayt sayısıdır. SQL yalnızca kopyalama tamamlandıktan sonra çalıştırılır. Başarısızlık/iptalde oluşturulan kopyaların yolları gösterilir; kısmi dosyalar da otomatik silinmez. **A) Orijinalleri kullan** ayrıca onay ister. Attach dosyaları SQL Server'ın sürümüne yükseltebilir; eski sürüme geri dönüş mümkün olmayabilir. Önce yedek alın.

LDF gerçekten yoksa ayrı **FOR ATTACH_REBUILD_LOG** seçeneği kapalı başlangıç durumundan açıkça seçilmeli ve ayrıca onaylanmalıdır. Tüm veri dosyaları ve uygun kapanış durumu gerekebilir; başarı veya bozuk MDF onarımı vaat edilmez. Log yedekleme zinciri etkilenebilir; sonrasında tam yedek alınmalıdır. Özgün log hâlâ sunucuda bulunuyorsa, SQL Server'ın onu kullanmasını önlemek için rebuild engellenir. Uygulama log silmez/yeniden adlandırmaz; standart attach başarısızlığından sonra otomatik rebuild veya başka kurtarma komutu denemez.

Uzak sunucunun `C:\...` yolu istemci bilgisayarına ait değildir. Uzak yolları manuel girin; istemcide dosyanın bulunmaması uzak dosyanın yokluğu olarak raporlanmaz. Yerel dosya seçmek sunucuya aktarım yapmaz. Uzak kopyalama yalnızca tüm kaynaklar ve hedef erişilebilir UNC yolları olduğunda denenebilir. SQL hizmetinin ve Windows Authentication ile bağlanan hesabın dosya erişimleri ayrıca uygun olmalıdır. **Uygulama NTFS izinlerini değiştirmez.**

MDF'nin dosya listesi salt okunur olarak kontrol edilir. Eksik NDF/LDF, bağlı veritabanının kullandığı dosya, aynı ad, sistem adı veya tekrar dosya durumunda işlem engellenir. İkincil/log dosyalarının MDF içindeki özgün dosya adlarıyla tekil eşleşmesi gerekir; yeniden adlandırılmış veya aynı adla farklı klasörlerde bulunan ikincil/log dosyaları ve FILESTREAM düzenleri bu sürümde desteklenmez. Dosya incelemesi için kullanılan DBCC CHECKPRIMARYFILE / xp_fileexist desteklenmez veya erişilemezse işlem güvenli biçimde durur; denetimsiz attach denenmez.

**Detach:** araç çubuğundan veya kullanıcı veritabanına sağ tıklayarak açın. Durum, erişim modu, dosyalar/boyutlar, aktif bağlantılar ve uygulama sorgu sekmeleri gösterilir. Sunucu ve veritabanını kontrol edip onaylayın. İlgili uygulama oturumlarının kapatılması için ayrıca onay sorulur; çalışan sorgular iptal edilebilir, açık transaction'lar SQL Server oturumu kapatırken geri alınabilir. Kaydedilmemiş sorgu metinleri sekmelerde korunur. Diğer veritabanlarının oturumları kapatılmaz. Eski sekmeler yeni bir veritabanında çalıştırılamaz.

Dış aktif bağlantılar zorla sonlandırılmaz. Bu sürümde KILL, SINGLE_USER veya ROLLBACK IMMEDIATE seçeneği yoktur; erişim modu değiştirilmez. Aktif bağlantılar sürüyorsa detach reddedilir. İşlem sp_detach_db ile yapılır; dosyalar silinmez. Sonrasında sunucudan ayrılma doğrulanır; dosya yolları sonuç alanından Ctrl+A/C ile veya tablodan Ctrl+C ile kopyalanabilir.

Attach/Detach asenkrondur ve aynı anda ikinci yönetim işlemi başlatılamaz. SQL aşamasında yapay yüzde yerine belirsiz ilerleme göstergesi kullanılır. Zaman aşımı/yanıt kaybında sunucu bağımsız bağlantıyla yeniden sorgulanır. Sonuç doğrulanamazsa **BELİRSİZ** gösterilir, işlem düğmesi kilitlenir; **Durumu yeniden sorgula** yalnızca okuma yapar. Otomatik işlem tekrarı yoktur. İşlem sürerken kapanış isteği uyarı verir; iptal istenebilir ancak doğrulama tamamlanana kadar yönetim penceresi açık kalır.

## Backup ve Restore

Bu sürüm Backup/Restore için güvenilir dosya sahipliği, sunucu durumu ve msdb geçmişi kontrolleri nedeniyle **sysadmin** gerektirir. Uygulama yetki veya NTFS izni vermez. Yönetim bağlantısı master üzerinden açılır. Attach/Detach/Backup/Restore ortak işlem kilidi kullanır; aynı anda ikinci yönetim işlemi başlatılamaz. Normal sorgu oturumları ayrı kalır.

**Yedek Al:** araç çubuğundan veya veritabanına sağ tıklayarak açın. Yalnızca tam veritabanı yedeği alınır. COPY_ONLY ve CHECKSUM varsayılan seçilidir; sıkıştırma desteklenen sürüm/edisyonlarda açılabilir, Express/Web'de kapalıdır. Dosya adı `VeritabaniAdi_yyyyMMdd_HHmmss.bak` olarak önerilir; ilk klasör önerisi sunucunun veri klasörüdür, istediğiniz yedek klasörünü seçebilirsiniz. SQL önizlemesindeki dosya ve seçenekleri inceleyin.

Mevcut BAK dosyasında varsayılan davranış yazmamak ve yeni ad önermektir. Önceki setleri koruyarak eklemek istiyorsanız **Mevcut medyaya yeni backup set ekle** seçeneğini işaretleyin ve ayrıca onaylayın. INIT/FORMAT gönderilmez; mevcut setleri silen bir medya yenileme seçeneği sunulmaz. İstemciden yeni olduğu doğrulanan hedef CreateNew ile ayrılır. İşlem başarısızsa boş/kısmi dosyalar da otomatik silinmez. Dosya varlığı güvenilir doğrulanamıyorsa ayrı uyarı ve onay istenir.

**Sonrasında VERIFYONLY** seçeneği medyayı denetler. Backup ve VERIFYONLY sonuçları ayrı gösterilir; doğrulama hatası yedek komutunun hatası gibi sunulmaz. VERIFYONLY gerçek restore veya DBCC CHECKDB yerine geçmez. Tamamlanınca yol, erişilebiliyorsa boyut, süre ve özgün SQL mesajları gösterilir.

**Restore:** BAK yolunu girip **Yedek bilgilerini oku** seçin. Dosya seçmek restore başlatmaz. HEADERONLY ile tüm backup setleri listelenir; seçimdeki `FILE` pozisyonu FILELISTONLY, VERIFYONLY ve RESTORE için doğru kullanılır. Differential/log setleri tanınır fakat restore edilmez. Çok aileli/striped medya ve özel dosya türleri bu sürümde reddedilir. Kaynak sürümü hedef sürümden yeniyse işlem engellenir.

Yeni hedef adı ve dosya yollarını belirleyin. Varsayılan veri/log klasörleri SQL Server'dan, bulunamazsa master dosyalarından önerilir; bulunamazsa manuel yol gerekir. **Yolları öner / uygula** tüm dosyalar için WITH MOVE hedefi oluşturur. Her hedef hücresi ayrı düzenlenebilir. Veritabanı adını değiştirmek elle düzenlediğiniz yolları sessizce değiştirmez; yeniden öneri için düğmeyi kullanın. Tüm yerel hedef klasörleri önceden oluşturulmuş ve erişilebilir olmalıdır. Tekrar hedef, başka veritabanına ait dosya, kaynak BAK'ın kendisi veya bağımsız mevcut dosya hedef olarak reddedilir. Yerelde boş alan kontrol edilir.

Varsayılan yeni veritabanına restore yapılır. **Mevcut veritabanının üzerine restore** kapalı başlar. Üzerine restore için mevcut veritabanı SIMPLE recovery modelinde olmalı; hedef adı elle birebir yazılmalı ve veri kaybı açıkça onaylanmalıdır. Önce hedefin yedeğini alın. FULL/BULK_LOGGED hedeflerde tail-log yedeği gerekebileceği için bu sürüm üzerine restoreyi engeller; tail-log almaz ve gereksinimini atlamaz. Bu durumda yeni veritabanına restore edin veya DBA ile planlayın. Sistem veritabanları hedef olamaz. REPLACE yalnızca bu açık onaylarla üretilir.

İlgili uygulama sorgu oturumlarının kapatılması ayrıca onaylanır; kaydedilmemiş metinler korunur, eski sekmeler geçersiz olur. Diğer veritabanlarının oturumları etkilenmez. Dış aktif bağlantılar zorla kapatılmaz; kaldıklarında restore engellenir. SINGLE_USER/ROLLBACK IMMEDIATE ve erişim modu değişikliği uygulanmaz. Başarısız restore sonrasında uygulama veritabanı veya dosya silmez.

Başarılı restore için ONLINE durum, yeni ve en son msdb restore kaydı, seçilen backup set kimliği/pozisyonu ve dosya eşleşmesi kontrol edilir. Gezgin yenilenir ve hedef seçilir. Dosyalar ve Compatibility Level gösterilir; compatibility otomatik değiştirilmez. **CHECKDB sorgusu aç** yalnızca editöre sorgu ekler; inceleyip F5 ile kendiniz çalıştırın.

İlerleme, SQL Server STATS=5 bilgi mesajlarının gerçek yüzdesinden alınır; yoksa belirsiz gösterge kullanılır. Süre ayrıca güncellenir. İptal isteği kesin iptal sonucu olarak sunulmaz. Zaman aşımı/yanıt kaybında durum bağımsız okunur; doğrulanamazsa BELİRSİZ gösterilir, otomatik tekrar yapılmaz. Backup, benzersiz işlem işaretli set ve gerektiğinde VERIFYONLY ile; restore, ONLINE/geçmiş/dosya bilgileriyle denetlenir. **Durumu yeniden sorgula** salt okunurdur. Büyük medyanın VERIFYONLY denetimi uzun sürebilir; belirsiz sonuç uzlaştırması ilk iptal isteğinden bağımsız devam edebilir.

Uzak sunucuda Windows/UNC yollarını manuel girin. Yerel dosya seçmek aktarım yapmaz; uzak dosya yokluğu ve disk alanı doğrulanmış gibi gösterilmez. Uzak hedeflerin yeni/boş olduğunu bağımsız kontrol ettiğinize dair ayrı onay gerekir. Windows dosya izinleri otomatik değiştirilmez.

## Sorgu editörü

Bağlandıktan sonra **Yeni Sorgu** veya **Ctrl+N** ile sorgu sekmesi açın. Her sekmenin veritabanı seçimi ve SQL oturumu bağımsızdır. Geçici tablolar ve transaction'lar aynı sekmedeki sonraki çalıştırmalarda korunur. Bağlantısı kesilen sekmeler yeni sunucuda çalıştırılamaz; metni inceleyerek yeni sekmeye aktarın. En fazla 16 sekme açılabilir.

- **F5:** seçili metin varsa seçimi, yoksa tüm editörü çalıştırır.
- **İptal:** aktif sekmedeki sorguya iptal isteği gönderir. Diğer sekmeler kullanılabilir.
- **Ctrl+O / Ctrl+S / Ctrl+W:** SQL dosyası aç / kaydet / sekmeyi kapat. Aynı komutlar sorgu sekmesinin sağ tık menüsündedir; dosya açmak için bağlantı gerekir.
- **Ctrl+F:** metin bul. Ctrl+A/C/V/Z ve Ctrl+Y desteklenir. Editör düz metin yapıştırır; UTF-8 (BOM'lu/BOM'suz) ve BOM'lu UTF-16 dosyaları okunur, UTF-8 BOM ile kaydedilir. Dosya sınırı 8 MiB; 256 Ki karakterden uzun metinlerde renklendirme uygulanmaz.
- **Süre/sn:** sorgu zaman aşımı; varsayılan 30 saniye, 0 sınırsız. Üstteki bağlantı zaman aşımından bağımsızdır.
- **Satır sınırı:** varsayılan 10.000, 1–100.000 arası. Sınır tüm çalıştırmadaki toplam görüntülenen satırlara uygulanır. Sonraki sonuç kümeleri boş şemalarıyla gösterilebilir; tüm sonuçlar tüketilir ve sonraki batch'ler çalıştırılır. SQL metnine TOP/SET ROWCOUNT eklenmez.

GO tek başına bir satırda batch ayırır; sonuna satır yorumu eklenebilir. Metin, kaçışlı nesne adı veya yorum içindeki GO ayırıcı sayılmaz. `GO 2` gibi tekrar sayıları ve GO satırını kesen çok satırlı yorumlar açık hata ile reddedilir; sorguyu açık GO satırlarıyla düzenleyin. GO haricindeki batch metni korunur.

Sonuçlar salt okunurdur; NULL mor `NULL` olarak, boş metin boş hücre olarak görünür. Hücreler veya satır başlığıyla satır seçip Ctrl+C ile kopyalayın. Bir çalıştırmada yaklaşık 64 MiB saklanan veri bütçesi, 100 sonuç kümesi, 512 sütun ve hücre başına 32.768 karakter / 16.384 ikili bayt sınırı vardır. Kesilen hücreler `… [kesildi]` ile işaretlenir; sınırlar Sonuçlar başlığında, durum çubuğunda ve Mesajlar'da belirtilir. Bu bütçe tüm uygulamanın toplam işlem belleği için garanti değildir. Çok büyük sorguların sonuçlarını tamamen tüketmek zaman alabilir; gerektiğinde iptal edin.

**Mesajlar** başlangıç/bitiş, toplam süre, tamamlanan batch, etkilenen/görüntülenen/okunan kayıt sayısı, PRINT/bilgi mesajları ve orijinal SQL hatalarını gösterir. Mesajlar sorgu tamamlandığında gösterilir. SQL Server NOCOUNT nedeniyle sayı bildirmiyorsa bu açıkça belirtilir. Hata ve iptalde önceki işlemler kısmen uygulanmış olabilir.

WHERE içermeyen UPDATE/DELETE ve DROP/TRUNCATE için onay sorulur. Bu kontrol yorum ve metin değerlerini ayırt eden muhafazakâr bir sözcük çözümleyici kullanır; tam T-SQL ayrıştırıcısı veya güvenlik garantisi değildir. EXEC/prosedür etkileri önceden belirlenemeyebilir. SQL otomatik düzeltilmez; COMMIT/ROLLBACK sizin kararınızdır. Çalışan sorgu veya açık/bilinmeyen transaction bulunan sekme kapanırken uyarı gösterilir. Oturumun kapanması açık transaction'ların SQL Server tarafından geri alınmasına neden olabilir. İptal daha önce tamamlanmış işlemleri geri almaz.

## Derleme ve doğrulama

Visual Studio MSBuild ve .NET Framework 4.8 Developer/Targeting Pack gerekir.

```powershell
MSBuild.exe TpSqlManager.sln /t:Rebuild /p:Configuration=Release
MSBuild.exe Tests\TpSqlManager.Tests.csproj /t:Build /p:Configuration=Debug
.\Tests\bin\TpSqlManager.Tests.exe '.\SQL2019'
```

Sunucu argümanı verilmezse entegrasyon testleri atlanır. Verildiğinde yalnızca kendi oluşturduğu benzersiz `TpSqlManager_Test_` veritabanlarında yazma/DDL/DBCC/Attach/Detach/Backup/Restore testleri yapar ve sonunda bu veritabanlarını siler. Diğer veritabanlarına yazmaz. Önceki 60 regresyon ve yeni Backup/Restore testleri aynı çalıştırıcıdadır. Yönetim testleri sysadmin ve test dosyalarına erişim gerektirir. SQL dosyaları `TestResults/SqlAccess03/task03-<GUID>` ve `task04-<GUID>` köklerinde oluşturulur. Bu klasörde SQL hizmet hesabı ve Windows bağlantı hesabının uygun erişimi önceden sağlanmalıdır; test kodu ACL vermez. Yalnızca oluşturulduğu kaydedilen test dosyaları temizlenir. Görseller, sonuçlar ve sahiplik manifestleri denetim için korunur. SQL Server'ın msdb'ye kendisinin yazdığı backup/restore geçmişi silinmez.

Gerçek SQL Authentication, uzak sunucu/UNC, sertifika ve farklı SQL Server sürümleri için ayrıca doğrulama gerekir. Son rapor REPORT_TASK04.md; önceki raporlar REPORT_TASK01.md, REPORT_TASK02.md ve REPORT_TASK03.md içindedir.
