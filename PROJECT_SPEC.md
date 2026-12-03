# TpSqlManager – Proje Geliştirme Talimatı

## Sonraki kullanıcı talimatı — public yayın

3 Aralık 2026: Kullanıcı mevcut `https://github.com/TeknoPassGit/tpSqlManager` public deposuna gönderimi ve serbest kullanım/paylaşım lisansı eklenmesini onayladı. Aşağıdaki ilk geliştirme talimatlarındaki uzak depo/yayın sınırlaması bu belirtilen hedef için kaldırılmıştır. MIT lisansı kaynak ve dağıtım paketine eklenir; müşteri verileri, kimlik bilgileri ve test artıkları paylaşılmaz.

## 1. Projenin amacı

TeknoPass teknik destek ve yazılım geliştirme ekibi için SQL Server Management Studio kurulumuna ihtiyaç duymadan temel SQL Server yönetim işlemlerini gerçekleştirebilen, hafif, hızlı, güvenilir ve taşınabilir bir Windows masaüstü uygulaması geliştireceğiz.

Uygulama adı: **TpSqlManager**

Çalışma klasörü: `F:\ProjeC\TpSqlManager`

Amacımız Management Studio'nun tamamını kopyalamak değil, günlük veritabanı yönetim ihtiyaçlarını karşılayan pratik bir araç oluşturmaktır.

## 2. Kesin teknik gereksinimler

- Programlama dili: C#
- Framework: .NET Framework 4.8
- Arayüz: Windows Forms
- Platform: AnyCPU
- SQL bağlantı kütüphanesi: System.Data.SqlClient
- SQL Server 2008 R2, 2012, 2014, 2016, 2017, 2019, 2022 ve sonraki uyumlu sürümleri desteklemeli.
- Express ve diğer SQL Server edisyonlarıyla çalışabilmeli.
- Windows 10 ve Windows 11 uyumlu olmalı.
- Management Studio veya SMO kurulumu gerektirmemeli.
- Zorunlu olmadıkça harici NuGet paketi kullanılmamalı.
- Mümkünse tek EXE olarak dağıtılabilmeli.
- Kurulum gerektirmeden çalışabilmeli.
- EXE boyutu mümkün olduğunca küçük tutulmalı.
- Uygulama dili Türkçe olmalı.
- SQL Server 2008 R2 tarafından desteklenmeyen SQL komutları koşulsuz kullanılmamalı.
- Uzun süren işlemler arayüzü dondurmamalı.
- Uygulama SQL Server motorunun yerine geçmeyecek; mevcut yerel veya uzak SQL Server örneklerine bağlanacaktır.

## 3. Kaynak kodu yönetimi

- Öncelikle çalışma klasörünü ve mevcut geliştirme ortamını kontrol et.
- Yerel Git deposu oluştur.
- Uygun .gitignore dosyası hazırla.
- GitHub veya herhangi bir uzak Git deposu oluşturma.
- Her başarıyla tamamlanan geliştirme aşamasından sonra commit oluştur.
- Her aşamada derleme ve regresyon kontrolleri yap.
- Gereksiz yedek dosyaları oluşturma.
- Çalışan özellikleri sonraki aşamalarda bozma.
- Proje klasörü dışındaki dosyaları izinsiz değiştirme.

## 4. Kullanıcı arayüzü

Modern, sade, profesyonel ve TeknoPass kurumsal kimliğine uygun bir tasarım oluştur.

Windows Forms kullanılmasına rağmen klasik, eski nesil WinForms görünümünden uzak dur.

Tasarım özellikleri:

- Koyu lacivert, antrasit ve modern mavi tonları.
- Okunaklı yazı tipleri.
- Dengeli boşluklar.
- Modern butonlar ve sade ikonlar.
- Gereksiz çerçeve ve tekrarlanan başlıklar kullanılmamalı.
- Yeniden boyutlandırılabilir pencere.
- Yüksek DPI ve çoklu monitör desteği.
- 1366x768 ve 1920x1080 çözünürlüklerde kullanılabilirlik.
- Paneller arasındaki genişlik kullanıcı tarafından değiştirilebilmeli.

