# GÖREV 05 — Veritabanı sağlık kontrolü, ek özellikler ve arayüz

Tarih: 2 Aralık 2026. Referans commit: `02cea0b`. GÖREV 06'ya başlanmadı; kullanıcı onayı bekleniyor.

## Tamamlanan davranışlar

- Gezgin sağ tık menüsünde salt okunur **Özellikler**. Sunucu/sürüm/edisyon, oluşturulma tarihi, durum, Compatibility Level, Recovery Model, Collation, sahip, Read Only ve erişim modu; ayrılmış veri/log/toplam dosya boyutu ve msdb'deki son tam/differential/log yedek tarihleri gösterilir. Dosyalar ayrı tabloda logical name, tür, fiziksel yol, boyut, maksimum ve büyüme ayarıyla listelenir. Alınamayan bilgi ve bulunamayan geçmiş sıfır olarak sunulmaz. AUTO_CLOSE nedeniyle master'da NULL görünen Collation, erişilebilen veritabanında salt okunur metadata oturumuyla tekrar okunur.
- Araç çubuğu ve gezgin menüsünde **Veritabanı Bütünlük Kontrolü**. Hızlı PHYSICAL_ONLY veya tam CHECKDB; güvenli alıntılanan ad, NO_INFOMSGS ve ALL_ERRORMSGS. SQL önizlemesi, asenkron çalışma, belirsiz ilerleme, geçen süre, iptal, SQL mesajları ve metin kopyalama/kaydetme vardır. CHECKDB zaman aşımı sınırsızdır; kullanıcı iptal edebilir.
- Altı ayrı sağlık sonucu: hata tespit edilmedi, bütünlük hatası tespit edildi, tamamlanamadı, yetki yetersiz, iptal, belirsiz. Tanınan bütünlük hata numaraları ve dar kapsamlı DBCC özetleri değerlendirilir. Tanınmayan çıktı, beklenmeyen sonuç satırları, taşıma hatası veya tamamlanmamış komut temiz sonuç sayılmaz. İptal sırasında zaten alınmış bütünlük hataları kaybolmaz. Tanınmayan/yeni/yerelleştirilmiş çıktılar temkinli biçimde belirsiz veya tamamlanamadı kalabilir; özgün mesajlar ekranda korunur.
- Sağlık sonucu, yalnızca seçilen kontrolün kapsamını ifade eder. PHYSICAL_ONLY tüm mantıksal kontrolleri içermez. REPAIR seçenekleri, EMERGENCY, SUSPECT değiştirme, SINGLE_USER, otomatik onarım veya MDF/LDF silme eklenmedi. Mevcut restore kapsamı FULL/BULK_LOGGED hedeflere genişletilmedi.
- Sorgu sonuçlarında **CSV olarak kaydet**. Görüntülenen sonuç kümelerinden biri seçilir; SQL yeniden çalıştırılmaz. Başlık, virgül/noktalı virgül, UTF-8 BOM ve NULL gösterimi seçenekleri; varsayılan `;` ve `\N`. Tarihler ISO, sayılar tr-TR; tırnak, ayırıcı, CR/LF ve Türkçe karakterler korunur. Tüm alanlar CSV kurallarına göre tırnaklanır. Varsayılan Excel güvenli seçeneği formül gibi yorumlanabilecek metinlere tek tırnak ekler; veriyi değiştirdiği açıkça belirtilir. Sayısal negatifler değiştirilmez. Üzerine yazma ayrı onay ister; onaysız servis CreateNew kullanır. İptal/hata sonrası kısmi dosyanın kalabileceği açıklanır.
- Bağımlılıksız **LogService**: asenkron sıralı günlük dosyalar; başlangıç/kapanış, bağlantı ve hatalar, sorgu süresi/sonucu, Attach/Detach, Backup/Restore, VERIFYONLY, sağlık kontrolü ve uygulama hataları. Zaman, tür, sunucu/veritabanı, süre, sonuç, SQL numarası ve sabit güvenli açıklama kaydedilir. SQL metni, sonuç hücreleri, bağlantı dizeleri, parolalar, kullanıcı bilgileri veya özgün SQL hata açıklamaları log API'sine aktarılmaz. Şüpheli kimlik alanları gizlenir. Yazma hatası işlemi durdurmaz. Varsayılan 30 gün; yalnızca servis isim düzenine uyan eski günlükler temizlenir. Görüntüleyici ve klasör açma düğmesi vardır; her yönetim penceresinin Loglar düğmesi işlem sürerken erişilebilir.
- **Ayarlar**: mevcut servers.json şemasıyla geriye uyumlu genişleme. Bağlantı/sorgu süreleri, satır sınırı, editör boyutu, CSV ayırıcı, sunucudaki backup/attach klasörleri, log süresi, sunucu geçmişi, pencere koordinat/boyutları ve panel boyutları. Bozuk/eksik/geçersiz ayarlar güvenli varsayılanlarla açılır. Varsayılanlara dön taslağı Kaydet ile uygulanır. Pencere/paneller kapanışta saklanır; konum mevcut çalışma alanlarına sığdırılır. Ayar uygulamak açık sekmeleri veya kaydedilmemiş sorgu metinlerini kapatmaz.
- Gerçek kullanıcı ayarları `%LOCALAPPDATA%\TeknoPass\TpSqlManager\servers.json`, günlükler aynı kökün `Logs` altındadır. EXE dizinine yazılacağı varsayılmaz. Testler enjekte edilen proje içi yolları kullanır. Windows ACL değiştiren uygulama kodu yoktur.

