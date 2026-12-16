# AutoMotion — Gereksinim Analizi

**Güncelleme tarihi:** 16 Aralık 2026

**Doküman amacı:** AutoMotion'ın (Windows masaüstünde şeffaf katman olarak çalışan, fizik tabanlı araç
simülatörü; C#, .NET 9, WPF) gereksinimlerini ve her birinin bugünkü durumunu tek yerde toplamak. Bu
sürüm, PR #20 öncesini anlatan eski gereksinim belgesinin, araç mekanikleri analiz raporunun ve
PR #1-#46'nın yerini alır.

---

## 1. Amaç ve Kapsam

AutoMotion'ın çekirdek oyunu büyük ölçüde tamam; açık kalan işler yayın hazırlığı, belge güncelliği ve
bilinçli olarak ertelenmiş birkaç özellik.

- **Durum ölçütü:** Tamam = kodda var ve testlerle ya da PR ile doğrulanmış; Kısmen = altyapı var, bir
  parçası eksik; Eksik = kodda yok.
- **Sınır:** Durumlar kod, belgeler ve PR'lar okunarak verildi. Uygulama bu incelemede Windows'ta
  çalıştırılmadı.
- **Son sürüm:** 1.0.0, 6 Aralık 2026. PR #37-#46 bu sürümden sonra birleşti.

---

## 2. İşlevsel Gereksinimler

23 işlevsel gereksinimin 16'sı tamam, 6'sı kısmen var, 1'i eksik.

