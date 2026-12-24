# 📼 Kaset

Masaüstünde duran küçük bir piksel kaset. **Ne dinliyorsan kasette o döner:** şarkının adı etikete yazılır, bant bir makaradan ötekine geçer, Loki de kulaklığıyla dinler.

Kurulum gerektirmez: Windows 10 ve 11'de hazır gelen PowerShell ve .NET ile çalışır. [Saksı](https://github.com/HQPE/ai-projects-masaustu-bitki), [Simit](https://github.com/HQPE/ai-projects-masaustu-kedi), [Akvaryum](https://github.com/HQPE/ai-projects-masaustu-akvaryum) ve [Pencere Havası](https://github.com/HQPE/ai-projects-masaustu-pencere)'nın kardeşi.

![Çalan iki şarkı, duraklatılmış bir şarkı ve boş kaset](docs/kaset.png)

## ⚡ Kullanım

**`Kaset.vbs`** dosyasına çift tıkla, sonra bir şarkı aç.

- **Durdur, devam et:** kasete ya da ortadaki düğmeye tıkla.
- **Önceki, sonraki:** yandaki düğmelere tıkla.
- **Taşı:** sürükleyip istediğin yere bırak.
- **Loki'yi sev:** Loki'ye tıkla.
- **Menü:** kasete ya da sağ alttaki simgeye sağ tıkla. Kapatmak için **Çıkış**.

> `Kaset.bat` de aynı işi yapar ama bir an konsol penceresi açar.

## 🎵 Kasette neler olur?

| Olan | Kasette |
|---|---|
| **Şarkı çalıyor** | Makaralar döner, Loki kulaklığını takar |
| **Şarkı ilerliyor** | Bant soldaki makaradan sağdakine geçer |
| **Ses yükseliyor** | Alttaki ışıklar yeşilden kırmızıya doğru yanar |
| **Şarkı değişiyor** | Kasetin rengi değişir, aynı şarkı hep aynı renkte gelir |
| **Şarkı duruyor** | Makaralar yavaşlayıp durur, Loki uyur |

Windows'un ses düğmelerinde görünen her uygulamayla çalışır: Spotify, tarayıcıdaki YouTube, Windows Media Player gibi. Uygulama süreyi bildirmiyorsa süre yazılmaz.

## ⚙️ Menü

Oynat, önceki, sonraki, Loki, müzik yokken gizlen, boyut, her zaman üstte, tıklamalar içinden geçsin, Windows açılınca başlat, konumu sıfırla.

Tam ekran oyun veya film açılınca kaset gizlenir.

## 🔒 Gizlilik

İnternete hiç bağlanmaz. Şarkı bilgisi Windows'tan okunur, yalnızca ekranda gösterilir ve kaydedilmez.

Ayarlar `%APPDATA%\KasetMasaustu\ayarlar.txt` dosyasında saklanır, hatalar `kaset-hata.log` dosyasına yazılır.

## 🧠 Nasıl çalışır?

- `Kaset.cs`, Windows'ta hazır gelen C# derleyicisiyle `kaset.ps1` tarafından açılışta derlenir.
- Pencere odak çalmaz.
- Bütün çizimler dosya kullanmadan kodla üretilir.

## Lisans

Kod MIT lisanslıdır.