### Ana ekran yerleşimi

Üst bölüm:

- Sunucu adresi
- Kimlik doğrulama tipi
- Kullanıcı adı
- Şifre
- Bağlan / Bağlantıyı Kes
- Aktif SQL Server sürümü

Araç çubuğu:

- Yeni Sorgu
- Attach
- Detach
- Backup
- Restore
- Yenile
- Veritabanı Kontrolü
- Ayarlar

Sol panel, TreeView:

- SQL Server
- Veritabanları
- Tablolar
- Kolonlar
- Views
- Stored Procedures

Sağ üst panel:

- Sekmeli SQL sorgu editörü.
- Aktif veritabanı seçimi.
- Sorguyu çalıştırma ve iptal etme butonları.

Sağ alt panel:

- Sorgu sonuçları.
- DataGridView.
- Mesajlar.
- Hata detayları.

Alt durum çubuğu:

- Bağlantı durumu.
- Aktif sunucu.
- Aktif veritabanı.
- İşlem süresi.
- Etkilenen kayıt sayısı.

## 5. SQL Server bağlantı yönetimi

Aşağıdaki bağlantı biçimleri desteklenmeli:

- localhost
- .
- .\SQLEXPRESS
- BilgisayarAdı\Instance
- IP adresi
- IP adresi,port

Kimlik doğrulama seçenekleri:

- Windows Authentication
- SQL Server Authentication

Ek özellikler:

- Yerel SQL Server instance'larını mümkün olduğunca otomatik tespit et.
- Manuel sunucu adresi girişine her zaman izin ver.
- Bağlantıyı test et.
- SQL Server sürümünü ve edisyonunu tespit et.
- Son kullanılan sunucu adreslerini hatırla.
- Bağlantı zaman aşımı ayarlanabilsin.
- Şifreler varsayılan olarak kaydedilmesin.
- Şifre kaydetme özelliği eklenirse Windows DPAPI ile korunsun.
- Sertifika ve şifreleme ayarları kullanıcı tarafından yönetilebilsin.
- Bağlantı hatalarını anlaşılır Türkçe açıklamalarla göster.
- SQL Server tarafından döndürülen orijinal hata mesajını da göster.

## 6. Veritabanı gezgini

Sunucuya bağlanıldığında:

- Veritabanlarını listele.
- Veritabanı durumunu göster.
- Sistem veritabanlarını ayırt et.
- Tabloları listele.
- Kolon adlarını, veri tiplerini ve NULL durumlarını göster.
- Primary Key bilgilerini göster.
- Views ve Stored Procedures nesnelerini listele.
- Alt nesneleri ihtiyaç duyulduğunda yükle.
- Büyük veritabanlarında gereksiz sorgular çalıştırma.

Tabloya sağ tıklandığında:

- İlk 100 kaydı göster.
- İlk 1000 kaydı göster.
- Kayıt sayısını göster.
- Tablo yapısını göster.
- SELECT sorgusu oluştur.
- INSERT sorgusu şablonu oluştur.
- UPDATE sorgusu şablonu oluştur.
- DELETE sorgusu şablonu oluştur.
- Tablo adını kopyala.

Oluşturulan sorgular otomatik çalıştırılmamalı, editöre aktarılmalıdır.

## 7. SQL sorgu editörü

Aşağıdaki işlemleri destekle:

- SELECT
- INSERT
- UPDATE
- DELETE
- CREATE
- ALTER
- DROP
- EXEC
- DBCC

Editör özellikleri:

- SQL anahtar kelimelerinin renklendirilmesi.
- Satır numaraları.
- Çoklu sorgu sekmeleri.
- F5 ile sorgu çalıştırma.
- Seçili metin varsa yalnızca seçili sorguyu çalıştırma.
- Seçili metin yoksa editörün tamamını çalıştırma.
- GO batch ayırıcı desteği.
- GO ifadelerini SQL Server'a doğrudan gönderme.
- Birden fazla sonuç kümesini destekleme.
- Sorgu iptal etme.
- Sorgu çalışma süresini gösterme.
- Etkilenen kayıt sayısını gösterme.
- SQL dosyası açma ve kaydetme.
- Ctrl+A, Ctrl+C, Ctrl+V, Ctrl+Z, Ctrl+F ve Ctrl+S desteği.