| # | Gereksinim | Durum | Not |
|---|---|---|---|
| F-01 | Fizik: yerçekimi, sönümlü sekme, sürükle-fırlat, kenar tırmanma, pencere üstünde sürüş | Tamam | Kenar fiziği #24, #28'de yumuşatıldı |
| F-02 | Araç yapay zekâsı: gezinme, kovalama, kaçma, Q-Learning ajanı | Tamam | `QLearningAgent` testli |
| F-03 | Rota çizme, hedef pini, çoklu seçim ve grup komutu | Tamam | #29 rota pini |
| F-04 | Uçuş ve kilit modu | Tamam | |
| F-05 | Sürüş: vites kutusu, devir saati, motor sesi, gerçek araç ölçüleri | Tamam | #41, #46 (1-8 vites tuşları) |
| F-06 | Sürüş detayları: fren lambası, egzoz dumanı, ağırlık aktarımı, yumuşak hız limiti | Tamam | Araç mekanikleri analiz raporu E bölümü |
| F-07 | Farlar, lamba konumları, korna, yakıt | Tamam | #39, #40 |
| F-08 | Dorse ve römork bağlama, tam hizalama | Tamam | #42 |
| F-09 | Ekonomi: para, kargo görevi, yükseltme, dekorasyon, boya | Tamam | #38 kargo düzeltmeleri |
| F-10 | Kayıt ve yükleme: atomik yazım, kayıt listesi, otomatik kayıt, kapalıyken geçen süre cezası | Tamam | |
| F-11 | Masaüstü pet davranışları: masaüstünde gezinme, ikonlardan kaçınma, pencere kapatma, dosya açma | Tamam | #12-#18 |
| F-12 | Bağlam tepkileri: tam ekranda gizlenme, IDE ve yazma hızı tepkisi, araçların selamlaşması | Tamam | #8-#10, #19 |
| F-13 | Arayüz: halka menü, Akıllı Dock, Kontrol Merkezi, kenar çekmecesi, Oyun HUD şeridi | Tamam | #43-#46 |
| F-14 | Kişiselleştirme: 11 tema, gece-gündüz, gerçek hava durumu, kendi araç görselini içe aktarma | Tamam | |
| F-15 | Yerelleştirme: Türkçe, İngilizce, Almanca, anlık dil değişimi | Tamam | Üç dil dosyası eşit uzunlukta |
| F-16 | Entegrasyon: sistem tepsisi, mini HUD, MQTT telemetrisi, Windows ile başlatma | Tamam | |
| F-17 | Eklentiler: Trafik, Ekonomi, Görev | Kısmen | Hava durumu hâlâ ana pencere kodunda, ayrı eklenti değil |
| F-18 | Steam entegrasyonu ve başarımlar | Kısmen | Köprü ve başarım çağrısı var; App ID hâlâ 480 (Valve'ın test kimliği) |
| F-19 | Zamanlanmış hatırlatıcılar | Kısmen | Yalnızca Pomodoro var; saate kurulan hatırlatma yok |
| F-20 | Araca özgü konuşma balonu diyalog havuzu | Kısmen | Bağlam tepkileri var; diyalog havuzu ertelenmişti |
| F-21 | Çoklu monitör | Kısmen | Sanal ekran geçişi var; her monitörün kendi görev çubuğu tabanı yok |
| F-22 | Paylaşım ve topluluk: ekran görüntüsü, GIF, mod paylaşımı | Kısmen | Ekran görüntüsü ve GIF kaydı var; mod indirme ve paylaşma yok |
| F-23 | Dönüşte yumuşak yön geçişi | Eksik | Görsel bozulma riski yüzünden bilinçli ertelendi |

---

## 3. İşlevsel Olmayan Gereksinimler

Teknik temel sağlam; eksikler yayın ve repo temizliği tarafında toplanıyor. 11 gereksinimin 7'si tamam,
2'si kısmen var, 2'si eksik.

| # | Gereksinim | Durum | Not |
|---|---|---|---|
| NF-01 | Windows 10/11 x64, .NET kurulumu gerektirmeyen paket | Tamam | Self-contained, win-x64 |
| NF-02 | Tek tıkla kurulum | Tamam | `AutoMotionKurulum.exe`, sürüme otomatik ekleniyor (#31-#34) |
| NF-03 | Otomatik test ve sürekli entegrasyon | Tamam | xUnit, her PR'da Windows'ta derleme ve test |
| NF-04 | Performans: boşta düşük işlemci kullanımı | Tamam | 5 dakika hareketsizlikte 60'tan yaklaşık 15 kareye iner |
| NF-05 | Kayıt dosyalarının bozulmaması | Tamam | Diske zorlanmış atomik yazım |
| NF-06 | Erişilebilirlik etiketleri | Kısmen | 49 ikon düğmesi etiketli; #43-#46 ile gelen yeni arayüz parçaları kontrol edilmedi |
| NF-07 | Lisans ve üçüncü taraf bildirimleri | Tamam | MIT, `THIRD_PARTY_NOTICES` |
| NF-08 | Steam'e yayın | Kısmen | Yükleme betiği hazır; gerçek App ID alınmadı |
| NF-09 | Sürüm yönetimi | Eksik | 1.0.0'dan sonra birleşen 10 PR yeni bir sürümle yayınlanmadı |
| NF-10 | Belge güncelliği | Tamam | Bu belge 16 Aralık 2026'da PR #1-#46'yı kapsayacak şekilde güncellendi |
| NF-11 | Hiçbir çıktıda yapay zekâ aracı adının geçmemesi | Eksik | PR açıklamalarında araç altbilgisi duruyor; ayrıntı 5. bölümde |

---

## 4. Durum Özeti

| Grup | Toplam | Tamam | Kısmen | Eksik |
|---|---|---|---|---|
| İşlevsel | 23 | 16 | 6 | 1 |
| İşlevsel olmayan | 11 | 7 | 2 | 2 |
| **Toplam** | **34** | **23** | **8** | **3** |

---

## 5. Önceliklendirilmiş Eksikler

İlk iki iş kod yazmadan yapılabilir ve projenin dışarıdan görünen yüzünü düzeltir.

| Öncelik | Eksik | Neden önemli | Önerilen adım |
|---|---|---|---|
| 1 | Yapay zekâ aracı adının temizlenmesi (NF-11) | Her çıktıdan bu ad çıkarılmalı | PR açıklamalarındaki altbilgiyi sil (PR #35 otomatik altbilgiyi kapatmıştı ama #37'den sonra yeniden eklendi). Ayrıca repoda izlenen aracın gizli ayar klasörü, `docs/AutoMotion_Proje_Raporu.md` 3. satırdaki yerel klasör yolu ve araç görsellerinin PNG meta verisi aynı adı içeriyor |
| 2 | Yeni sürüm (NF-09) | Kurulum aracı 1.0.0'ı indiriyor; vites kutusu, farlar, dorse ve yeni arayüz kullanıcılara ulaşmadı | 1.1.0 sürümünü yayınla |
| 3 | Gerçek Steam App ID (F-18, NF-08) | 480 Valve'ın test kimliği; bununla mağazaya çıkılamaz | Steamworks'ten App ID al, `steam_appid.txt` ve `SteamService`'e yaz |
| 4 | Yeni arayüzde erişilebilirlik etiketleri (NF-06) | Halka menü, Dock, Kontrol Merkezi ve HUD sonradan geldi | Etiketleri kontrol et, eksikleri ekle |
| 5 | Hava durumunun ayrı eklentiye taşınması (F-17) | Eklenti mimarisi tutarlı olur | `MainWindow.Weather` kodunu bir `Expansion` sınıfına taşı |
| 6 | Saatli hatırlatıcılar (F-19) | Pomodoro dışında zamanlanmış uyarı yok | Saat kurulan hatırlatma ekle |
| 7 | Araca özgü diyalog havuzu (F-20) | Konuşma balonları tekdüze kalıyor | Araç tipine göre cümle havuzu yaz |
| 8 | Monitöre özel davranış (F-21) | Farklı görev çubuğu yüksekliklerinde araç tabanı kayabilir | Her monitörün çalışma alanını ayrı hesapla |
| 9 | Mod paylaşımı ve dönüşte yumuşak geçiş (F-22, F-23) | Düşük etki, yüksek iş | Ertele |

---

## 6. Mimari Notlar

- Proje **self-contained WPF (.NET 9, win-x64)** olarak `dotnet publish` ile tek klasöre yayınlanıyor
  (`PublishSingleFile=false`). Single-file paketleme `DllNotFoundException` verdiği için klasör bazlı
  yayın tercih edildi; bu karar korunmalı.
- Araçlar PNG görsellerle çiziliyor (`src/AutoMotion/Assets/Vehicles`: otobüs, otomobil, motosiklet,
  traktör, dorse, kamyon). Kullanıcı kendi araç görselini de içe aktarabiliyor (F-14).
- Ana pencere kodu konulara göre `MainWindow.*.cs` kısmi sınıf dosyalarına bölünmüş durumda
  (ör. `Gearbox`, `Weather`, `RadialMenu`, `SmartDock`, `GameHud`).
- Davranış kuralları (fizik, sekme, gizlenme, sürükleme) VPet-Simulator'dan esinlenmiştir; VPet'in sprite
  motoru port edilmemiştir.

---

## 7. Bilinçli Olarak Ertelenen Maddeler

| # | Madde | Gerekçe |
|---|---|---|
| E-01 | Dönüşte yumuşak yön geçişi (F-23) | Görsel bozulma riski |
| E-02 | Mod indirme ve paylaşma (F-22) | Düşük etki, yüksek iş |
| E-03 | Araca özgü diyalog havuzu (F-20) | Bağlam tepkileri şimdilik yeterli görüldü |

---

*Bu doküman `docs/REQUIREMENTS.md` olarak saklanmaktadır; yeni özellik eklendikçe ilgili tablo satırının
"Durum" sütunu güncellenmelidir.*

Yağız
