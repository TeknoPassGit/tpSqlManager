# GÖREV 02 sonuç raporu

## Sonuç

GÖREV 02 tamamlandı. Mevcut bağlantı servisleri, koyu ana ekran ve veritabanı gezgini korundu; sorgu editörü ve sonuç alanı mevcut panellere eklendi. GÖREV 03'e başlanmadı; kullanıcı onayı bekleniyor.

**Debug ve Release: 0 hata, 0 uyarı. Son tam regresyon: 35 başarılı, 0 başarısız test grubu (GÖREV 01: 8; GÖREV 02: 27).**

## Uygulanan davranışlar

- Consolas kullanan, satır numaralı ve SQL renklendirmeli çoklu sorgu sekmeleri. Başlıklarda sorgu/dosya adı, veritabanı, değişiklik ve bağlantı durumu gösterilir. Veritabanı seçimi her sekmede bağımsızdır.
- Ctrl+N/W/O/S, F5, Ctrl+F, Ctrl+A/C/V/Z ve Ctrl+Y; sekme sağ tık menüsünde aç/kaydet/farklı kaydet/kapat. Dosya değişiklikleri kapatılırken sorulur. Dosya seçiciler standart WinForms bileşenleridir.
- Seçim varsa yalnızca seçimin, yoksa tüm metnin çalıştırılması. Her sekmede ayrı ve kalıcı SqlConnection; aynı sekmede geçici tablolar, oturum ayarları ve transaction'lar korunur. Sorgu hizmeti kullanıcı SQL'ine COMMIT/ROLLBACK eklemez.
- Asenkron çalışma, sorgu zaman aşımı (varsayılan 30 sn, 0 sınırsız), iptal ve aynı sekmede ikinci çalıştırmanın engellenmesi. Diğer sekmeler çalışmaya devam edebilir. Kopan fiziksel SQL oturumu otomatik yeniden kurulmaz.
- Bağlantı kesildiğinde tüm sorgu oturumları geçersiz kılınır. Tekrar bağlanıldığında eski sekmeler, sunucu adresi aynı olsa da, yeni bağlantıda çalıştırılamaz.
- Sözcük çözümleyiciyle GO ayırma: metin değerleri, kaçışlı tırnaklar/köşeli parantezler, satır yorumları ve iç içe blok yorumları dikkate alınır. GO dışındaki batch metni değiştirilmez. GO satır numaraları hata raporlamasında hesaba katılır.
- Sanal modda salt okunur DataGridView; çoklu sonuç kümeleri, belirgin başlıklar, satır numaraları, alternatif renkler, NULL/boş metin ayrımı, Türkçe değerler, tarih/ondalık biçimi, kolon boyutlandırma ve hücre/satır kopyalama.
- Başlangıç/bitiş zamanı, toplam süre, tamamlanan batch sayısı, etkilenen/görüntülenen/okunan kayıt sayısı, PRINT ve SQL bilgi/uyarıları, hata numarası, satırı ve orijinal mesaj. Hata/iptal başarı olarak gösterilmez; kısmi uygulama olasılığı açıkça belirtilir. Mesajlar sorgu tamamlanınca gösterilir.
- Gezgin altında kolon/veri tipi/NULL/PK/IDENTITY bilgileri, Views ve Stored Procedures. Alt nesneler açıldığında yüklenir. Tablo menüsünde ilk 100/1000, COUNT_BIG, yapı, SELECT/INSERT/UPDATE/DELETE ve ad kopyalama. Yazma şablonları otomatik çalışmaz; UPDATE/DELETE şablonları `WHERE 1 = 0` ile başlar.
- WHERE içermeyen UPDATE/DELETE ve DROP/TRUNCATE için açık onay; yorum ve literal içindeki sözcükler dikkate alınmaz. EXEC/dinamik SQL için de uyarı verilir. Çalışan sorgu, açık veya durumu bilinmeyen transaction ile kapatmada uyarı vardır. Kullanıcı onayıyla fiziksel oturum kapanınca SQL Server'ın açık transaction'ları geri alabileceği açıklanır.

