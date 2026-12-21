<div align="center">

<img src="src/AutoMotion/Assets/logo.png" alt="AutoMotion" width="140" />

# AutoMotion

**Masaüstünde yaşayan minyatür araçlar. Windows için şeffaf, fizik tabanlı bir "desktop pet" simülatörü.**

[![Sürüm](https://img.shields.io/github/v/release/yagizturkmen-ceng/automotion?label=s%C3%BCr%C3%BCm)](https://github.com/yagizturkmen-ceng/automotion/releases/latest)
[![CI](https://github.com/yagizturkmen-ceng/automotion/actions/workflows/ci.yml/badge.svg)](https://github.com/yagizturkmen-ceng/automotion/actions/workflows/ci.yml)
![.NET](https://img.shields.io/badge/.NET-9.0-512BD4?logo=dotnet&logoColor=white)
![WPF](https://img.shields.io/badge/UI-WPF-0C54C2)
![Platform](https://img.shields.io/badge/platform-Windows%2010%2F11%20x64-0078D6)
![License](https://img.shields.io/badge/license-MIT-blue)

<br>

<img src="docs/images/filo.png" alt="AutoMotion araç filosu" width="720" />

</div>

---

## İçindekiler

- [Hakkında](#hakkında)
- [Ekran görüntüleri](#ekran-görüntüleri)
- [Özellikler](#özellikler)
- [Kurulum](#kurulum)
- [Kullanım](#kullanım)
- [Araç paketleri](#araç-paketleri)
- [Dış eklentiler](#dış-eklentiler)
- [Geliştirme](#geliştirme)
- [Kullanıcı verileri](#kullanıcı-verileri)
- [Proje yapısı](#proje-yapısı)
- [Lisans](#lisans)

## Hakkında

AutoMotion, ekranınızda serbestçe dolaşan, yerçekimine tabi, sürüklenip fırlatılabilen araçlar
(otomobil, kamyon, otobüs, motosiklet, traktör, helikopter ve daha fazlası) ekleyen bir masaüstü
uygulamasıdır. *VPet-Simulator*, *Desktop Goose* ve *Shimeji* gibi masaüstü arkadaşı uygulamalarından
esinlenmiştir; evcil hayvan yerine araç simüle eder.

Araçlar kendi başına gezinir, yakıt tüketir, kirlenir, hasar alır, kargo teslim edip para kazanır;
ekranın bütün kenarlarında (tavan dahil) ve odaktaki pencerenin üstünde dolaşabilir. Pencereleri
çekip sallayabilir, masaüstü simgelerini açabilir, müziği ve sistemi araçla yönetebilirsiniz. İstenirse klavyeyle vitesli olarak
sürülür. Uygulama şeffaf bir katman olarak çalışır; siz masaüstünüzü kullanmaya devam ederken arka
planda yaşar, tam ekran bir oyun ya da sunum açıldığında kendini gizler.

Güncel sürüm **1.8.0**.

**Öne çıkanlar**

- Gerçek fizik: yerçekimi, sürükle-fırlat, duvara yavaşça tırmanma, kavisli köşe rampaları, tavanda gezinme
- Klavyeyle ya da kumandayla sürüş: elle, sıralı veya otomatik vites, gerçekçi ivmelenme, hararet ve araca göre motor sesi
- Bilgisayar etkileşimi: araçla pencereleri yönetme, uygulama açma, müzik, dosya ve sistem işleri
- Dört arayüz düzeni, halka menü, çift kadranlı gösterge ve sürerken yüzen gösterge paneli
- Ekonomi ve görev döngüsü: kargo teslimatı, para, yükseltmeler, dorse ve ekipman
- Paylaşılabilir araç paketleri ve uygulama içi paket düzenleyicisi
- 11 tema, 12 renk paleti, 4K araç görselleri, gece-gündüz döngüsü; Türkçe, İngilizce ve Almanca arayüz

## Ekran görüntüleri

<p align="center">
  <img src="docs/images/arac-cubugu.png" alt="Üst araç çubuğu" width="820" />
  <br><sub>Üst araç çubuğu: araç ekleme, kayıt, ses, tema ve panel kısayolları</sub>
</p>

<table>
  <tr>
    <td align="center" width="30%"><img src="docs/images/panel.png" alt="Kontrol paneli" /><br><sub>Kontrol paneli</sub></td>
    <td align="center"><img src="docs/images/arac-galerisi.png" alt="Araç ve ekipman galerisi" /><br><sub>Araç ve ekipman galerisi</sub></td>
  </tr>
</table>

<p align="center">
  <img src="docs/images/araclar.png" alt="AutoMotion araçları" width="720" />
  <br><sub>Araçlardan bir bölümü (görseller <code>src/AutoMotion/Assets/Vehicles/</code> altında)</sub>
</p>

## Özellikler

| Alan | Neler var |
|---|---|
| **Fizik** | Yerçekimi ve sönümlü sekme, sürükle-fırlat, aktif pencere üzerinde sürüş, uçuş modu, dorse ve römork bağlama. Kara araçları kenara çarpıp sekmez; duvara yavaşça tırmanır, köşelerde kavisli rampadan geçer ve tavan dahil bütün kenarlarda dolaşır |
| **Sürüş** | WASD, ok tuşları ya da kumandayla sürüş; H düzenli elle, sıralı veya otomatik vites (Z), yumuşak vites geçişi ve gerçekçi ivmelenme, geri viteste yönü koruma, ticari araçlarda ve ambulansta geri vites uyarı sesi, araç türüne göre motor sesi |
| **Yapay zekâ** | Gezinme, kovalama ve kaçma durumları; Q-Learning ajanı; Shift ile rota çizme ve hedef pini; çoklu seçim ve grup komutu |
| **Masaüstü** | Masaüstü modu (araçlar ikonların arasında dolaşır, üstlerinden geçmez), araçla masaüstü simgesi açma (betikler hiç açılmaz, uygulamalar ilk seferde sorulur), tam ekranda otomatik gizlenme, isteğe bağlı masaüstü şakaları |
| **Bilgisayar etkileşimi** | Halka menüdeki Bilgisayar dilimi ve sekmeli Bilgisayar merkezi. Pencereler: küçült, kapla, yasla, it, halatla çek, salla, öne getir, masaüstünü göster ve geri getir. Uygulamalar ve hızlı eylemler; Medya (çal, şarkı değiştir, ses); Dosyalar (taşı, kopyala, Geri Dönüşüm Kutusu); Sistem (ekran görüntüsü, kilit, uyku, kapat). Kapatma gibi geri alınamaz işler her zaman sorar, kalıcı silme yoktur; korunan uygulamalara ve yönetici pencerelerine dokunulmaz |
| **Oyuncaklar** | Masaüstüne top ve trafik konisi fırlatma; yakındaki araçlar peşinden gidip çarptıkça oyuncak sekerek kaçar |
| **Oyun döngüsü** | Yakıt, kirlenme, hasar ve onarım; motor hararet yapar ve aşırı ısınınca güç düşer; kargo teslimat görevleri; yağmur ve gece-gündüz döngüsü |
| **Trafik** | Gezinen araçlar öndeki araca takip mesafesi bırakır, kırmızı ve sarıda durma çizgisinde kuyruk olur, yavaş aracı sollar |
| **Ekonomi** | Para sistemi, kalıcı yükseltmeler (hız, hızlanma, verimlilik, dayanıklılık), dekorasyonlar, dorse ve ekipman |
| **Günlük görevler** | Her gün 3 görev (yol, kazanç, yıkama, tamir, buluşma); biten görevler para verir, hepsi bitince art arda gün serisine göre ek ödül |
| **Arayüz** | Dört düzen: klasik (simge çubuğu ve sekmeli panel), Akıllı Dock, Kontrol Merkezi, Kenar çekmecesi. Araca sağ tıkla açılan halka menü; hız, devir, vites, yakıt ve sağlığı gösteren oyun HUD'u; hız ve devir kadranlı vites paneli, hararet ve yakıt çubukları. "Sadece araçlar" modunda sürerken sürüklenebilen yüzen gösterge paneli. Taşan üst çubukta yatay kaydırma |
| **Davranış profilleri** | Sakin, Günlük ve Oyuncu: ses, efektler, kirlenme ve yakıt tüketimini tek tıkla birlikte ayarlar |
| **Erişilebilirlik** | "Hareketi azalt" ayarı: sekme, sarsıntı, titreme ve far parlamalarını kısar; fizik ve sürüş aynı kalır |
| **Kişiselleştirme** | 11 tema ve aralarında yumuşak geçiş; "Arayüzü kişiselleştir" penceresinde 12 hazır palet, renk rolleri, köşe, kenarlık, yazı tipi, panel boyutu ve paylaşım kodu; 4K netlikte araç görselleri, araç boyama, kendi araç görselini içe aktarma (otomatik arka plan temizleme), ölçeklenebilir ve piksel keskin panel arayüzü |
| **Araç paketleri** | Paylaşılabilir `pack.json` ya da `.zip` araç paketleri ve uygulama içinden paket hazırlayan düzenleyici ([ayrıntılar](#araç-paketleri)) |
| **Eklentiler** | `Expansion` tabanlı mod mimarisi; Trafik, Ekonomi ve Görev eklentileri hazır gelir; isteğe bağlı dış DLL eklentileri ([ayrıntılar](#dış-eklentiler)) |
| **Kalıcılık** | JSON kayıt sistemi (diske zorlanmış atomik yazım), ayarlanabilir otomatik kayıt, kayıt yönetim ekranı |
| **Müzik** | Çalan müziğin vuruşlarında araçlar zıplar ve farlarını yakar; şarkı değişince pankartlı araç şarkının adını gösterir (Spotify, tarayıcı, Medya Oynatıcı) |
| **Entegrasyon** | Uygulama temasına uyan tepsi menüsü (Tam arayüz / Sadece araçlar, masaüstü modu, arayüz düzeni), mini HUD widget'ı, MQTT ile IoT filo telemetrisi (Home Assistant / Mosquitto), Steamworks, komut satırı |
| **Güncelleme** | Açılışta GitHub Releases üzerinden yeni sürüm denetimi (kapatılabilir) ve elle denetleme düğmesi |
| **Hatırlatmalar** | Ayarlar'dan saat ve mesaj yazılır; saati gelince pankartlı araç mesajı ekrandan geçirir. Tek seferlik ya da her gün |
| **Yerelleştirme** | Türkçe, İngilizce ve Almanca arayüz, anlık dil değişimi |

## Kurulum

### Gereksinimler

| Amaç | Gerekli |
|---|---|
| Çalıştırma | Windows 10 (1809 ve sonrası) veya 11, x64 (paket .NET çalışma zamanını içinde taşır, ayrıca kurulum gerekmez) |
| Geliştirme | [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0), Visual Studio 2022 (17.12+) veya Rider |
| Steam'e yükleme (isteğe bağlı) | [SteamCMD](https://developer.valvesoftware.com/wiki/SteamCMD) |

### Kurulum aracıyla (önerilen)

[**AutoMotionKurulum.exe**](https://github.com/yagizturkmen-ceng/automotion/releases/latest/download/AutoMotionKurulum.exe)
dosyasını indirip çift tıklayın. Kurulum aracı en son sürümü indirir, `%LocalAppData%\Programs\AutoMotion`
klasörüne açar, Masaüstü ve Başlat menüsü kısayollarını oluşturur.

### Taşınabilir zip

[Releases sayfasından](https://github.com/yagizturkmen-ceng/automotion/releases/latest)
`AutoMotion-win-x64.zip` dosyasını indirip bir klasöre açın ve `AutoMotion.exe` dosyasını çalıştırın.

Yeni sürüm çıktığında uygulama açılışta haber verir. Bu denetim Ayarlar'dan kapatılabilir.

### Kaynak koddan çalıştırma

```bash
git clone https://github.com/yagizturkmen-ceng/automotion.git
cd automotion
dotnet run --project src/AutoMotion
```

## Kullanım

### Fare

| Eylem | Sonuç |
|---|---|
| **Sürükle-bırak** | Aracı tutup fırlatır |
| **Araca sağ tık** | Halka menüyü açar (kilit, uçuş, dorse, yakıt, tamir, eşya, sür, sil, Bilgisayar) |
| **Shift + sürükle** | Rota çizer, hedef pini otomatik görünür |
| **Shift + tık / alan seçimi** | Birden fazla aracı seçip birlikte yönlendirir |
| **Tepsi simgesi** | Paneli açar/kapatır; sağ tıkla mod, masaüstü modu ve arayüz düzeni seçilir, hızlıca araç eklenir |

Arayüz düzeni, davranış profili, "Hareketi azalt", masaüstü şakaları ve dış eklentiler Ayarlar
bölümünden seçilir.

### Klavye kısayolları

Tek tuşlu kısayollar ayarlardan topluca kapatılabilir; bir metin kutusuna yazarken çalışmazlar.

| Tuş | Sonuç |
|---|---|
| `R` | Araç ve ekipman galerisini açar |
| `1` - `8` | Seçili araçta halka menü işlemleri: kilit, uç, dorse, yakıt, tamir, eşya, sür, sil |
| `Boşluk` | Seçili aracı sürmeye başlar |
| `Ctrl+S` / `L` | Kaydeder / kayıt yükler |
| `F` / `H` | Yakıt / tamir kiti satın alır |
| `Q` | Seçili aracı imlecin olduğu yere çağırır |
| `E` | Eklentiler |
| `T` / `M` | Tema değiştirir / sesi açıp kapatır |
| `V` / `K` / `B` / `A` | Uçuş / kilit / öğrenen yapay zekâ / otomatik hareket |
| `G` | Tüm arayüzü gizler veya gösterir |
| `P` (basılı) | İmleç "Dur" işaretine döner, yakındaki araçlar fren yapar |
| `W` (basılı) | Yıkama: fareyi aracın üstünde gezdirince kir azalır |
| `C` | Tüm araçları siler (onay sorar) |
| `Delete` | Seçili aracı siler |

### Genel kısayollar

Uygulama arka plandayken ya da gizliyken de çalışır; Ayarlar > Görünüm altındaki "Genel kısayollar" ile kapatılabilir.

| Tuş | Sonuç |
|---|---|
| `Ctrl+Alt+G` | Uygulamayı gizler veya gösterir |
| `Ctrl+Alt+Q` | Seçili aracı imlecin olduğu yere çağırır |
| `Ctrl+Alt+H` | Korna çalar |
| `Ctrl+Alt+P` | Araçları duraklatır veya devam ettirir |

### Sürüş modu

Sürüş açıkken klavye yalnızca aracı kontrol eder.

| Tuş | Sonuç |
|---|---|
| `W A S D` / ok tuşları | Gaz, fren ve yön |
| `0` - `9` | Vitese doğrudan geçer (`0` boş) |
| `Q` / `E` | Bir vites aşağı / yukarı (sıralı) |
| `R` | Geri vites (otomatikte araç dururken `S` de geri vitese geçirir) |
| `Z` | Elle / otomatik vites arasında geçer |
| `X` | Düşük/yüksek vites aralığı (destekleyen araçlarda) |
| `H` | Korna |
| `T` | Zamana karşı turu başlatır / bitirir: başlangıç çizgisinden uzaklaşıp geri dönünce tur biter, en iyi turu yarı saydam hayalet araç tekrar sürer |
| `Tab` | Sıradaki araca geçer |
| `Boşluk` / `Esc` | Sürüşü bırakır |

### Oyun kumandası

Xbox ya da başka bir XInput kumandası takılıysa sürüş kumandayla da yapılır (Ayarlar > Görünüm > "Oyun kumandası" ile kapatılabilir). Sürülen araç hasar alınca kumanda kısa süre titrer.

| Düğme | Sonuç |
|---|---|
| Sağ / sol tetik | Gaz / fren ve geri |
| Sol çubuk, yön tuşları | Yön (uçan araçlarda yükselip alçalma) |
| `RB` / `LB` | Bir vites yukarı / aşağı |
| `A` | Korna |
| `Y` | Geri vites |
| `X` | Düşük/yüksek vites aralığı |
| `Back` | Sıradaki araca geçer |
| `Start` | Seçili aracı sürmeye başlar / bırakır |
| `B` | Sürüşü bırakır |

### Kapatma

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

## Araç paketleri

Kendi aracınızı tek bir klasör ya da `.zip` olarak paylaşabilirsiniz. Paket bir `pack.json` ile gövde,
isteğe bağlı tekerlek ve ön parça PNG dosyalarından oluşur.

- **Araç Paketi Ekle**: `pack.json` ya da `.zip` seçilir, paket doğrulanır, `%AppData%\AutoMotion\VehiclePacks\`
  altına kurulur ve araç ekrana çıkar.
- **Araç Paketi Hazırla**: Düzenleyicide gövde görseli seçilir, tekerlek merkezlerine tıklanır, ad, tür ve
  isteğe bağlı gerçek ölçüler girilir. Paket doğrudan oyuna kurulur ya da `.zip` olarak kaydedilir.

Biçimin tamamı ve alan kuralları: [docs/arac-paketi.md](docs/arac-paketi.md)

**Steam** desteği (başarımlar, Atölye) kodda hazırdır ama şu an **kapalıdır**: Steam App ID henüz
alınmadı (`SteamService.AppId = 0`). App ID bu sabite yazılıp Atölye iş ortağı panelinde açılana kadar
etkin olmaz; yükleme düğmesi de o zaman arayüze eklenecek.

## Dış eklentiler

Hazır gelen eklentilerin yanında, `Expansion` sınıfından türeyen ve parametresiz public kurucusu olan
sınıflar içeren DLL'ler eklenti olarak yüklenebilir.

1. Ayarlar'da **Dış eklentiler (DLL)** seçeneğini açın (varsayılan kapalı).
2. DLL dosyalarını `%AppData%\AutoMotion\Plugins\` klasörüne koyun (ayarlardaki **Eklenti klasörü** düğmesi bu klasörü açar).
3. Uygulama yüklenecek DLL'leri listeleyip onay ister; yüklenen eklentiler Eklenti sekmesinden açılır.

Dış eklentiler AutoMotion ile aynı yetkiyle kod çalıştırır; yalnızca güvendiğiniz kaynaklardan kullanın.
Bozuk bir DLL ya da hata veren bir eklenti uygulamayı durdurmaz, yalnızca o eklenti kapatılır.

## Geliştirme

### Derleme ve test

```bash
dotnet build
dotnet test
```

Testler xUnit ile yazılmıştır ve `tests/AutoMotion.Tests` altındadır. `main` dalına açılan her PR'da
GitHub Actions (`.github/workflows/ci.yml`) Windows üzerinde derleme ve testleri çalıştırır.

### Dağıtım paketi

Self-contained ve win-x64 ayarları `AutoMotion.csproj` içinde sabittir; ek bayrak gerekmez:

```bash
dotnet publish src/AutoMotion -c Release
# çıktı: src/AutoMotion/bin/Release/net9.0-windows10.0.19041.0/win-x64/publish/
```

Sürüm numarası yalnızca `AutoMotion.csproj` içindeki `<Version>` değerinden okunur; kurulum aracı ve
güncelleme denetimi de bunu kullanır. Yayın dosyaları (`AutoMotion-win-x64.zip`, `AutoMotionKurulum.exe`)
`.github/workflows` altındaki kurulum iş akışlarıyla üretilir.

### Steam'e yükleme

```powershell
.\steam\yayinla.ps1 -SadeceDerle                  # derle ve paketi denetle, yükleme yok
.\steam\yayinla.ps1 -SteamUser <steam_kullanici>  # derle, denetle ve Steam'e yükle
```

Betik yüklemeden önce paketi denetler: `steam_appid.txt` ve `.pdb` bulunmamalı, lisans bildirimleri
ve dil dosyaları bulunmalı, `steam_api64.dll` eksikse uyarı verilir. App ID `SteamService.AppId`'den
okunur; henüz alınmadıysa (0) betik yalnızca `-SadeceDerle` ile çalışır. Parolayı SteamCMD kendisi sorar. Yükleme
canlıya **alınmaz**; yayına alma Steamworks panelinden elle yapılır.

### Yeni dil eklemek

1. `src/AutoMotion/Assets/Lang/en.json` dosyasını `<kod>.json` olarak kopyalayıp çevirin.
2. `Services/Localization.cs` içindeki `SupportedLanguages` listesine bir satır ekleyin.
3. `AutoMotion.csproj` içindeki `SatelliteResourceLanguages` değerine dil kodunu ekleyin.

`LocalizationTests`, listedeki her dilin İngilizce ile aynı anahtarlara ve yer tutuculara sahip
olduğunu ve kodda kullanıcıya görünen sabit Türkçe metin kalmadığını otomatik olarak denetler.

### Kod kuralları

- Kullanıcıya görünen her metin `Loc.T("anahtar")` ile yazılır ve üç dil dosyasına birden eklenir.
- Oyun kuralları `Models/` altında Win32'den bağımsız, test edilebilir sınıflarda tutulur.
- Yeni davranışlar için birim testi eklenir; `dotnet test` geçmeden değişiklik birleştirilmez.
- Yayın çıktısı proje klasörünün içine yazılmaz.

## Kullanıcı verileri

Tümü `%AppData%\AutoMotion\` altında, yalnızca yerelde:

| Dosya / klasör | İçerik |
|---|---|
| `settings.json` | Tüm tercihler (sürümlü şema, atomik yazım; MQTT parolası yazılmaz) |
| `Saves\` | Kayıtlar ve otomatik kayıt |
| `VehiclePacks\` | Kurulan araç paketleri |
| `Plugins\` | Dış eklenti DLL'leri |
| `error.log` | Hata günlüğü (5 MB'ta döndürülür) |
| `session.log` | Çıkış sebepleri ve 30 dakikada bir sağlık satırı (bellek, handle, thread); uzun süreli çalışmada sızıntı takibi için |

Masaüstü şakaları seçtiğiniz görsel klasörünü yalnızca okur; hiçbir dosya taşınmaz, değiştirilmez
ya da silinmez. Yazma hızı tepkileri yalnızca tuş vuruşlarının zamanını sayar, hangi tuşa basıldığını
kaydetmez.

## Proje yapısı

```
src/AutoMotion/
├── MainWindow.*.cs  # Ana pencere, sorumluluğa göre partial dosyalar (GameLoop, Rendering, Input,
│                    # Driving, Gearbox, GameHud, RadialMenu, SmartDock, Toys, VehiclePacks, Plugins...)
├── Models/          # Araç modelleri, oyun kuralları ve saf mantık sınıfları (testli)
├── Services/        # Kayıt, ayarlar, tema, ses, yerelleştirme, güncelleme, eklenti, araç paketi, IoT, Steam
├── Expansions/      # Hazır gelen eklentiler
├── Views/           # Pencereler ve diyaloglar
├── Utilities/       # Yardımcı sınıflar
└── Assets/          # Araç görselleri, fontlar, dil dosyaları
tests/AutoMotion.Tests/   # xUnit testleri
steam/                    # SteamPipe yükleme betiği ve şablonları
tools/                    # Kurulum aracı (installer) ve araç görseli yardımcıları
docs/                     # Gereksinimler, araç paketi biçimi, teknik raporlar ve README görselleri
```

Ayrıntılı mimari açıklaması için [docs/AutoMotion_Proje_Raporu.md](docs/AutoMotion_Proje_Raporu.md),
gereksinimler için [docs/REQUIREMENTS.md](docs/REQUIREMENTS.md) dosyasına bakın.

## Lisans

[MIT](LICENSE) © Yağız Türkmen

Üçüncü taraf bileşenlerin (NAudio, MQTTnet, Steamworks.NET, Press Start 2P) lisansları:
[src/AutoMotion/THIRD_PARTY_NOTICES.txt](src/AutoMotion/THIRD_PARTY_NOTICES.txt)
