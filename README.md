# TpSqlManager

TeknoPass için taşınabilir SQL Server yönetim uygulaması. Bu sürüm yalnızca GÖREV 01 kapsamındadır.

## Çalıştırma

Windows 10/11 ve .NET Framework 4.8 gerekir. `bin\Release\TpSqlManager.exe` ile yanındaki `TpSqlManager.exe.config` dosyasını birlikte taşıyın. Kurulum, SSMS, SMO veya NuGet paketi gerekmez. DPI ayarı config dosyasında bulunduğundan bu aşamada tek dosyalı dağıtım sunulmaz.

Sunucu adresini yazın veya bulunan yerel örneği seçin. Windows veya SQL Server kimlik doğrulamasını seçip **Bağlan** düğmesine basın. **Bağlantıyı test et** oturum açmadan erişimi doğrular. Şifreleme, sertifikaya güven ve bağlantı/metadata sorgusu zaman aşımı üst bölümden ayarlanır. Sertifikaya güven seçeneği sertifika doğrulamasını atlar; yalnızca bilinçli olarak etkinleştirin.

Soldaki veritabanını açınca kullanıcı tabloları yüklenir. Sistem veritabanları, durum ve erişim bilgisi ayrıca gösterilir. Yetkiler nedeniyle görünmeyen nesneler olabilir. **Yenile** listeyi günceller; **Bağlantıyı kes** bellekte tutulan oturumu kapatır. İşlem sürerken aynı düğme iptal isteği gönderir. Fiziksel SQL bağlantıları her servis çağrısından sonra kapatılır; arayüzdeki bağlantı durumu mantıksal oturumu gösterir. Sonradan oluşan ağ kesintisi bir sonraki işlemde tespit edilir.

Parolalar diske yazılmaz. Aktif SQL oturumu boyunca yeniden bağlantı için bellekte tutulur, bağlantı kesilince referans temizlenir. Son on başarılı sunucu adresi `%LOCALAPPDATA%\TeknoPass\TpSqlManager\servers.json` içinde saklanır. Bu sürümde sorgu çalıştırma ve yönetim araçları etkin değildir; sonraki görevlerin onayı beklenir.

## Derleme ve doğrulama

Visual Studio MSBuild ve .NET Framework 4.8 Developer/Targeting Pack gerekir.

```powershell
MSBuild.exe TpSqlManager.sln /t:Rebuild /p:Configuration=Release
MSBuild.exe Tests\TpSqlManager.Tests.csproj /t:Build /p:Configuration=Debug
.\Tests\bin\TpSqlManager.Tests.exe '.\SQL2019'
```

Sunucu argümanı verilmezse entegrasyon testi atlanır. Verildiğinde yalnızca kendi oluşturduğu benzersiz `TpSqlManager_Test_` veritabanına tablo ekler ve sonunda bu veritabanını siler. Çalıştıran hesabın veritabanı oluşturma yetkisi gerekir. Diğer veritabanlarına yazmaz. Görsel test çıktıları ve test ayarları `TestResults` içine yazılır. Gerçek SQL Authentication, uzak sunucu, sertifika ve farklı SQL Server sürümleri için ayrıca doğrulama gerekir.