## Görüntüleme ve dosya sınırları

Varsayılan 10.000 satır sınırı 1–100.000 arasında ayarlanabilir ve bir çalıştırmadaki toplam görüntülenen satırlara uygulanır. SQL'e TOP veya SET ROWCOUNT eklenmez. Sınır sonrasındaki satırlar tüketilir, sonraki sonuç kümeleri ve batch'ler çalıştırılır. Sonuç kümesinin görüntüleme bütçesi kalmadıysa boş şeması gösterilebilir.

Bir çalıştırmada saklanan veri için yaklaşık 64 MiB bütçe, 100 sonuç kümesi ve sonuç başına 512 sütun sınırı vardır. Hücreler en fazla 32.768 karakter veya 16.384 ikili bayt olarak saklanır; kesilen değerler `… [kesildi]` ile işaretlenir. Sınır Sonuçlar başlığında, durum çubuğunda ve Mesajlar'da bildirilir. Bu değer tüm süreç belleği için mutlak garanti değildir; kontrol/veri tablosu ve geçici nesne ek yükleri bulunur. En fazla 16 sekme ve mesajlarda yaklaşık 256 Ki karakter bütçesi uygulanır.

Dosyalar en fazla 8 MiB olarak okunur. UTF-8 ve BOM'lu UTF-16 desteklenir; UTF-8 BOM ile kaydedilir. ANSI kod sayfası otomatik tahmini yapılmaz. 256 Ki karakter üzerindeki editör metninde maliyet nedeniyle renklendirme uygulanmaz. Dosya açmak/yeni sorgu oluşturmak için sunucu bağlantısı gerekir.

`GO 2` gibi tekrar sayıları ve GO ayırıcı satırını kesen çok satırlı yorumlar açık hata ile reddedilir; sessiz tekrar veya metin düzeltme yapılmaz.

## Gerçek entegrasyon ortamı ve çıktılar

- Gerçek sunucu: `.\SQL2019`, SQL Server 2019 Express (64-bit), 15.0.2000.5; Windows Authentication.
- .NET Framework 4.8 / AnyCPU, Visual Studio 18 Community MSBuild; Windows yapı 26300 / 26H2.
- Son regresyon Release uygulamasını referans alan test çalıştırıcısıyla yapıldı. Bağlı MainForm açıldı; seçim, sonuçlar, onay akışları, kapatma ve tekrar bağlantı uygulamanın gerçek yöntemleriyle test edildi. Kısayol yönlendirmesi doğrudan formun komut işleyicisiyle doğrulandı.
- 1366x768 ve 1920x1080 pencere boyutlarında gerçek sonuçlarla görseller üretildi ve incelendi. SQL editörü, satır numaraları, Türkçe/NULL/tarih/ondalık hücreler görünür. Gereksiz araç çubuğu kaydırması kaldırıldı, tarih sütunu genişletildi.
- Release EXE ayrıca ayrı süreçte açıldı: çalışıyor ve yanıt veriyor; kontrol sonunda kapatıldı.
- Yalnızca testlerin oluşturduğu benzersiz `TpSqlManager_Test_` veritabanlarında DML/DDL/DBCC çalıştırıldı. Müşteri veritabanlarına yazma/silme/attach/detach/restore yapılmadı. Metadata listelemesi sunucunun erişilebilir veritabanı adlarını okuyabilir.
- Her test veritabanı finally içinde temizlendi. Son salt okunur metadata kontrolünde kalan `TpSqlManager_Test_` veritabanı: **0**.

Çıktılar (Git dışında):

- `TestResults/debug-build.log`, `TestResults/release-build.log`
- `TestResults/task02-final-tests.txt`
- `TestResults/task02-1366x768.png`, `TestResults/task02-1920x1080.png`
- SQL dosyası ve UI geçmişi testleri için aynı klasörde `task02.sql`, `task02-ui.sql`, `task02-ui-servers.json`.

