# GÖREV 04 sonuç raporu

## Sonuç

GÖREV 04 tamamlandı. Referans commit **f3aa49e** üzerine tam Backup/Restore eklendi; önceki çalışan bağlantı, editör, gezgin ve Attach/Detach özellikleri korundu. GÖREV 05'e başlanmadı.

**Debug ve Release uygulama/test derlemeleri: 0 hata, 0 uyarı. Son tam test turu: 87 başarılı, 0 başarısız grup (8 + 27 + 25 önceki regresyon; 27 yeni grup).** Gruplar birden fazla zorunlu senaryoyu birlikte kontrol eder; tümü gerçek SQL entegrasyonu olarak sunulmaz. Birim ve hata enjeksiyonu ayrımları aşağıdadır.

Release EXE: **277.504 bayt / 271 KiB**, `bin/Release/TpSqlManager.exe`. Ayrı süreçte açıldı, yanıt verdi ve kapatıldı. Mevcut `.exe.config` yanında taşınmalıdır. Yeni NuGet, SMO, SSMS veya editör kütüphanesi yok. .NET Framework referansları mscorlib, System, System.Core, System.Data, System.Drawing, System.Windows.Forms ve System.Runtime.Serialization olarak kaldı. Disk alanı için mevcut Windows kernel32 işlevi yeniden kullanıldı.

## Tamamlanan özellikler

Backup/Restore araç çubuğu düğmeleri etkin; veritabanı sağ tık menüsünde Yedek Al var. Formlar mevcut koyu tasarıma uyar. Yönetim bağlantıları master üzerinden açılır. Bu sürüm, tam dosya sahipliği/oturum ve msdb görünürlüğü için yönetim işlemlerinde sysadmin gerektirir; yetki verilmez veya aşılmaz.

### Backup

