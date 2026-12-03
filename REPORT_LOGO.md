# Sağ üst TeknoPass logosu

3 Aralık 2026. Kullanıcının `F:\dokuman\teknopass\teknopassx750.png` görseli değiştirilmeden `Resources/TeknoPass.png` olarak kopyalandı ve EXE'ye gömüldü. Orijinal dosyaya yazılmadı; uygulama çalışma sırasında bu harici yolu kullanmaz.

Ana başlık iki sütuna ayrıldı: solda mevcut başlık, sağda 210 piksel ayrılmış alanda orantılı Zoom logo. Görselin beyaz zemini korundu. 1300×700 ve 1850×1000 pencerelerde çakışma olmadığı, ayrıca açık uygulama penceresinde logo/checkbox görünümü doğrulandı. Form kapanırken görsel kaynağı serbest bırakılır.

Debug/Release: **0 hata, 0 uyarı**. Mevcut hedefli GÖREV 06 regresyonları: **9 başarılı, 0 başarısız**. Paket giriş noktası, gerçek SQL bağlantısı/SELECT, ayar/log ve ayrı EXE normal kapanışı geçti. Bu kozmetik değişiklik için önceki 126'lık tüm test turu tekrar çalıştırılmadı. Test DB ve operasyonel test dosyası artığı: 0.

Kanıtlar `TestResults/Release/logo-{debug,release}.log`, `logo-regression.txt`, `logo-live-probe.txt`, `logo-live-probe-{enabled,disabled}-screen.png` ve yenilenen küçük/büyük pencere görselleridir.

Güncel EXE: **399.360 bayt (390 KiB)**; config 330, kılavuz 9.050; taşınabilir klasör toplamı 408.740 bayt. ZIP: **164.397 bayt**. Harici bağımlılık eklenmedi; paket imzasız, sürüm 1.0.0 ve ilk yayın etiketi korunmuştur.

- EXE SHA-256: `D82285981B0DFAF9CA983CA6D9BB72EB55080CE1332A3C243643CCCA1C4060A2`
- ZIP SHA-256: `C48D9793D0E0D57DA86C7F421A1E4ED504E001F0EEACAFB48C393392374AC137`

Değişenler: `Resources/TeknoPass.png`, `Helpers/ProductInfo.cs`, `Forms/MainForm.Designer.cs`, `TpSqlManager.csproj`, README/TASKS, bu rapor ve güncel dağıtım EXE/ZIP/özetleri. Açık eski uygulama kapatılıp güncel EXE yeniden başlatılmalıdır.
