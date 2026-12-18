# Çal Bakalım · Mac sürümü

Windows'taki ders projesi uygulaması (WinForms + DevExpress) Mac'te çalışamaz. Mac sürümü aynı
iş kurallarını ve aynı web arayüzünü kullanan, Mac'e özgü küçük bir uygulamadır:

- **Mac/Sunucu**: Backend API'si ile Business / DataAccess / Entities / Interfaces katmanlarını
  olduğu gibi derleyen, platformdan bağımsız (`net10.0`) bir proje. Windows kodu değişmez.
  İlk açılışta veritabanını kurar, demo verisini ekler, yönetici ve grup ilk şifrelerini üretir
  (`MacBaslangic.cs`).
- **Mac/Uygulama**: Sunucuyu yalnız bu Mac'e açık `127.0.0.1` adresinde başlatıp arayüzü yerel
  bir pencerede gösteren AppKit + WebKit penceresi (`main.swift`). Uygulama kapanınca sunucu da
  kapanır. İnternet ya da bulut gerekmez (yapay zekâ özellikleri hariç).

Veriler `~/Library/Application Support/Cal Bakalim` altındadır (veritabanı, son 7 yedek,
yalnız kullanıcıya açık giriş bilgileri sayfası). Sunucu günlüğü:
`~/Library/Logs/Cal Bakalim/sunucu.log`.

## Kurulum (kullanıcı)

1. GitHub'daki **Mac sürümü** çalıştırmasından işlemcinize uygun zip'i indirin:
   Apple Silicon (M1 ve sonrası) için `arm64`, Intel Mac için `x64`.
2. Zip'i açın, **Çal Bakalım** uygulamasını **Uygulamalar** klasörüne sürükleyin.
3. Uygulama Apple geliştirici kimliğiyle imzalı olmadığından ilk açılışta macOS uyarı verir:
   uygulamaya sağ tıklayıp **Aç** deyin. macOS 15 ve sonrasında uyarıyı kapattıktan sonra
   **Sistem Ayarları › Gizlilik ve Güvenlik** bölümünde **Yine de Aç** düğmesine basın.
4. İlk açılışta **Giriş bilgileri** penceresi açılır (yönetici şifresi, grup ilk şifreleri,
   bilet seri numaraları). Sonradan menüden **Çal Bakalım › Giriş Bilgilerini Göster** (⌘I).

## Paketleme (geliştirici, bir Mac'te)

```bash
Mac/paketle.sh arm64 1.0.0   # ya da x64
```

Gerekenler: .NET 10 SDK, Xcode komut satırı araçları. Çıktı: `Mac/cikti/<mimari>/`.
GitHub Actions'taki `.github/workflows/mac.yml` her iki mimariyi gerçek macOS makinelerinde
derler, uygulamayı açıp yönetici, grup ve bilet girişlerini doğrular.

## Windows sürümünden farkları

- Arayüz web sürümüyle aynıdır; DevExpress ekranları yoktur.
- Setlist kesinleştirme, PDF/Excel çıktıları, repertuvar düzenleme ve bilet üretimi şimdilik
  yalnız Windows'ta (web sürümüyle aynı kapsam).
- Telefonla QR oylaması (yerel ağ) Mac sürümünde kapalıdır; sunucu yalnız bu Mac'e açıktır.
- Gemini yapay zekâ özellikleri için `GEMINI_API_KEY` ortam değişkeni gerekir
  (`launchctl setenv GEMINI_API_KEY ...` ile tanımlanıp uygulama yeniden açılır).
