<div align="center">

<img src="src/AutoMotion/Assets/logo.png" alt="AutoMotion" width="140" />

# AutoMotion

**Masaüstünde yaşayan minyatür araçlar — Windows için şeffaf, fizik tabanlı bir "desktop pet" simülatörü.**

![.NET](https://img.shields.io/badge/.NET-9.0-512BD4?logo=dotnet&logoColor=white)
![WPF](https://img.shields.io/badge/UI-WPF-0C54C2)
![C#](https://img.shields.io/badge/C%23-239120?logo=csharp&logoColor=white)
![Tests](https://img.shields.io/badge/tests-395-brightgreen)
![License](https://img.shields.io/badge/license-MIT-blue)

<br>

<img src="docs/images/filo.png" alt="AutoMotion araç filosu" width="720" />

</div>

---

## İçindekiler

- [Hakkında](#hakkında)
- [Ekran görüntüleri](#ekran-görüntüleri)
- [Özellikler](#özellikler)
- [Araçlar](#araçlar)
- [Kurulum](#kurulum)
- [Kullanım](#kullanım)
- [Geliştirme](#geliştirme)
- [Kullanıcı verileri](#kullanıcı-verileri)
- [Proje yapısı](#proje-yapısı)
- [Lisans](#lisans)

## Hakkında

AutoMotion, ekranınızda serbestçe dolaşan, yerçekimine tabi, sürüklenip fırlatılabilen araçlar
(araba, kamyon, otobüs, motosiklet, traktör, helikopter…) ekleyen bir masaüstü uygulamasıdır.
*VPet-Simulator*, *Desktop Goose* ve *Shimeji* gibi masaüstü arkadaşı uygulamalarından esinlenmiştir;
evcil hayvan yerine araç simüle eder.

Araçlar kendi başına gezinir, yakıt tüketir, hasar alır, kargo teslim edip para kazanır; ekran
kenarlarına ve odaktaki pencerenin üstüne "tırmanabilir". Uygulama şeffaf bir katman olarak çalışır,
masaüstünüzü kullanmaya devam ederken arka planda yaşar.

**Öne çıkanlar**

- Gerçek fizik: yerçekimi, sönümlü sekme, sürükle-fırlat, pencere üstünde sürüş
- Kendi kendine karar veren araçlar: gezinme, kovalama, kaçma ve Q-Learning ajanı
- Ekonomi ve görev döngüsü: kargo teslimatı, para, yükseltmeler, dorse ve ekipman
- 11 tema, gece-gündüz döngüsü, gerçek hava durumu
- Türkçe, İngilizce ve Almanca arayüz; Steamworks ve MQTT entegrasyonu

## Ekran görüntüleri

<p align="center">
  <img src="docs/images/arac-cubugu.png" alt="Üst araç çubuğu" width="820" />
  <br><sub>Üst araç çubuğu: araç ekleme, kayıt, ses, tema ve panel kısayolları</sub>
</p>

<table>
  <tr>
    <td align="center" width="30%"><img src="docs/images/panel.png" alt="Kontrol paneli" /><br><sub>Kontrol paneli</sub></td>
    <td align="center"><img src="docs/images/arac-galerisi.png" alt="Araç paketi ve ekipman galerisi" /><br><sub>Araç paketi ve ekipman galerisi</sub></td>
  </tr>
</table>

## Özellikler

| Alan | Neler var |
|---|---|
| **Fizik** | Yerçekimi ve sönümlü sekme, sürükle-fırlat, kenar tırmanma (momentum korumalı), aktif pencere üzerinde sürüş, uçuş modu |
| **Yapay zekâ** | Gezinme / kovalama / kaçma durumları, Q-Learning ajanı, Shift ile rota çizme ve hedef pini, çoklu seçim ve grup komutu |
| **Oyun döngüsü** | Yakıt, hasar ve onarım; kargo teslimat görevleri; trafik ışıkları; yağmur ve gece-gündüz döngüsü |
| **Ekonomi** | Para sistemi, kalıcı yükseltmeler (hız, hızlanma, verimlilik, dayanıklılık), dekorasyonlar, dorse/ekipman |
| **Eklentiler** | `Expansion` tabanlı mod mimarisi; Trafik, Ekonomi ve Görev eklentileri hazır gelir |
| **Kişiselleştirme** | 11 tema ve aralarında yumuşak geçiş, kendi araç görselini içe aktarma (otomatik arka plan temizleme), ölçeklenebilir panel arayüzü (piksel-keskin 8px ızgara), araç boyama sistemi |
| **Kalıcılık** | JSON kayıt sistemi (diske zorlanmış atomik yazım), ayarlanabilir otomatik kayıt, kayıt yönetim ekranı |
| **Entegrasyon** | Sistem tepsisi, mini HUD widget'ı, MQTT ile IoT filo telemetrisi (Home Assistant / Mosquitto), Steamworks |
| **Yerelleştirme** | Türkçe, İngilizce ve Almanca arayüz, anlık dil değişimi |

## Araçlar

Uygulamadaki araçlardan bir bölümü (görseller `src/AutoMotion/Assets/Vehicles/` altında):

![AutoMotion araçları](docs/images/araclar.png)

## Kurulum

### Gereksinimler

| Amaç | Gerekli |
|---|---|
| Çalıştırma | Windows 10/11 x64 (paket .NET çalışma zamanını içinde taşır) |
| Geliştirme | [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0), Visual Studio 2022 (17.12+) veya Rider |
| Steam'e yükleme (isteğe bağlı) | [SteamCMD](https://developer.valvesoftware.com/wiki/SteamCMD) |

### Otomatik kurulum (önerilen)

[**AutoMotionKurulum.exe**](https://github.com/yagizturkmen-ceng/automotion/releases/latest/download/AutoMotionKurulum.exe)
dosyasını indirip çift tıklayın. Kurulum aracı en son sürümü indirir, `%LocalAppData%\Programs\AutoMotion`
klasörüne açar, Masaüstü ve Başlat menüsü kısayollarını oluşturur. .NET kurulu olması gerekmez.

Tüm sürümler: [Releases sayfası](https://github.com/yagizturkmen-ceng/automotion/releases)

### Kaynak koddan çalıştırma

```bash
git clone https://github.com/yagizturkmen-ceng/automotion.git
cd automotion
dotnet run --project src/AutoMotion
```

## Kullanım

| Eylem | Sonuç |
|---|---|
| **Sürükle-bırak** | Aracı tutup fırlatır |
| **Sağ tık** | Bağlam menüsünü açar |
| **Shift + sürükle** | Rota çizer, hedef pini otomatik görünür |
| **Shift + tık / alan seçimi** | Birden fazla aracı seçip birlikte yönlendirir |
| **Delete** | Seçili aracı siler |
| **Tepsi simgesi** | Paneli açar/kapatır, hızlıca araç ekler |

Uygulama yalnızca üst çubuktaki **✕** veya tepsi menüsündeki **Çıkış** ile kapanır. Alt+F4 ya da
görev çubuğundaki "Kapat" pencereyi tepsiye gizler; böylece tam ekran bir oyun açılırken yanlışlıkla
kapanmaz.

### Komut satırı

Kısayol ya da betikten çalışan uygulamaya komut gönderilebilir. Uygulama zaten açıksa komut o
örneğe iletilir ve yeni pencere açılmaz; kapalıysa uygulama açılır ve komutu uygular.

| Komut | Sonuç |
|---|---|
| `--add-car [tür[:marka]]` | Araç ekler (ör. `--add-car truck:hauler`; tür verilmezse otomobil, marka verilmezse rastgele) |
| `--horn` | Seçili aracın (yoksa ilk aracın) kornasını çalar |
| `--stop` | Araçları durdurur |
| `--resume` | Araçları yeniden hareket ettirir |

Örnek: `AutoMotion.exe --add-car bus --horn`

## Geliştirme

### Derleme ve test

```bash
dotnet build
dotnet test
```

Testler xUnit ile yazılmıştır ve `tests/AutoMotion.Tests` altındadır.

### Dağıtım paketi

Self-contained ve win-x64 ayarları `AutoMotion.csproj` içinde sabittir; ek bayrak gerekmez:

```bash
dotnet publish src/AutoMotion -c Release
# çıktı: src/AutoMotion/bin/Release/net9.0-windows/win-x64/publish/
```

### Steam'e yükleme

```powershell
.\steam\yayinla.ps1 -SadeceDerle                  # derle ve paketi denetle, yükleme yok
.\steam\yayinla.ps1 -SteamUser <steam_kullanici>  # derle, denetle ve Steam'e yükle
```

Betik yüklemeden önce paketi denetler: `steam_appid.txt` ve `.pdb` bulunmamalı, lisans bildirimleri
ve dil dosyaları bulunmalı, `steam_api64.dll` eksikse uyarı verilir. App ID'nin `steam_appid.txt` ile
`SteamService.AppId` içinde aynı olduğu da kontrol edilir. Parolayı SteamCMD kendisi sorar. Yükleme
canlıya **alınmaz**; yayına alma Steamworks panelinden elle yapılır.

### Yeni dil eklemek

1. `src/AutoMotion/Assets/Lang/en.json` dosyasını `<kod>.json` olarak kopyalayıp çevirin.
2. `Services/Localization.cs` içindeki `SupportedLanguages` listesine bir satır ekleyin.
3. `AutoMotion.csproj` içindeki `SatelliteResourceLanguages` değerine dil kodunu ekleyin.

`LocalizationTests`, listedeki her dilin İngilizce ile aynı anahtarlara ve yer tutuculara sahip
olduğunu ve kodda kullanıcıya görünen sabit Türkçe metin kalmadığını otomatik olarak denetler.

### Kod kuralları

- Kullanıcıya görünen her metin `Loc.T("anahtar")` ile yazılır.
- Yeni davranışlar için birim testi eklenir; `dotnet test` geçmeden değişiklik birleştirilmez.
- Yayın çıktısı proje klasörünün içine yazılmaz.

## Kullanıcı verileri

Tümü `%AppData%\AutoMotion\` altında, yalnızca yerelde:

| Dosya | İçerik |
|---|---|
| `settings.json` | Tüm tercihler (sürümlü şema, atomik yazım; MQTT parolası yazılmaz) |
| `Saves\` | Kayıtlar ve otomatik kayıt |
| `error.log` | Hata günlüğü (5 MB'ta döndürülür) |
| `session.log` | Çıkış sebepleri ve 30 dakikada bir sağlık satırı (bellek, handle, thread) — uzun süreli çalışmada sızıntı takibi için |

## Proje yapısı

```
src/AutoMotion/
├── MainWindow.*.cs  # Ana pencere, sorumluluğa göre partial dosyalar: GameLoop, Rendering,
│                    # Input, Panels, World, Commands, Driving, Preferences, Tray, Interop, IoT, Capture, Health
├── Models/        # Araç, eşya, oyun verisi modelleri
├── Services/      # Kayıt, ayarlar, tema, ses, yerelleştirme, IoT, Steam
├── Expansions/    # Eklenti (mod) sistemi
├── Views/         # Pencereler ve diyaloglar
├── Utilities/     # Yardımcı sınıflar
└── Assets/        # Araç görselleri, fontlar, dil dosyaları
tests/AutoMotion.Tests/   # xUnit testleri
steam/                    # SteamPipe yükleme betiği ve şablonları
tools/                    # Kurulum aracı (installer) ve görsel yardımcıları
docs/                     # Gereksinimler, teknik raporlar ve README görselleri
```

Ayrıntılı mimari açıklaması için [docs/AutoMotion_Proje_Raporu.md](docs/AutoMotion_Proje_Raporu.md) dosyasına bakın.

## Lisans

[MIT](LICENSE) © Yağız Türkmen

Üçüncü taraf bileşenlerin (NAudio, MQTTnet, Steamworks.NET, Press Start 2P) lisansları:
[src/AutoMotion/THIRD_PARTY_NOTICES.txt](src/AutoMotion/THIRD_PARTY_NOTICES.txt)
