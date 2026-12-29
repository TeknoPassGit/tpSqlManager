# Tablo ve view SQL koduna erişim

29 Aralık 2026 kullanıcı isteği tamamlandı.

Tablo veya view üzerinde sağ tık menüsüne “CREATE SQL kodunu aç” ve “Düzenleme SQL kodunu aç (ALTER)” eklendi. Üretilen metin ilgili veritabanında yeni sorgu sekmesinde açılır. Menü işlemi DDL çalıştırmaz. Metadata okuma asenkrondur ve iptal desteği vardır; SQL işlemleri form yerine ObjectScriptService içindedir.

View için sys.sql_modules tanımı ve ANSI_NULLS/QUOTED_IDENTIFIER ayarları kullanılır. Başlık mevcut lexer ile değiştirilir, tanımın gövdesi korunur. Yeniden adlandırılmış nesnenin güncel adı güvenle alıntılanır. Şifreli veya okunamayan tanımda hata açıklanır.

Tablo CREATE betiği kolonlar, uzunluk/hassasiyet/ölçek, collation, identity seed/increment, computed/persisted, sparse/column set/rowguid ve PK/UNIQUE/DEFAULT/CHECK/FK kısıtlarını içerir. CHECK/FK güven/etkinlik ve referans eylemleri korunur. Metadata değerleri parametrelenir; üretilen adlar güvenle alıntılanır. COLLATE katalog adı SQL sözdizimi nedeniyle izin verilen harf/rakam/alt çizgi karakterleri doğrulanarak yazılır.

Tablo ALTER seçeneği mevcut kolon tipleriyle yorumlu ALTER COLUMN ve ADD örneği sunar. İlgili satır kullanıcı tarafından düzenlenip etkinleştirilmelidir. Identity, computed ve özel kolonlar için uygunsuz ALTER COLUMN üretilmez. Tablo betiği tam nesne kopyalama aracı değildir: bağımsız indeksler, trigger, izinler, fiziksel yerleşim ve özel tablo özellikleri dahil değildir. Bu sınır editör metninde ve kılavuzda yazılıdır. FILESTREAM ve tipli XML CREATE talepleri açıklamayla reddedilir. Kullanıcı tipleri/şemalar ve başvurulan tablolar hedefte bulunmalıdır.

## Değişen dosyalar

- Forms/MainForm.Explorer.cs: sağ tık seçenekleri, view/prosedür Tag bilgisi ve türlere göre menü görünürlüğü.
- Models/ServerInfo.cs: TableInfo.Kind (varsayılan U).
- Services/DatabaseService.cs: V/P nesne türlerinin korunması.
- Services/ObjectScriptService.cs: salt okunur katalog erişimi ve CREATE/ALTER üretimi.
- TpSqlManager.csproj: yeni servis derleme girdisi; yeni bağımlılık yok.
- Tests/ObjectScriptTests.cs: 6 hedefli kontrol grubu.
- Tests/TestRunner.cs ve Tests/TpSqlManager.Tests.csproj: yeni testlerin tam koşuma ve --script-only seçeneğine eklenmesi.
- Docs/KULLANIM_KILAVUZU.txt: menü kullanımı ve betik kapsamı.
- TASKS.md, TEST_SUMMARY.md ve REPORT_OBJECT_SQL.md: sonuçlar.
- dist/TpSqlManager-1.0.0/TpSqlManager.exe, dist/TpSqlManager-1.0.0/KULLANIM_KILAVUZU.txt, dist/TpSqlManager-1.0.0.zip, dist/SHA256SUMS.txt: güncel dağıtım.

## Doğrulama

- Debug uygulama/test derlemesi: 0 hata, 0 uyarı.
- Release uygulama/test derlemesi: 0 hata, 0 uyarı.
- Tam regresyon: 132 başarılı, 0 başarısız (önceki 126 + yeni 6). Bu toplam çevrimdışı/sentetik ve gerçek entegrasyon kontrollerinin birleşimidir; hepsi gerçek SQL testi değildir.
- Yeni çevrimdışı: 1 grup; yorumlu başlık, CREATE/ALTER/CREATE OR ALTER, kaçış, gövde koruma ve yeni nesne adı. Sunucusuz --script-only koşumu da geçti.
- Yeni gerçek entegrasyon: 5 grup; .\SQL2019, SQL Server 2019 Express, Windows Authentication. Tablo CREATE yeniden yürütülüp katalogdan üretilen betik eşitliği ve identity başlangıcı doğrulandı; ALTER şablonunda yürütülebilir DDL olmadığı kontrol edildi. View CREATE/ALTER/rename ve ANSI ayarları, şifreli/eksik nesne ve iptal doğrulandı.
- Gerçek WinForms penceresinde gezgin yükleme, view Tag bilgisi, menü görünürlüğü ve CREATE/ALTER komut işleyicilerinin doğru veritabanında yeni, çalıştırılmamış sekmeler açması doğrulandı. Test programatik C# düzeneğidir; fiziksel sağ tıklama testi değildir.
- İlk geliştirme koşumundaki COLLATE alıntılama hatası gerçek SQL testiyle bulundu ve giderildi. Test düzeneğinin ağaç/senkronizasyon varsayımları düzeltildi; son tam koşumda başarısızlık yok.
- Bütün yazmalar yalnız ayrılmış TpSqlManager_Test_ veritabanlarına yapıldı. Son metadata kontrolünde kalan test DB: 0. Müşteri veritabanlarına yazılmadı; SQL/Windows izinleri değiştirilmedi.
- Test edilemeyenler: gerçek 2008 R2 ve diğer motor sürümleri, başarılı SQL Authentication, ayrı kısıtlı kullanıcıyla VIEW DEFINITION reddi ve fiziksel sağ tık. Kaynak uyumluluk incelemesi gerçek sürüm testi yerine sunulmadı.
- Paket: 4 dosya, 5/5 SHA-256 eşleşti. EXE 419.840 bayt (410 KiB); ZIP 172.869 bayt. Yeni harici DLL/NuGet/SMO yok.
- Yerel test çıktıları: TestResults/script-debug-build.log, script-release-build.log ve script-regression.log (Git dışında).
- Yerel commit mesajı: Add table and view CREATE ALTER script actions. Bu istek kapsamında uzak depoya gönderim yapılmadı.
