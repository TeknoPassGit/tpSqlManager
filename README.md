# TeknoPass SQL Manager 1.0.0

TeknoPass teknik destek ekibi için taşınabilir Windows SQL Server yönetim uygulaması. Altı geliştirme görevi tamamlandı. Yerel yayın etiketi: **v1.0.0**.

Resmî public depo: [TeknoPassGit/tpSqlManager](https://github.com/TeknoPassGit/tpSqlManager).

## Lisans ve kullanım izni

Bu proje [MIT Lisansı](LICENSE) ile paylaşılır. Kaynak kodunu ve dağıtım paketini kişisel veya ticari amaçlarla ücretsiz kullanabilir, kopyalayabilir, değiştirebilir ve yeniden dağıtabilirsiniz. Kopyalarda telif hakkı ve lisans bildiriminin korunması gerekir. Yazılım herhangi bir garanti verilmeden sunulur; veritabanı işlemlerinden önce yedek alın ve hedefleri doğrulayın.

TeknoPass adı ve logosu TeknoPass'ın marka kimliğidir; MIT lisansı marka sahipliğinin devri anlamına gelmez. Lisans metni taşınabilir pakette `LICENSE.txt` olarak da bulunur.

Yayın sonrası checkbox çizim çakışması düzeltmesi güncel çalışma ağacına ve aşağıdaki pakete eklendi. `v1.0.0` etiketi ilk yayını korur; düzeltme ve güncel özetler [REPORT_UI_FIX.md](REPORT_UI_FIX.md) içindedir.

Sağ üst başlığa kullanıcı tarafından sağlanan TeknoPass logosu eklendi; güncel paket bilgileri [REPORT_LOGO.md](REPORT_LOGO.md) içindedir. Logo EXE'ye gömülüdür.

## Taşınabilir dağıtım

[ZIP paketi](dist/TpSqlManager-1.0.0.zip), [uygulama klasörü](dist/TpSqlManager-1.0.0), [SHA-256 özetleri](dist/SHA256SUMS.txt).

ZIP'i bir klasöre açıp `TpSqlManager.exe` çalıştırın. EXE ile `TpSqlManager.exe.config` birlikte kalmalıdır; config çalışma zamanı ve DPI ayarlarını içerir. Paket [Türkçe kullanım kılavuzunu](dist/TpSqlManager-1.0.0/KULLANIM_KILAVUZU.txt) ve [MIT lisansını](dist/TpSqlManager-1.0.0/LICENSE.txt) da içerir. Kurulum gerekmez.

Windows 10/11 ve .NET Framework 4.8 veya uyumlu çalışma zamanı gerekir. SQL Server motoru ayrıca erişilebilir olmalıdır. SSMS, SMO, Office, NuGet veya başka harici uygulama gerekmez. Normal kullanım Windows yönetici yetkisi istemez; SQL Server izinleri ayrıca gereklidir. Attach/Detach ve Backup/Restore bu sürümde SQL sysadmin, CHECKDB sysadmin veya db_owner gerektirir.

EXE **dijital imzalı değildir**; SmartScreen uyarısı oluşabilir. Geçici veritabanı ikonu kurumsal logo değildir. Güvenlik ayarlarını değiştirmeden, kurum politikasına ve dosya özetlerine göre doğrulayın.

## Tamamlanan kapsam

- Windows/SQL kimliği seçenekleri, bağlantı testi ve nesne gezgini.
- Bağımsız sekmeli SQL oturumları, F5, GO, iptal, SQL dosyaları, salt okunur ve sınırlı sonuçlar.
- Kopyalarla Attach, ayrı onaylı log rebuild, bağlantı/dosya korumalı Detach.
- Tam/COPY_ONLY/CHECKSUM backup, VERIFYONLY, backup set/FILE seçimi, WITH MOVE restore ve güçlü üzerine yazma onayları.
- Salt okunur veritabanı özellikleri, tam/fiziksel CHECKDB ve temkinli sonuç sınıflandırma.
- Görüntülenen kümeden CSV/BOM/NULL/Excel formül koruması; sorgu tekrar çalıştırılmaz.
- Güvenli günlükler, ayarlar, pencere/panel konumu ve Hakkında.

Parolalar, bağlantı dizeleri, SQL metinleri ve sonuçları loglanmaz. Ayarlar `%LOCALAPPDATA%\TeknoPass\TpSqlManager\servers.json`, loglar aynı kökün `Logs` klasöründedir; EXE dizinine yazma zorunluluğu yoktur. Sorgu metinlerini kalıcı saklamak için Ctrl+S kullanın.

## Güvenlik ve doğrulama sınırları

Otomatik onarım, REPAIR, EMERGENCY, KILL, SINGLE_USER, ROLLBACK IMMEDIATE veya veri dosyası silme uygulanmaz. İptal önceden tamamlanan işlemleri geri almaz; transaction kararını kullanıcı verir. Orijinal MDF/NDF/LDF/BAK kopyalarını koruyun: yeni SQL Server'da kullanılan veritabanı/yedek eski sürüme geri döndürülemeyebilir.

Mevcut DB üzerine restore yalnız SIMPLE hedef, birebir ad ve veri kaybı onayıyla mümkündür. FULL/BULK_LOGGED üzerine restore, differential/log restore, striped medya ve özel dosya düzenleri desteklenmez. Uzak dosya yolları SQL Server bilgisayarına aittir; yerel dosya seçmek aktarım yapmaz. Windows dosya izinleri değiştirilmez. Belirsiz sonuç otomatik tekrarlanmaz.

Gerçek doğrulama: Windows 11 Pro, SQL Server 2019 Express 64 bit **15.0.2000.5**, Windows Authentication; geçersiz SQL kimliği reddi de test edildi. SQL Server 2008 R2 yalnız kaynak düzeyinde incelendi; gerçek 2008 R2 uyumluluğu doğrulanmadı. Başarılı SQL Authentication, diğer SQL sürümleri, uzak/UNC, gerçek DPI ve fiziksel çoklu monitör ayrıca test gerektirir.

## Derleme, test ve paketleme

Visual Studio MSBuild ve .NET Framework 4.8 Developer/Targeting Pack ile:

```powershell
MSBuild.exe Tests\TpSqlManager.Tests.csproj /t:Rebuild /p:Configuration=Debug
MSBuild.exe Tests\TpSqlManager.Tests.csproj /t:Rebuild /p:Configuration=Release
.\Tests\bin\TpSqlManager.Tests.exe '.\SQL2019'
MSBuild.exe Build\PackageRelease.proj
```

Son tam koşum: **126 başarılı, 0 başarısız**; önceki 117 regresyon ve 9 final kontrolü. Debug/Release: **0 hata, 0 uyarı**. dist ve ZIP'ten açılan ayrı geçici klasörde ek taşınabilirlik testleri geçti.

Testler yalnız kendilerinin oluşturduğu `TpSqlManager_Test_` DB'lerine yazar. Yönetim testleri SQL sysadmin ve `TestResults/SqlAccess03` altında SQL hizmeti/bağlantı hesabı için önceden sağlanmış dosya erişimi gerektirir; test kodu izin vermez. Sunucu argümanı verilmezse gerçek SQL testleri atlanır. SQL Server kurulumu yapılmaz.

İkon kaynağı `Build/TemporaryDatabaseIcon.cs`, üretilen ICO `Resources/SqlDatabase.ico` içindedir. İkonu yeniden üretmek için System.Drawing referansıyla bu C# yardımcı sınıfını derleyip `TemporaryDatabaseIcon.Write(path)` çağırın; Windows yürütme politikası değişikliği gerekmez. `Build/PortableProbe.csproj` bağımsız paket test düzeneğidir ve dağıtıma dahil değildir.

[Yayın notları](RELEASE_NOTES.md), [test özeti](TEST_SUMMARY.md), [tek sonuç raporu](REPORT_TASK06.md). Final görseller `TestResults/Release` altındadır. Önceki aşamaların ayrıntıları `REPORT_TASK01.md`–`REPORT_TASK05.md` dosyalarındadır. Kaynak, raporlar ve tam 1.0.0 dağıtım dosyaları yukarıdaki public GitHub deposunda MIT lisansıyla paylaşılır; TestResults ve diğer derleme çıktıları dahil edilmez.