## Derleme ve test sonuçları

Debug ve Release uygulama/test derlemeleri: **0 hata, 0 uyarı**. Son tam koşum: **117 başarılı, 0 başarısız**.

| Grup | Başarılı | Başarısız |
|---|---:|---:|
| GÖREV 01 regresyonu | 8 | 0 |
| GÖREV 02 regresyonu | 27 | 0 |
| GÖREV 03 regresyonu | 25 | 0 |
| GÖREV 04 regresyonu | 27 | 0 |
| GÖREV 05 yeni kontrolleri | 30 | 0 |
| Toplam | 117 | 0 |

Gerçek ortam: `.\SQL2019`, SQL Server 2019 Express 64 bit, `15.0.2000.5`, Windows Authentication. SQL yazmaları yalnızca çalıştırıcının oluşturduğu `TpSqlManager_Test_` veritabanlarında yapıldı.

| İstenen senaryolar | Doğrulama ve kapsam |
|---|---|
| 1–3: özellikler, MDF/NDF/LDF, Recovery/Compatibility | Gerçek SQL metadata, dosya yolları/boyutları ve bağımsız değer karşılaştırması; Compatibility 100, SIMPLE/FULL ve Collation |
| 4: yedek geçmişi | Test DB'de gerçek tam/differential/log yedekleri; üç tarihin okunması |
| 5–6: tam CHECKDB ve PHYSICAL_ONLY | Sağlıklı test DB'de iki gerçek DBCC; tamamlandı ve hata tespit edilmedi |
| 7–8: olmayan DB ve hata yönetimi | Gerçek olmayan test adı; yalnız test DB'de WITHOUT LOGIN kullanıcısıyla gerçek EXECUTE AS / 7983 yetki reddi |
| 9: iptal | Gerçek SQL bağlantısında SqlCommand.Cancel; deterministik WAITFOR gecikme adaptörü. DBCC taramasının ortasında iptal ile eş tutulmaz |
| 10: bütünlük hatası sınıflandırma | Güvenli sentetik hata numaraları/özetler, altı durum, hata+iptal, bilinmeyen mesaj/satır. Dosya bozma yok |
| 11–16: CSV | Türkçe/BOM/tarih/ondalık, NULL/boş, tırnak/CRLF/ayırıcı, formül koruması, ikinci küme/başlıksız çıktı, onaysız overwrite reddi ve açık izin; ayrıca ön iptal |
| 17–20: log | Günlük dosya/süre/SQL numarası, sır filtreleme, klasör yerine dosya ile yazma erişim hatası, 30 günlük sınır ve yabancı dosya koruması |
| 21–24: ayarlar/konum | Tüm alanların yeniden yüklenmesi, eski JSON, bozuk/eksik/geçersiz JSON, sıfırlama, ekran dışı/negatif monitör koordinatları ve panel sınırları |
| 25: yönetim sırasında arayüz | Gerçek Backup komutu test adaptöründe bekletildi; Loglar düğmesiyle ayrı kullanılabilir görüntüleyici açıldı; işlem tamamlandı. Sekmeler ve kirli sorgu metni korundu |
| 26: önceki 87 test | Tamamı yeniden geçti; bağımsız oturumlar, iptal, GO, dosya kopyaları, rebuild, backup/restore onayları ve belirsiz sonuçlar dahil |

Beklenmeyen uygulama hatası ve kayıp sonuç sınıflandırmasının ek kontrolü hata enjeksiyonudur; gerçek bağlantı koparma veya bozulma deneyi değildir. Test kodu adaptörleri üretim ekranından seçilemez.

Tekrar çalıştırma:

```powershell
& 'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe' Tests\TpSqlManager.Tests.csproj /t:Rebuild /p:Configuration=Debug
& 'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe' Tests\TpSqlManager.Tests.csproj /t:Rebuild /p:Configuration=Release
& '.\Tests\bin\TpSqlManager.Tests.exe' '.\SQL2019'
# Yalnız yeni testler:
& '.\Tests\bin\TpSqlManager.Tests.exe' '.\SQL2019' --task05-only
```

Kanıtlar: `TestResults/task05-debug-build.log`, `task05-release-build.log`, `task05-tests-final.txt`, `task05-checkdb-full.txt`. TestResults önceki görevlerdeki gibi Git dışında tutulur.

## Görsel kontrol ve sınırlar

Ana ekran, Attach, Detach, Backup, Restore ve yeni Özellikler, Sağlık, CSV, Ayarlar, Loglar formları görsel olarak incelendi. Küçük ekrana sığan 1200×700 ve büyük ekrana sığan 1850×1000 yeni form görüntüleri; ana ekranın 1366×768/1920×1080 regresyon görüntüleri korundu. Tablolarda uzun yollar için yatay kaydırma ve kopyalama; ileti/SQL alanlarında kaydırma; araç çubuklarında taşma kaydırması; asgari form boyutları ve standart Tab/Escape davranışı vardır. Sorgu kısayolları korunur.

