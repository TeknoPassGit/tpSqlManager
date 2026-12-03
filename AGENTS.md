# TpSqlManager geliştirme kuralları

- Tam gereksinim: PROJECT_SPEC.md. C#, .NET Framework 4.8, WinForms, AnyCPU ve System.Data.SqlClient kullan.
- Türkçe arayüz; SQL Server 2008 R2 ve sonrası. SMO/SSMS veya gereksiz NuGet bağımlılığı ekleme.
- GÖREV 01–05 onaylandı; GÖREV 06 yayın ve kapanış işlemleri yetkilidir. GÖREV 06 sonunda dur; yeni özellik veya görev başlatma. TASKS.md durumlarını güncelle.
- SQL işlemlerini Forms içine koyma; Services, Models, Helpers ve Controls kullan. Uzun işlemleri asenkron yürüt.
- Parolaları kaydetme/loglama. Bağlantı dizelerini, sorgu sonuçlarını ve müşteri kayıtlarını loglama.
- Üretilen SQL'de nesne adlarını güvenli alıntıla; değerleri parametreleştir. Sunucu dosya yolları istemciye ait değildir.
- Riskli işlemler için açık kullanıcı onayı gerekir. Otomatik veri silme/onarım ve REPAIR_ALLOW_DATA_LOSS yasaktır.
- Test yazmaları yalnızca TpSqlManager_Test_ önekli özel test veritabanlarında yapılabilir. Müşteri veritabanlarını değiştirme.
- Gerçek entegrasyon testleri ile çevrimdışı testleri ayrı raporla. Test edilemeyen sürüm/kimlik doğrulama senaryolarını belirt.
- Her tamamlanan aşamada derle, regresyon kontrollerini çalıştır ve yerel commit oluştur. Kullanıcının 3 Aralık 2026 talimatıyla mevcut public https://github.com/TeknoPassGit/tpSqlManager deposuna kaynak, dağıtım ve lisans yayını yetkilidir. Başka uzak hedefe izinsiz yayınlama.
- Son rapor: değişen dosyalar, hata/uyarı sayıları, başarılı/başarısız/test edilemeyen kontroller, EXE boyutu ve commit.
- Proje dışındaki dosyaları izinsiz değiştirme; büyük kurulum/sistem değişikliği yapma. Gereksiz yedek oluşturma.
