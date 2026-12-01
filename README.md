# TpSqlManager

TeknoPass için taşınabilir SQL Server yönetim uygulaması. GÖREV 01 ve GÖREV 02 tamamlandı.

## Çalıştırma

Windows 10/11 ve .NET Framework 4.8 gerekir. `bin\Release\TpSqlManager.exe` ile yanındaki `TpSqlManager.exe.config` dosyasını birlikte taşıyın. Kurulum, SSMS, SMO veya NuGet paketi gerekmez. DPI ayarı config dosyasında bulunduğundan bu aşamada tek dosyalı dağıtım sunulmaz.

Sunucu adresini yazın veya bulunan yerel örneği seçin. Windows veya SQL Server kimlik doğrulamasını seçip **Bağlan** düğmesine basın. **Bağlantıyı test et** oturum açmadan erişimi doğrular. Şifreleme, sertifikaya güven ve bağlantı/metadata sorgusu zaman aşımı üst bölümden ayarlanır. Sertifikaya güven seçeneği sertifika doğrulamasını atlar; yalnızca bilinçli olarak etkinleştirin.

Soldaki veritabanını açınca kullanıcı tabloları yüklenir. Tablo açılınca kolonlar, veri tipleri, NULL/PK bilgileri; Views ve Stored Procedures klasörleri açılınca ilgili nesneler getirilir. Yetkiler nedeniyle görünmeyen nesneler olabilir. Tabloya sağ tıklayarak ilk 100/1000 kayıt ve kayıt sayısını sorgulayabilir, yapıyı inceleyebilir veya SQL şablonu oluşturabilirsiniz. INSERT/UPDATE/DELETE şablonları otomatik çalıştırılmaz. **Yenile** listeyi günceller. Metadata bağlantıları çağrı sonunda kapatılır; her sorgu sekmesi ise kendi fiziksel SQL oturumunu sekme kapanana veya sunucu bağlantısı kesilene kadar korur. Ağ kesintisi bir sonraki işlemde tespit edilir; kaybolan sorgu oturumu otomatik yeniden açılmaz.

Parolalar diske yazılmaz. Bağlantı bilgileri etkin oturumlar için bellekte tutulur. Son on başarılı sunucu adresi `%LOCALAPPDATA%\TeknoPass\TpSqlManager\servers.json` içinde saklanır. Attach/Detach/Backup/Restore ve sağlık kontrolü araçları henüz etkin değildir.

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

Sunucu argümanı verilmezse entegrasyon testleri atlanır. Verildiğinde yalnızca kendi oluşturduğu benzersiz `TpSqlManager_Test_` veritabanlarında yazma/DDL/DBCC testleri yapar ve sonunda bu veritabanlarını siler. Çalıştıran hesabın veritabanı oluşturma yetkisi gerekir. Diğer veritabanlarına yazmaz. Görsel test çıktıları ve test ayarları `TestResults` içine yazılır. GÖREV 01 regresyonu ve GÖREV 02 testleri aynı çalıştırıcıdadır. Gerçek SQL Authentication, uzak sunucu, sertifika ve farklı SQL Server sürümleri için ayrıca doğrulama gerekir. Ayrıntılar REPORT_TASK02.md içindedir.