Yeni görüntüler `TestResults/task05-{properties,files,health-options,health-result,csv,settings,logs,logs-during-backup,main}-{1200,1850}.png` ve `task05-csv-simulated125.png`. Önceki yönetim formlarının son regresyonda yeniden üretilen görüntüleri `task03-*.png` ve `task04-*.png` dosyalarıdır. Sağlık çıktısının yerel kontrol/sekme oluşturma sırası ayrıca doğrulandı; test görünürlük, handle, boyut ve dolu metni kontrol eder.

Fiziksel çoklu monitör ve işletim sisteminde gerçek DPI değişimi yapılamadı. Çoklu monitör geometrisi birim testi, %125 ölçek ise `Control.Scale` simülasyonudur. SQL Server 2008 R2/2012/2014/2016/2017/2022, uzak sunucu/UNC erişimi, gerçek SQL Authentication, farklı edisyonlar ve büyük üretim veritabanında uzun DBCC taraması bu ortamda yeniden entegrasyon testi görmedi. Sorgular eski sürümlere uygun metadata kullanır; SQL Server 2019'da Compatibility 100 testi, gerçek SQL Server 2008 R2 testi yerine geçmez.

DBCC hata sınıflandırması için gerçek veritabanı dosyaları bozulmadı. Büyük bir DBCC taramasının ortasında iptal ayrıca test edilmedi; gecikme adaptörüyle gerçek SQL iptali ve iptal sonucunun temkinli sınıflandırması doğrulandı. Beklenmeyen/bilinmeyen DBCC çıktısı otomatik sağlıklı kabul edilmez.

## Boyut, dağıtım ve temizlik

- Release `bin/Release/TpSqlManager.exe`: **336.896 bayt (329 KiB)**. Önceki görev 277.504 bayttı; artış 59.392 bayt (58 KiB).
- AnyCPU, .NET Framework 4.8 ve System.Data.SqlClient. Yeni NuGet, SMO, SSMS, Office, XLSX veya başka harici DLL yok. Gerçek assembly referansları: mscorlib, System, System.Core, System.Data, System.Drawing, System.Windows.Forms, System.Runtime.Serialization.
- Dağıtımda EXE ile 330 baytlık `TpSqlManager.exe.config` birlikte tutulmalı; config çalışma zamanı/DPI ayarlarını içerir. .NET Framework 4.8 gereklidir.
- Release ayrı gizli süreçte açıldı; pencere oluşumu ve yanıt kontrol edildi, kendi sürecine normal kapatma mesajı gönderildi; çıkış 0. İlk gizli süreç denemelerinde pencere oluşmadan CloseMainWindow denendiğinden test düzeneği düzeltilmiştir.
- Son SQL metadata kontrolünde kalan `TpSqlManager_Test_` DB sayısı **0**. TestResults altında kalan MDF/NDF/LDF/BAK sayısı **0**. Yeni CSV/log/ayar geçici dosyaları yalnızca bu çalıştırmanın yeni test kökünde temizlendi. Sonuç/görsel/sahiplik kanıtları tutuldu; SQL Server'ın otomatik msdb geçmişi silinmedi.
- Test dosyaları mevcut onaylı `TestResults/SqlAccess03` altında yeni GUID köklerinde oluşturuldu. Bu görevde ACL, SQL hizmeti veya sistem kurulumu değiştirilmedi; müşteri veritabanlarında test yazması yapılmadı.

## Dosyalar

Yeni: `Models/AppSettings.cs`, `Models/HealthModels.cs`, `Helpers/WindowPlacement.cs`, `Services/CsvExportService.cs`, `Services/LogService.cs`, `Services/DatabasePropertiesService.cs`, `Services/DatabaseHealthService.cs`, `Forms/HealthForms.cs`, `Forms/UtilityForms.cs`, `Forms/MainForm.Extras.cs`, `Tests/HealthExtrasTests.cs`, `REPORT_TASK05.md`.

Değişen: `AGENTS.md`, `TASKS.md`, `TpSqlManager.csproj`, `Program.cs`, `Services/SettingsService.cs`, `Services/AttachDetachService.cs`, `Services/BackupRestoreService.cs`, `Models/ManagementModels.cs`, `Forms/MainForm.cs`, `Forms/MainForm.Designer.cs`, `Forms/MainForm.Explorer.cs`, `Forms/MainForm.Management.cs`, `Forms/MainForm.Queries.cs`, `Forms/ManagementFormBase.cs`, `Forms/AttachForm.cs`, `Forms/DetachForm.cs`, `Forms/BackupForm.cs`, `Forms/RestoreForm.cs`, `Tests/TestRunner.cs`, `Tests/TpSqlManager.Tests.csproj`.

Yerel commit bu raporla birlikte oluşturulur; hash teslim mesajında bildirilir. Uzak depo veya yayın yapılmadı.