## Zorunlu 26 senaryonun karşılığı

| No | Senaryo | Son doğrulama |
|---|---|---|
| 1 | Normal SELECT | Gerçek SQL, değer 42 doğrulandı. |
| 2 | Seçili sorgu | Editör seçim metni/ofseti ve gerçek bağlı arayüzde tek sonuç doğrulandı. |
| 3 | INSERT/UPDATE/DELETE | Yalnızca test tablosunda üç işlem başarılı. |
| 4 | Etkilenen sayı | Üç DML için toplam 3. |
| 5 | Çoklu sonuç | İki sonuç; yinelenen/adsız kolon başlıkları da doğrulandı. |
| 6 | GO batch | İki batch aynı oturumda çalıştı. |
| 7 | Metin/yorum GO | Çevrimdışı lexer ve gerçek SQL testleri; kaçışlar ve iç içe yorumlar dahil. |
| 8 | PRINT | Türkçe PRINT ve severity 10 RAISERROR bilgi mesajı alındı. |
| 9 | Hatalı SQL | Hata 156, editör satırı 3, başarısız durum. |
| 10 | Olmayan tablo | Hata 208, başarısız durum. |
| 11 | İptal | WAITFOR iptal edildi; tamamlanmış önceki ifadenin etkisinin korunduğu da doğrulandı. |
| 12 | Aynı sekmede ikinci sorgu | Servis ve form seviyesinde reddedildi. |
| 13 | Bağımsız sekmeler | Ayrı SQL oturumları; uzun sorgu sürerken diğer oturum yanıt verdi; UI veritabanı seçimleri bağımsız. |
| 14 | NULL | DBNull ve boş metin ayrımı; UI NULL biçimi ve kopyalama içeriği doğrulandı. |
| 15 | Türkçe | İıŞşĞğÜüÖöÇç değerleri SQL, editör, grid ve dosyada korundu. |
| 16 | Özel isimler | Köşeli parantez/tek tırnak içeren tablo/kolon ve schema alıntılama doğrulandı. |
| 17 | Büyük sonuç/sınır | 12.000 satırlı sonuçta 10.000 gösterim; tüm sonuçlar tüketildi. |
| 18 | SQL dosyası | UTF-8/UTF-16 okuma, UTF-8 yazma; UI açma/kaydetme, kirli durum ve kapatma iptali. |
| 19 | WHERE uyarısı | Yorum/literal ve alt sorgu WHERE ayrımı; UI onayı reddedilince SQL çalışmadı. |
| 20 | DROP/TRUNCATE | Lexer ve gerçek UI onay istekleri; ret sonrası test tablosu korundu. |
| 21 | Geçici tablo | GO ve sonraki ayrı çalıştırmalar boyunca korundu; diğer oturumda bulunamadı. |
| 22 | Açık transaction ile kapatma | Ret sekmeyi korudu; onayla kapatmada sunucunun uncommitted INSERT'i geri aldığı doğrulandı. Uygulama COMMIT/ROLLBACK eklemedi. |
| 23 | Kes/yeniden bağlan | Gerçek yeniden bağlantı sonrası eski sekmenin çalışması engellendi. |
| 24 | Sonraki batch hatası | İlk batch etkisi/sonucu korundu, sonraki hata başarısız ve kısmi uygulama mesajıyla raporlandı. |
| 25 | Sınırdan sonraki batch | Limit sonrası geçici tablo/INSERT uygulandı; sonraki sorguyla değeri okundu. |
| 26 | GÖREV 01 regresyonu | Önceki 8 test grubu başarılı. |

Ek doğrulamalar: gerçek sorgu zaman aşımı, CREATE/ALTER/EXEC/DBCC ve test geçici tablosunda DROP, 100 sonuç kümesi sınırı, kesilmiş büyük metin/ikili hücre, yaklaşık 64 MiB veri bütçesinden sonraki batch, PK/kolon/views/procedures, otomatik çalışmayan yazma şablonları, tüm salt okunur tablo menüleri, Ctrl+N/W/S ve F5 komut yönlendirmesi, undo/redo ve seçim korunması.