- Yalnızca BACKUP DATABASE ile tam yedek. COPY_ONLY/CHECKSUM varsayılan seçili; sıkıştırma sürüm/edisyona göre etkin. Express/Web'de gönderilmez. SQL Server 2008 R2 Standard desteği için sürüm ayrımı vardır; koşullu matriste Enterprise/Developer/Evaluation/Datacenter da değerlendirilir. Standard R2 tasarım kararı [Microsoft'un 2011 SQL Server belgesindeki](https://download.microsoft.com/download/0/3/e/03e118bc-b686-440b-8c54-e46cc7043d53/managing-multi-terabyte-databases-sharepoint-2010.pdf) destek bilgisiyle uyumludur; gerçek R2 testi yapılmadı.
- Sunucu/sürüm/edisyon, veritabanı, ayrılmış dosya boyutu, BAK yolu, dosya seçici, seçenekler, SQL önizlemesi, süre ve mesajlar gösterilir. Varsayılan ad `VeritabaniAdi_yyyyMMdd_HHmmss.bak`; geçersiz dosya karakterleri güvenli ad için dönüştürülür. İlk klasör önerisi veri klasörüdür; kullanıcı başka yedek klasörü seçebilir.
- INIT/FORMAT gönderilmez; NOINIT/NOFORMAT kullanılır. Mevcut BAK'ta varsayılan yazmamak ve yeni ad önermektir. Mevcut medyaya ekleme ayrı checkbox ve ayrıca onay ister; önceki setler silinmez. İstemciden yeni olduğu doğrulanan yol CreateNew ile ayrılır; çakışan mevcut dosya üzerine yazılmaz.
- Güvenilir dosya durumu okunamazsa bilinmiyor gösterilir ve ayrı onay alınır. Uzak xp_fileexist=0 tek başına dosya yokluğu sayılmaz. Başarısızlık/iptalde boş veya kısmi BAK silinmez.
- Her yedek setine benzersiz NAME işareti verilir. Komut sonrası HEADERONLY'de o işaret/DB/tür/pozisyon/bitiş aranır; belirsiz komut sonucunda gerektiğinde bağımsız VERIFYONLY yapılır. Başarısız/okunamayan durum başarıya çevrilmez.
- Backup ve isteğe bağlı VERIFYONLY sonucu ayrı alanlardır. Backup komutu tamamlanıp VERIFYONLY başarısız/belirsiz olursa iki sonuç ayrı gösterilir; yeniden doğrulama sunulur. VERIFYONLY'nin gerçek restore veya veritabanı bütünlük denetimi yerine geçmediği formda ve kılavuzda açıklanır.

### Restore

- BAK seçmek restore başlatmaz. LABELONLY ile medya aile sayısı, HEADERONLY ile tüm backup setleri, seçilen FILE pozisyonuyla FILELISTONLY okunur. HEADERONLY/FILELISTONLY sabit kolon indeksleri yerine adlarla yorumlanır; opsiyonel kolonlar toleranslıdır. [Microsoft HEADERONLY](https://learn.microsoft.com/en-us/sql/t-sql/statements/restore-statements-headeronly-transact-sql?view=sql-server-ver17) ve [LABELONLY](https://learn.microsoft.com/en-us/sql/t-sql/statements/restore-statements-labelonly-transact-sql?view=sql-server-ver15) şemaları esas alındı.
- Kaynak DB/tarih/sürüm/tür/boyut, set seçimi, hedef DB/klasör ve logical/orijinal fiziksel yol/tür/boyut/yeni yol tablosu vardır. Her hedef hücresi ayrı düzenlenir. Kaynak yollar körü körüne kullanılmaz; tüm dosyalar WITH MOVE ile eşleştirilir.
- Varsayılan veri/log klasörleri SERVERPROPERTY'den, yoksa master dosyalarından önerilir. Öneri kaynağı belirtilir; okunamazsa manuel yol gerekir. Yerel hedef klasörleri önceden mevcut ve erişilebilir olmalıdır. Yerelde toplam dosya boyutuna göre boş disk alanı kontrol edilir.
- Sadece hasarlı işareti olmayan tam DB setleri ve mevcut D/L dosyaları desteklenir. Differential/log, çok aileli/striped medya, özel/eksik dosyalar ve kaynak sürüm hedefinden yeniyse işlem engellenir. RESTORE öncesinde set kimliği ve dosya listesi yeniden okunur; eski metadata ile sessiz devam edilmez.
- Tekrar hedef, kaynak BAK'ın kendisi, başka veritabanının fiziksel dosyası veya bağımsız mevcut dosya engellenir. Dosya sahipliği database_id ile karşılaştırılır. Sunucunun gerçek DB adı kullanılır; adların harf farkı nedeniyle başka DB oturumlarının etkilenmemesi için kanonik ad ve oturum kimlikleri dikkate alınır.
- Varsayılan yeni DB restore; REPLACE yoktur. Mevcut DB için üzerine restore checkbox'ı, hedef adının elle birebir yazılması ve veri kaybı onayı gerekir. Önce mevcut DB'nin yedeği önerilir. Sistem DB'leri hedef olamaz.
- **Mevcut hedef yalnızca SIMPLE ise üzerine restore desteklenir.** FULL/BULK_LOGGED hedeflerde tail-log gerekebileceği için işlem durur; bu sürüm tail-log almaz veya gereksinimini atlamaz. Yeni DB'ye restore veya DBA planlaması önerilir. Recovery model otomatik değiştirilmez.
- İlgili uygulama sorgu oturumları ancak ayrı onayla kapatılır. Çalışan sorgu/açık transaction riski belirtilir; kaydedilmemiş metinler sekmede kalır, eski sekme geçersiz olur. Diğer DB oturumları ve veritabanı seçimleri korunur. Dış aktif bağlantılar zorla kapatılmaz.
- SINGLE_USER/ROLLBACK IMMEDIATE veya başka erişim modu değişikliği yoktur. Bu nedenle uygulama kaynaklı geri alınacak mod değişikliği oluşmaz. Gerçek başarısız RESTORE sonrasında modun korunduğu doğrulandı; uygulama başarısız DB'yi/dosyalarını silmez.
- Başarı: ONLINE, işlem öncesi geçmiş kimliğinden yeni ve en son restore kaydı, seçilen set GUID/pozisyonu ve tam dosya eşleşmesiyle doğrulanır. Yanıt kaybında aynı kontroller bağımsız bağlantıyla yapılır. Doğrulanamazsa BELİRSİZ; otomatik tekrar yoktur. Bilinen SQL hatası rastgele eski bir geçmiş kaydından başarı sayılmaz.
- Gezgin yenilenir, hedef seçilir; dosyalar ve Compatibility Level görünür. Compatibility değiştirilmez. CHECKDB sorgusu aç düğmesi yalnızca editöre sorgu koyar; otomatik DBCC çalıştırılmaz.

### İlerleme ve işlem güvenliği

Attach/Detach/Backup/Restore artık aynı süreç genelindeki yönetim kapısını kullanır. İkinci yönetim işi engellenir. Normal sorgu oturumları bağımsızdır; backup onları kapatmaz.

STATS=5 ve SqlConnection.InfoMessage içindeki gerçek SQL 3211 yüzde mesajları kullanılır; dil farkında ilk sayı yalnızca bu mesaj numarasında yorumlanır. Diğer SQL mesajlarından yapay yüzde çıkarılmaz. Bilgi yoksa marquee; süre ayrı zamanlayıcıyla gösterilir. SQL mesajları eksiksiz saklanan sınıra kadar sonuç alanında kalır.

İptal isteği ile gerçek sonuç ayrıdır. Sunucu işlemi bitirmiş olabilir; iptal talebi alınması otomatik İptal edildi veya Başarısız sonucu üretmez. Kayıp yanıt/timeout/cancel sonrasında gerçek durum tekrar okunur, bilinmiyorsa BELİRSİZ ve yeniden sorgula gösterilir. Otomatik komut tekrarı yoktur. Kapanış isteğinde uyarı verilir; sonuç doğrulanana kadar pencere açık kalır. Normal isteğe bağlı VERIFYONLY iptal isteğini alır; belirsiz ilk sonucun uzlaştırması ilk iptal jetonundan bağımsız devam edebilir ve büyük dosyada uzun sürebilir.

Uzak Windows/UNC yolları manuel girilebilir; yerel seçici uzak sunucuya aktarım yapmaz. Uzak disk alanı doğrulanmış sayılmaz. Yeni hedeflerin boş olduğu bağımsız teyit edilerek ayrı onay istenir. **Bu görevde NTFS izni, SQL rolü, servis hesabı veya sistem yapılandırması değiştirilmedi.** Önceki görevde açıkça onaylanan test klasörü izinleri kullanıldı; kaynaklarda otomatik ACL verme kodu yok.

## Ortam, derleme ve test sınıflandırması

Gerçek `.\SQL2019`: SQL Server 2019 Express (64-bit), **15.0.2000.5**; Windows Authentication. .NET Framework 4.8 / AnyCPU ve Visual Studio 18 Community MSBuild. Son tam tur Release uygulamasını referans alan çalıştırıcıyla yapıldı. Debug ve Release derlemeleri de geçti.

27 yeni grubun ilk üçü ağırlıklı birim testidir: SQL üretimi/sıkıştırma matrisi, değişken HEADER şeması ve yüzde/uzak yol mantığı. Diğer gruplar gerçek SQL ve dosya sistemiyle çalışır; kayıp yanıt ve VERIFYONLY hata enjeksiyonlarının sınırı özellikle belirtilmiştir. Önceki 60 grup da aynı çalıştırmada başarılıdır.

| İstek no | Senaryo | Son doğrulama |
|---|---|---|
| 1 | Standart tam backup | Gerçek BACKUP DATABASE ve tamamlanmış set işareti. |
| 2 | COPY_ONLY | HEADERONLY IsCopyOnly doğrulandı. |
| 3 | CHECKSUM | HEADERONLY HasBackupChecksums doğrulandı. |
| 4 | VERIFYONLY | Gerçek yedekte SQL denetimi başarılı. |
| 5 | HEADERONLY | Gerçek pozisyon/DB/tür/tarih/sürüm/set bilgileri okundu. |
| 6 | FILELISTONLY | Dört logical dosya ve boyutları doğrulandı. |
| 7 | Yeni ad | Yeni GUID'li hedefte ONLINE restore. |
| 8 | Farklı klasör WITH MOVE | Tüm hedefler proje içindeki ayrı dizine; sunucu yolları karşılaştırıldı. |
| 9 | Veri eşliği | Probe tablosundaki Türkçe kayıt kaynak/snapshot ile eşleşti. |
| 10 | Çoklu veri | MDF + NDF geri yüklendi. |
| 11 | Çoklu log | İki LDF geri yüklendi. |
| 12 | Çoklu set | Aynı BAK'a onaylı ekleme; FILE 1 ve FILE 2 ayrı DB'lere yüklenip farklı kayıt içerikleri doğrulandı. |
| 13 | İzinsiz BAK değişikliği | İşlem reddedildi, mevcut BAK SHA-256 değeri aynı kaldı. |
| 14 | Olmayan BAK | Gerçek SQL dosya hatası. |
| 15 | Bozuk BAK | Gerçek medya hatası; ayrıca geçerli başlığı korunan veri gövdesi bozulmuş kopyada gerçek RESTORE hatası. |
| 16 | Desteklenmeyen tür | Test düzeneğinde oluşturulan gerçek differential ve log medyaları tanındı ve restore engellendi. Üründe bu yedekleri oluşturma özelliği eklenmedi. |
| 17 | Mevcut DB izinsiz | Komut gönderilmeden reddedildi. |
| 18 | Onaylı mevcut DB | SIMPLE hedefte birebir ad/veri kaybı onayıyla başarılı restore. |
| 19 | Onay iptali | Yanlış/eksik ad ve UI reddi sonrası hedef verisi, transaction ve oturum korundu. |
| 20 | Başka DB fiziksel dosyası | Sahiplik kontrolü engelledi. |
| 21 | Aynı hedef iki kez | Üretilen komut öncesinde reddedildi. |
| 22 | Sistem DB | master hedefi engellendi. |
| 23 | Aktif bağlantı | Dış SQL oturumu zorla kapatılmadan restore reddedildi. |
| 24 | Açık transaction | Dış oturumun @@TRANCOUNT değeri 1 kaldı; test kendi ROLLBACK komutuyla kapattı. |
| 25 | Özel DB adı | Türkçe, ] ve SQL benzeri metin içeren benzersiz gerçek DB adıyla başarılı. |
| 26 | Türkçe/boşluklu yollar | Tek tırnak da içeren BAK ve hedef dizinlerinde başarılı. |
| 27 | Injection | Ad/yol kaçış birimleri ve gerçek özel ad/yol işlemleri. |
| 28 | İlerleme | Gerçek Backup/Restore SQL 3211 mesajları gözlendi; yüzde ayrıştırması ayrıca birim test edildi. |
| 29 | Ortak kilit | Backup aşamasında Attach/Detach çağrısı SQL göndermeden reddedildi. |
| 30 | Belirsiz sonuç | Gerçek SQL komutu bittikten sonra yanıt kaybı enjekte edildi; gerçek set/VERIFYONLY veya ONLINE/msdb/dosyalarla başarı doğrulandı. Komut göndermeden timeout enjeksiyonu BELİRSİZ kaldı. Fiziksel ağ kesilmedi. |
| 31 | Başarısız restore modu | Yalnızca test kopyasının gövdesi bozularak gerçek RESTORE gönderildi ve hata alındı; DB/sunucu erişim modu korundu, uygulama dosya/DB silmedi. |
| 32 | Gezgin | Başarılı restore sonrasında yeni DB seçildi ve liste yenilendi. |
| 33 | Bağımsız oturumlar | Backup sırasında açık transaction/SPID korundu. Üzerine restorede yalnızca ilgili uygulama oturumu onayla kapandı; metni kaldı. Başka DB sorgusu sonraki çalıştırmada da başarılı. |
| 34 | Uzak yol mantığı | UNC/uzak C: ayrımı ve kök dizin normalleştirme birim testleri; gerçek uzak entegrasyon değildir. |
| 35 | Sıkıştırma | Sürüm/edisyon matrisi birimleri ve gerçek Express reddi; olumlu compressed backup entegrasyonu bu ortamda yok. |
| 36 | Önceki regresyon | 60 grubun tamamı başarılı. |

Ek kontroller: striped medya açık reddi, bağımsız mevcut hedef dosyasının hash'inin korunması, FULL hedefte tail-log atlamasının engellenmesi, gerçek backup iptal talebi sonrası dosyanın korunması, Backup başarılı/VERIFYONLY başarısız sonuçlarının ayrı tutulması (VERIFYONLY hata enjeksiyonu), kaynak BAK'ın restore hedefi olmasının engellenmesi, metadata okurken otomatik restore yapılmaması ve isteğe bağlı CHECKDB'nin yalnızca editöre aktarılması.

UI testinde yönetim işinin komut çalıştırma öncesi test kancasında bekletildiği sırada kapanış isteği reddedildi; form açık ve işlem kilidi tutulur kaldı. Ardından gerçek backup tamamlandı. Native onay ve ad yazma akışlarında insan tuş/fare hareketi yerine aynı karar yollarını kullanan callback'ler kullanıldı; bu, fiziksel kullanıcı testi olarak sunulmaz.

## Görsel kontrol ve çıktılar

Gerçek bağlantıyla Backup seçenek/sonuç, Restore eşleştirme/SQL/sonuç formları açıldı ve DrawToBitmap ile incelendi. Boyut alanının yüklenmesi, ilk sonuç satırında Backup/VERIFYONLY ve ONLINE/Compatibility özetleri, dosya eşleştirme düzenlenebilirliği kontrol edildi. Varsayılan yönetim formu 1076x719'dur; 1366x768 alanına sığar. Ana ekran 1366x768 ve 1920x1080 boyutlarında yeniden doğrulandı.

- `TestResults/task04-debug-build.log`, `TestResults/task04-release-build.log`
- `TestResults/task04-tests-final.txt`
- `TestResults/task04-backup-options.png`, `task04-backup-result.png`
- `TestResults/task04-restore-mappings.png`, `task04-restore-preview.png`, `task04-restore-result.png`
- `TestResults/task04-main-1366x768.png`, `task04-main-1920x1080.png`

## Temizlik ve veri güvenliği

Yalnızca bu çalıştırmanın oluşturduğu `TpSqlManager_Test_` adları ve `TestResults/SqlAccess03/task04-<GUID>` dosyaları kullanıldı. Özel karakterli adlara da GUID eklendi; sabit test adlarının başka koşumla çakışması önlendi. Test temizliği yalnızca sahipliği kayıtlı adlara ve ilgili GUID kökü içinde olduğu kontrol edilen dosyalara uygulandı.

Son kontrolde kalan test DB: **0**. TestResults altında kalan MDF/NDF/LDF/BAK veya test-saved dosyası: **0**. Son yeni test turunda dosya sistemi üzerinden 16 kayıtlı dosya temizlendi; bağlı veritabanı dosyalarını test DROP komutları önceden kaldırdı. Önceki Attach/Detach regresyonunun kendi kayıtlı dosyaları da temizlendi.

Görseller, sonuçlar, test ayar JSON'u ve owned-files/owned-databases sahiplik kayıtları denetim için tutulur; Git dışındadır. SQL Server'ın otomatik msdb backup/restore geçmişi silinmedi. Ürün hizmetleri başarısız DB veya dosyaları otomatik silmez; test temizliği ürün davranışı değildir. Müşteri veritabanlarına ve mevcut müşteri BAK dosyalarına yazılmadı/restore yapılmadı.

## Sınırlar ve doğrulanamayanlar

- **SQL Server 2008 R2 üzerinde gerçek test yoktur; uyumluluğu doğrulanmış olarak raporlanmaz.** Eski sürüm için uygun temel komutlar ve değişken kolon şeması yaklaşımı kullanıldı. Gerçek entegrasyon yalnızca SQL Server 2019 Express'tir.
- Yeni SQL sürümünden eskiye restore engeli birim test edildi; gerçek farklı sürüm sunucuları/BAK'ları yoktu. Enterprise/Standard/Developer üzerinde gerçek compressed backup oluşturma/restore testi yapılmadı.
- Gerçek uzak sunucu, UNC paylaşımı, Windows/SQL Authentication yetki farklılıkları, TLS sertifikası, fiziksel ağ kopması ve gerçek yönetim komutu timeout'u test edilmedi. Kayıp yanıt ve ayrı VERIFYONLY hatası testleri açıkça hata enjeksiyonudur.
- FULL/BULK_LOGGED mevcut hedefin üzerine restore desteklenmez; tail-log gereksinimi otomatik atlanmaz. Differential/log restore ve çok aileli medya kapsam dışıdır. Bunlar test fixture'ında yalnızca tanıma/ret için üretildi.
- Windows yolları ve normal D/L dosyaları desteklenir. FILESTREAM/özel dosya türleri, Linux sunucu yolları, farklı junction/hardlink adlarının aynı fiziksel dosyaya işaret etmesi ayrıca çözülmez. Başka DBA'nın eşzamanlı dış değişiklikleri uygulama kilidiyle engellenemez; komut öncesi ve sonrası kontrol yapılır.
- Gerçek disk doldurma, çok büyük dosya/medya, farklı kotaya sahip hesaplar, yoğun üretim yükü, farklı collations, Windows 10, yüksek DPI ve fiziksel çoklu monitör geçişi test edilmedi. Ekran görselleri mevcut Windows ortamında 100% ölçeklemeyle alındı.
- Yeni klasör önerileri bulunamazsa manuel yol gerekir; yerel hedef klasörleri önceden oluşturulmalıdır. Uzak disk alanı doğrulanmış sayılmaz; uzak hedef dosyalarının boşluğu bağımsız kullanıcı onayı gerektirir. xp_fileexist kullanılamazsa güvenilir yokluk varsayılmaz.
- VERIFYONLY gerçek restore/bütünlük testi yerine geçmez. Belirsiz komut sonucunun bağımsız doğrulaması büyük medyada uzun sürebilir; iptal talebi önceden bitmiş işlemi geri almaz. Başarı, durum/geçmiş/dosya kontrolünü ifade eder; tüm üretim kayıtlarının uygulama tarafından tek tek karşılaştırılması değildir.
- Sağlık kontrolü, CSV, Ayarlar ve log yönetimi gibi GÖREV 05 işleri yapılmadı. CHECKDB düğmesi yalnızca bu görevin istediği isteğe bağlı sorgu önerisidir.

## Oluşturulan ve değiştirilen dosyalar

Yeni:

- `Models/BackupRestoreModels.cs`, `Helpers/BackupSql.cs`
- `Services/ManagementOperationGate.cs`, `Services/BackupRestoreService.cs`, `Services/BackupRestoreService.Metadata.cs`
- `Forms/BackupForm.cs`, `Forms/RestoreForm.cs`
- `Tests/BackupRestoreTests.cs`, `REPORT_TASK04.md`

Güncellenen:

- `AGENTS.md`, `TASKS.md`, `README.md`, `TpSqlManager.csproj`
- `Models/ManagementModels.cs`, `Helpers/ServerFilePaths.cs`
- `Services/AttachDetachService.cs`, `Services/FileCopyService.cs`
- `Forms/MainForm.cs`, `Forms/MainForm.Designer.cs`, `Forms/MainForm.Explorer.cs`, `Forms/MainForm.Management.cs`, `Forms/ManagementFormBase.cs`
- `Tests/TestRunner.cs`, `Tests/TpSqlManager.Tests.csproj`, `Tests/ManagementTests.cs`

Yerel commit başlığı: `Complete task 04: full backup and safe database restore`. Kesin hash teslim mesajında ve Git geçmişindedir. Uzak depo oluşturulmadı. GÖREV 05 kullanıcı onayını bekliyor.
