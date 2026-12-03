# Checkbox çizim çakışması düzeltmesi

Tarih: 3 Aralık 2026. İlk yayın: `3626544` / `v1.0.0`.

Checkboxların özel çiziminde arka plan tamamen temizlenmediğinden komşu düğmelerin eski çizim izleri checkbox yüzeyinde kalabiliyordu. Kullanıcının gerçek pencere görüntüsündeki sorun yeniden üretildi. Önceki yalnız bitmap tabanlı kontrol bu pencere çizim sorununu yakalamamıştı.

`Controls/DarkCheckBox.cs` tek opak, yönetilen çizim yoluna alındı: Flat stil, sabit koyu arka plan, temalı arka planın kapatılması ve her boyamada arka planın temizlenmesi. Etkin/devre dışı okunur yazı renkleri ve CheckBox'ın seçim/klavye davranışı korunur. SQL veya yönetim işlevi değiştirilmedi.

## Doğrulama

- Debug ve Release: 0 hata, 0 uyarı.
- 126 regresyon başarılı, 0 başarısız.
- Paket giriş noktası/SQL bağlantısı/SELECT/ayar/log ve ayrı EXE normal kapanış kontrolleri geçti; WindowsAdmin=False.
- Açık uygulama penceresinde bağlantı öncesi/sonrası checkbox metinleri tek satırda ve çakışmadan doğrulandı. Test yalnız uygulamanın kendi pencere yüzeyini PrintWindow ile yakalar; başka uygulamaların örtüşen pencereleri görüntüye alınmaz.
- Kanıtlar: `TestResults/Release/checkbox-layout-{debug,release}.log`, `checkbox-layout-tests.txt`, `checkbox-live-probe.txt`, `checkbox-live-probe-{enabled,disabled}-screen.png`.
- Test DB ve operasyonel test dosyası artığı: 0. Görsel/derleme kanıtları tutulur.

## Güncel paket

- EXE: `dist/TpSqlManager-1.0.0/TpSqlManager.exe` — 372.736 bayt (364 KiB).
- Config: 330 bayt; kılavuz: 9.050 bayt; taşınabilir klasör toplamı 382.116 bayt.
- ZIP: `dist/TpSqlManager-1.0.0.zip` — 135.837 bayt.
- EXE SHA-256: `EADF7EBB16820FD50E925ED5E9BDDA975EA509B96BDD879DDF6ABB8D33BA939D`
- ZIP SHA-256: `F833DBB75E482D99A470D25C5098EC9A4D68F81BF29A0EB423910859C08D9DAC`
- Tüm özetler `dist/SHA256SUMS.txt` içinde. Paket imzasızdır; sürüm 1.0.0 korunmuştur.

Değişen dosyalar: DarkCheckBox, yalnız pencere yakalayan PortableProbe ve onun proje referansı, README/yayın raporlarındaki düzeltme bağlantıları, TASKS ve EXE/ZIP/özetler. `v1.0.0` etiketi ilk yayında korunur; bu düzeltme ayrı yerel commit'tir. Açık eski uygulama kapatılıp güncel EXE yeniden başlatılmalıdır.