SQL sorguları asenkron çalıştırılmalı.

DataGridView başlangıçta salt okunur olmalı. Kullanıcı yanlışlıkla veri değiştirememeli.

Büyük sorgu sonuçlarının kontrolsüz biçimde belleğe alınmasını önle. Görüntülenecek maksimum kayıt sayısı ayarlanabilir olsun. Kullanıcıya sonuçların sınırlandırıldığı açıkça bildirilsin.

Kullanıcı tarafından yazılan SQL sorgularını sessizce değiştirme.

## 8. Attach işlemi

MDF, NDF ve LDF dosyalarını destekle.

Attach ekranında:

- Veritabanı adı.
- MDF dosyası seçimi.
- Varsa ek NDF dosyalarının seçimi.
- LDF dosyası seçimi.
- Dosya yolları.
- Oluşturulacak SQL komutunun önizlemesi.

Temel işlem CREATE DATABASE ... FOR ATTACH komutuyla gerçekleştirilmeli.

LDF dosyası bulunmuyorsa FOR ATTACH_REBUILD_LOG seçeneği sunulabilir.

Ancak:

- Bu seçenek otomatik uygulanmamalı.
- Kullanıcı açıkça onay vermeli.
- Log dosyasının yeniden oluşturulmasının her durumda mümkün olmadığı belirtilmeli.
- Bozuk MDF dosyalarının otomatik olarak onarılacağı vaat edilmemeli.
- Orijinal MDF ve LDF dosyalarının yedeklenmesi gerektiği bildirilmeli.
- Yeni SQL Server sürümüne attach edilen veritabanının eski SQL Server sürümüne geri takılamayabileceği belirtilmeli.
- Aynı isimde veritabanı varsa işlem engellenmeli.
- SQL Server servis hesabının dosyalara erişim yetkisi kontrol edilmeli veya erişim hatası açıkça raporlanmalı.
- Attach işlemi mevcut dosyaları izinsiz değiştiren ek kurtarma yöntemleri uygulamamalı.

## 9. Detach işlemi

- Kullanıcı veritabanını seçebilmeli.
- MDF, NDF ve LDF dosya yolları gösterilmeli.
- Aktif bağlantılar hakkında bilgi verilmeli.
- İşlem öncesi kullanıcıdan onay alınmalı.
- Sistem veritabanlarının detach edilmesi engellenmeli.
- Aktif bağlantılar kullanıcı onayı olmadan zorla sonlandırılmamalı.
- Detach sonrasında dosyalar kesinlikle silinmemeli.

## 10. Backup işlemi

- Veritabanı seçimi.
- BAK dosyası hedef yolu.
- Tam veritabanı yedeği.
- COPY_ONLY seçeneği.
- CHECKSUM seçeneği.
- SQL Server sürümü ve edisyonu destekliyorsa sıkıştırma seçeneği.
- İşlem ilerleme yüzdesi.
- İşlem süresi.
- Yedekleme sonucu.
- RESTORE VERIFYONLY ile isteğe bağlı yedek doğrulaması.

Mevcut yedek dosyasının üzerine yazılmadan önce kullanıcıdan açık onay alınmalı.

Varsayılan olarak tarih ve saat içeren benzersiz yedek dosyası adı önerilmeli.

## 11. Restore işlemi

Restore ekranı basit ama güvenli olmalı.

- BAK dosyası seçimi.
- RESTORE HEADERONLY ile yedek içeriğinin okunması.
- Birden fazla backup set varsa seçim yapılabilmesi.
- RESTORE FILELISTONLY ile logical dosya adlarının tespit edilmesi.
- Hedef veritabanı adı.
- MDF, NDF ve LDF hedef yollarının belirlenmesi.
- WITH MOVE desteği.
- İşlem ilerleme yüzdesi.
- İşlem süresi.
- Oluşturulan SQL komutunun önizlemesi.