## Sınırlar ve test edilemeyenler

- Gerçek SQL Server 2008 R2/2012/2014/2016/2017/2022+ üzerinde test yapılmadı. Kod eski sys katalogları, SERVERPROPERTY, SqlClient ve 2008 R2'de bulunan temel T-SQL ile sınırlıdır; gerçek **2008 R2 uyumluluğu doğrulandı olarak raporlanmaz**.
- Gerçek SQL Authentication başarılı girişi için hesap verilmedi; bağlantı dizesi regresyonu yapıldı. Uzak sunucu, farklı fiziksel sunucuya geçiş, ağ kopması ve gerçek TLS sertifikaları ayrıca doğrulanmadı. Eski sekme koruması aynı gerçek sunucuya yeniden bağlanarak test edildi.
- Windows 10, fiziksel çoklu monitör geçişi ve farklı DPI değerleri doğrulanmadı. Görseller mevcut Windows ortamında 100% ölçeklemede DrawToBitmap ile alındı.
- Native dosya seçici ve arama penceresinde insanla tuş/fare akışı test edilmedi; dosya hizmeti, UI dosya açma/kaydetme yolu ve komut yönlendirmeleri test edildi.
- Tüm SQL veri tipleri, CLR/UDT tipleri, tüm collations, sınırlı yetkili hesaplar ve ağır eşzamanlı üretim yükleri test edilmedi.
- Risk denetimi tam T-SQL parser değildir; dinamik SQL/prosedür etkilerini kanıtlayamaz, yanlış pozitif/negatif üretebilir. Kullanıcı sorgularına sunucu yetkileri uygulanmaya devam eder.
- İptal/timeout tüm işlemleri geri almayı garanti etmez. Transaction sayısı yalnızca son işlemden sonraki denetimin sonucudur; okunamazsa bilinmiyor uyarısı gösterilir. NOCOUNT ile etkilenen sayı sunucu tarafından bildirilmezse uydurma sayı gösterilmez.

## Boyut ve bağımlılıklar

Release: `bin/Release/TpSqlManager.exe` — **104.960 bayt (102,5 KiB)**. GÖREV 01'de 41.984 bayttı.

Yeni NuGet, editör kütüphanesi, SMO veya SSMS bağımlılığı yok. Referanslar .NET Framework içindeki mscorlib, System, System.Core, System.Data, System.Drawing, System.Windows.Forms ve System.Runtime.Serialization ile sınırlı. RichTextBox kaydırma/yeniden çiziminde Windows'un yerleşik user32 API'si kullanılır; ek dağıtım dosyası gerektirmez. DPI ayarı için mevcut `TpSqlManager.exe.config` EXE yanında taşınmaya devam eder. GÖREV 06/dist aşamasına geçilmedi.

## Değişen dosyalar

Güncellenenler:

- `AGENTS.md`, `TASKS.md`, `README.md`
- `Forms/MainForm.cs`, `Forms/MainForm.Designer.cs`
- `Services/DatabaseService.cs`
- `TpSqlManager.csproj`
- `Tests/TestRunner.cs`, `Tests/TpSqlManager.Tests.csproj`

Yeni dosyalar:

- `Controls/SqlEditor.cs`
- `Forms/MainForm.Queries.cs`, `Forms/MainForm.Explorer.cs`
- `Helpers/SqlText.cs`
- `Models/QueryModels.cs`, `Models/QueryDocument.cs`
- `Services/QueryExecutionService.cs`, `Services/QueryTemplateService.cs`, `Services/SqlFileService.cs`
- `Tests/QueryTests.cs`
- `REPORT_TASK02.md`

Yerel commit başlığı: `Complete task 02: session-based SQL editor and query results`. Kesin hash teslim mesajında ve `git log -1` çıktısındadır. Uzak depo oluşturulmadı.