Güvenlik:

- Varsayılan olarak yeni veritabanına restore et.
- Mevcut veritabanının üzerine restore etmek ayrı bir seçenek olmalı.
- WITH REPLACE otomatik kullanılmamalı.
- Üzerine yazma işlemi için güçlü kullanıcı onayı alınmalı.
- Hedef dosyaların başka bir veritabanına ait olup olmadığı kontrol edilmeli.
- Sistem veritabanlarının üzerine restore işlemi ilk sürümde desteklenmemeli.
- Başarısız restore işlemleri doğru şekilde raporlanmalı.

## 12. Yerel ve uzak sunucu dosya yolları

Bu konu özellikle önemlidir.

SQL Server'ın kullandığı dosya yolları, uygulamanın çalıştığı bilgisayara değil, SQL Server servisinin çalıştığı bilgisayara aittir.

- Yerel sunucularda standart dosya seçme penceresi kullanılabilir.
- Uzak sunucularda sunucu tarafındaki dosya yolları manuel girilebilmeli.
- UNC yolları desteklenmeli.
- SQL Server servis hesabının erişim yetkileri dikkate alınmalı.
- Yerel dosya seçiminin uzak sunucuya otomatik dosya aktarımı anlamına gelmediği açıkça belirtilmeli.
- Kullanıcıya yanıltıcı dosya erişim bilgileri gösterilmemeli.

## 13. Veritabanı sağlık kontrolü

Aşağıdaki özellikleri ekle:

- Veritabanı durumu.
- Compatibility Level.
- Veritabanı boyutu.
- MDF, NDF ve LDF dosya yolları.
- Recovery Model.
- DBCC CHECKDB.
- DBCC CHECKDB WITH PHYSICAL_ONLY.
- Kontrol sonuçlarının detaylı gösterimi.

Kesinlikle otomatik olarak REPAIR_ALLOW_DATA_LOSS çalıştırma.

Veri kaybına neden olabilecek onarım işlemleri ilk sürüm kapsamı dışında tutulmalıdır.

## 14. Güvenlik kuralları

Bu uygulama gerçek müşteri veritabanlarında kullanılacaktır.

Bu nedenle:

- DROP DATABASE, DROP TABLE, TRUNCATE TABLE gibi riskli işlemlerde uyarı göster.
- UPDATE ve DELETE sorgularında WHERE bulunmadığında kullanıcıyı uyar.
- Sorgu uyarıları için yalnızca basit metin aramasına güvenme.
- Riskli sorgu tespitinin kesin bir güvenlik garantisi olmadığını dikkate al.
- Attach, Detach ve Restore işlemlerinde açık kullanıcı onayı al.
- Sistem tarafından oluşturulan SQL komutlarında SQL Injection riskini önle.
- SQL nesne adlarını ve dosya yollarını güvenli biçimde işle.
- SQL Server yetkilerini aşmaya çalışma.
- İşlem devam ederken aynı yönetim işleminin tekrar başlatılmasını engelle.
- Bağlantı bilgilerini ve şifreleri log dosyalarına yazma.
- Uygulama kendiliğinden veri silmemeli.
- Uygulama kendiliğinden veritabanı onarmamalı.
- Üretim veritabanlarında izinsiz test işlemleri gerçekleştirme.

## 15. Log sistemi

Harici log kütüphanesi zorunlu değildir.

Basit bir dosya tabanlı log sistemi oluştur.

Log içeriği:

- Tarih ve saat.
- İşlem türü.
- Sunucu.
- Veritabanı.
- İşlem süresi.
- Başarı veya hata durumu.
- SQL Server hata numarası.
- Orijinal hata açıklaması.

Gizli bilgiler, müşteri kayıtları ve sorgu sonuçları varsayılan olarak loglanmamalı.

Uygulama içerisinden log klasörü açılabilmeli.

## 16. Proje mimarisi

Gereksiz mimari karmaşıklık oluşturma.

Önerilen klasör yapısı:

- Forms
- Services
- Models
- Controls
- Helpers
- Resources
- Tests

Önerilen servisler:

- SqlConnectionService
- SqlServerDiscoveryService
- DatabaseService
- QueryExecutionService
- AttachDetachService
- BackupRestoreService
- DatabaseHealthService
- SettingsService
- LogService

SQL işlemlerini doğrudan Form sınıflarının içerisine yığma.

Servisler bağımsız test edilebilir olmalı.

WinForms Designer uyumluluğunu mümkün olduğunca koru.

## 17. Geliştirme aşamaları

### GÖREV 01 – Temel altyapı

- Geliştirme ortamını kontrol et.
- .NET Framework 4.8 hedefleme paketini kontrol et.
- Mevcut SQL Server instance'larını tespit et.
- Yerel Git deposunu oluştur.
- WinForms projesini oluştur.
- Modern ana ekran tasarımını hazırla.
- SQL Server bağlantı servisini oluştur.
- Windows ve SQL Authentication desteğini tamamla.
- Sunucu bilgilerini göster.
- Veritabanlarını ve tabloları listele.
- Derleme ve bağlantı testlerini gerçekleştir.

### GÖREV 02 – Sorgu editörü

- Sekmeli SQL editörü.
- Sorgu çalıştırma.
- GO desteği.
- DataGridView sonuçları.
- Mesajlar ve hata yönetimi.
- Sorgu iptal etme.
- Klavye kısayolları.

### GÖREV 03 – Attach ve Detach

- MDF, NDF ve LDF yönetimi.
- Dosya yolu kontrolleri.
- Log rebuild seçeneği.
- Güvenlik onayları.
- Test veritabanlarıyla doğrulama.

### GÖREV 04 – Backup ve Restore

- Backup ekranı.
- Restore ekranı.
- Backup set seçimi.
- Logical dosya bilgileri.
- WITH MOVE desteği.
- İlerleme göstergeleri.
- Güvenlik ve regresyon testleri.

### GÖREV 05 – Sağlık kontrolü ve ek özellikler

- DBCC CHECKDB.
- Veritabanı özellikleri.
- CSV dışa aktarma.
- Ayarlar.
- Log yönetimi.
- Arayüz iyileştirmeleri.

### GÖREV 06 – Yayın

- Tüm regresyon testleri.
- Release derlemesi.
- EXE boyut kontrolü.
- Harici bağımlılık kontrolü.
- Windows 11 uyumluluk kontrolü.
- Mevcut SQL Server sürümleriyle uyumluluk testi.
- Kullanım kılavuzu.
- dist klasöründe taşınabilir dağıtım paketi.

## 18. Test politikası

Testler için yalnızca bu projeye ait, özel olarak oluşturulmuş test veritabanlarını kullan.

Test veritabanı adı TpSqlManager_Test_ ön ekiyle başlamalı.

Mevcut müşteri veritabanlarına hiçbir şekilde yazma, silme, attach, detach veya restore işlemi uygulama.

Gerçek SQL Server bağlantısı bulunamazsa bunu açıkça bildir. Simülasyon testlerini gerçek SQL Server entegrasyon testi olarak raporlama.

Her görev sonunda:

- Değiştirilen dosyaları listele.
- Derleme hata ve uyarı sayılarını bildir.
- Gerçekleştirilen testleri listele.
- Başarılı ve başarısız testleri belirt.
- Test edilemeyen özellikleri belirt.
- EXE boyutunu bildir.
- Git commit bilgisini göster.

## 19. Şimdi yapılacak işlem

Bu talimatın tamamını proje gereksinimi olarak PROJECT_SPEC.md dosyasına kaydet.

Geliştirme kurallarını AGENTS.md dosyasına kaydet.

Görevlerin durumunu TASKS.md dosyasında takip et.

Öncelikle geliştirme ortamını incele ve ardından yalnızca GÖREV 01'i gerçekleştir.

Gerekli bileşenler eksikse izinsiz büyük kurulumlar veya sistem değişiklikleri yapma.

GÖREV 01 tamamlandığında uygulamayı derle, mümkünse çalıştır ve sonuçları raporla.

GÖREV 02'ye geçmeden önce benim onayımı bekle.
