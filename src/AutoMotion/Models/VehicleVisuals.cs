using System.Collections.Generic;

namespace AutoMotion.Models
{
    /// <summary>Bir tekerleğin görsel üzerindeki konumu (resmin genişlik/yükseklik oranına göre kesir)</summary>
    public readonly struct WheelSpec
    {
        public double CxFrac { get; }
        public double CyFrac { get; }
        public double RFrac { get; }
        /// <summary>Yatay basıklık (1 = tam daire). Çizimde açıdan görünen, hafif elips tekerlekler
        /// için: tekerlek görseli daire olarak döner, sonra yatayda bu oranla basılır.</summary>
        public double ScaleX { get; }

        public WheelSpec(double cxFrac, double cyFrac, double rFrac, double scaleX = 1.0)
        {
            CxFrac = cxFrac;
            CyFrac = cyFrac;
            RFrac = rFrac;
            ScaleX = scaleX;
        }
    }

    /// <summary>Gerçek marka görseliyle çizilen bir araç varyantının tüm görsel meta verisi</summary>
    public class VehicleVisual
    {
        public string Type { get; init; } = "";
        public string Brand { get; init; } = "";
        /// <summary>Yerleşik varyantların çeviri anahtarı (ör. "vehicle.model.car.sedan"). Kullanıcının
        /// içe aktardığı özel görsellerde boştur - onların adı kullanıcının kendi yazdığı metindir.</summary>
        public string LabelKey { get; init; } = "";

        private readonly string label = "";
        public string Label
        {
            get => string.IsNullOrEmpty(LabelKey) ? label : Services.Loc.TOrDefault(LabelKey, label);
            init => label = value ?? "";
        }

        public string ImagePath { get; init; } = "";
        public double AspectRatio { get; init; } // genişlik / yükseklik
        public WheelSpec[] Wheels { get; init; } = System.Array.Empty<WheelSpec>();

        /// <summary>Sadece dorse/römork görselleri için: normalde çeki oku görselin SOL tarafındadır
        /// (bkz. Register). Bazı kaynak fotoğraflar ayna metnini okunaklı tutmak için ters (sağdan
        /// sola değil soldan sağa) alınmış olabilir - bu durumda çeki oku görselin SAĞ tarafına
        /// düşer; bu bayrak MainWindow'daki aynalama yönünü buna göre tersine çevirir.</summary>
        public bool HitchOnRight { get; init; }

        /// <summary>Her tekerleğin ayrı dışa aktarılmış görseli (Wheels ile aynı sırada). Boşsa ya da
        /// dosya yüklenemezse tekerlek eski yöntemle gövde görselinden kesilerek çizilir.</summary>
        public string[] WheelImages { get; init; } = System.Array.Empty<string>();

        /// <summary>Tekerleklerin üstüne çizilen sabit ön katman (boşsa yok).</summary>
        public string ForegroundImage { get; init; } = "";

        public static string[] WheelImagesFor(string imagePath, int count)
        {
            if (string.IsNullOrEmpty(imagePath) || !imagePath.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase))
                return System.Array.Empty<string>();
            string stem = imagePath[..^4];
            var result = new string[count];
            for (int i = 0; i < count; i++) result[i] = $"{stem}_w{i}.png";
            return result;
        }
    }

    /// <summary>
    /// "Araç Listesi" klasöründen entegre edilen gerçek marka görsellerinin kataloğu.
    /// Her görsel arkaplanı temizlenmiş, sıkı kırpılmış PNG olarak Assets/Vehicles altında saklanır.
    /// </summary>
    public static class VehicleVisuals
    {
        private static readonly Dictionary<string, VehicleVisual> _catalog = new();
        private static readonly Dictionary<string, List<string>> _brandsByType = new();

        static VehicleVisuals()
        {
            // Görseller özgün çizimlerin vektörleştirilmiş, 2 kat çözünürlüklü sürümleridir (bkz.
            // tools/vehicle-art). Tekerlek konumları görsellerdeki lastik çemberinden otomatik ölçülür;
            // aynı aks çiftinde ortak yarıçap ve ortak zemin çizgisi uygulanır (traktör hariç: ön/arka
            // lastik gerçekte farklı boyutta). Her tekerlek ayrıca "<görsel>_w<i>.png" olarak ayrı
            // dışa aktarılır ve ayrı katman olarak döner; tekerleğin önünde kalan parçalar (motosiklet
            // egzozu, çatal, traktör çamurluğu) "<görsel>_fg.png" ön katmanında sabit durur.
            Register("car", "sedan", "Sedan", 380.0 / 134.0,
                new WheelSpec(0.1909, 0.7513, 0.2117), new WheelSpec(0.7840, 0.7513, 0.2117));
            Register("car", "sport", "Spor Sedan", 401.0 / 141.0,
                new WheelSpec(0.1735, 0.7556, 0.2081), new WheelSpec(0.7746, 0.7556, 0.2081));
            Register("car", "luxury", "Lüks Sedan", 394.0 / 145.0,
                new WheelSpec(0.1774, 0.7563, 0.2022), new WheelSpec(0.7771, 0.7546, 0.2022));
            Register("truck", "hauler", "Uzun Yol Çekicisi", 365.0 / 248.0,
                new WheelSpec(0.2484, 0.8525, 0.1264), new WheelSpec(0.8463, 0.8447, 0.1264));
            Register("truck", "rig", "Ağır Vasıta Çekici", 347.0 / 246.0,
                new WheelSpec(0.2547, 0.8597, 0.1205), new WheelSpec(0.8575, 0.8606, 0.1181));
            Register("truck", "freight", "Yük Çekicisi", 343.0 / 250.0,
                new WheelSpec(0.2448, 0.8556, 0.1225), new WheelSpec(0.8531, 0.8581, 0.1200));
            Register("motorcycle", "sport", "Spor Motosiklet", 314.0 / 247.0,
                new WheelSpec(0.1523, 0.7991, 0.1848), new WheelSpec(0.8232, 0.7912, 0.1885));
            Register("motorcycle", "race", "Yarış Motosikleti", 326.0 / 257.0,
                new WheelSpec(0.1513, 0.7973, 0.1856), new WheelSpec(0.8343, 0.7826, 0.1950));
            Register("bus", "coach", "Tur Otobüsü", 410.0 / 179.0,
                new WheelSpec(0.2966, 0.8425, 0.1284), new WheelSpec(0.7263, 0.8475, 0.1284));
            Register("bus", "intercity", "Şehirlerarası Otobüs", 403.0 / 170.0,
                new WheelSpec(0.2667, 0.8366, 0.1264), new WheelSpec(0.7153, 0.8329, 0.1289));
            Register("bus", "midi", "Midibüs", 404.0 / 157.0,
                new WheelSpec(0.2420, 0.8312, 0.1328), new WheelSpec(0.7278, 0.8312, 0.1328));
            // Figma'da üretilen ek araçlar (aynı çizim tarzı, tekerlekler ayrı katman).
            Register("car", "pickup", "Pikap", 800.0 / 281.0,
                new WheelSpec(0.1595, 0.7582, 0.2237), new WheelSpec(0.7597, 0.7626, 0.2237));
            Register("car", "ambulance", "Ambulans", 800.0 / 366.0,
                new WheelSpec(0.1525, 0.8382, 0.1512), new WheelSpec(0.7901, 0.8375, 0.1512));
            Register("truck", "firetruck", "İtfaiye", 960.0 / 393.0,
                new WheelSpec(0.1888, 0.8262, 0.1671), new WheelSpec(0.8058, 0.8239, 0.1671));
            Register("truck", "crane", "Mobil Vinç", 980.0 / 361.0,
                new WheelSpec(0.3474, 0.7970, 0.1940), new WheelSpec(0.6364, 0.7961, 0.1940), new WheelSpec(0.7933, 0.7961, 0.1940));
            Register("bus", "camper", "Karavan", 860.0 / 352.0,
                new WheelSpec(0.1115, 0.8637, 0.1301), new WheelSpec(0.7477, 0.8629, 0.1301));
            Register("tractor", "dozer", "Kepçe", 760.0 / 353.0,
                new WheelSpec(0.3883, 0.7374, 0.2430), new WheelSpec(0.7721, 0.7388, 0.2430));
            Register("tractor", "farm", "Tarım Traktörü", 348.0 / 218.0,
                new WheelSpec(0.2216, 0.7645, 0.2171, 1.116), new WheelSpec(0.7654, 0.7005, 0.2898, 1.036));
        }

        /// <summary>
        /// Marka adlı ESKİ varyant anahtarlarının marka-nötr YENİ anahtarlara eşlemesi.
        ///
        /// Neden: görseller kullanıcının kendi özgün çizimleri, ancak dosya adları ve arayüz
        /// etiketleri gerçek üretici markalarına atıfta bulunuyordu ("car_bmw.png", "Mercedes
        /// C-Serisi"). Araç üreticileri ticari markalarını agresif korur; Steam'de bu, kaldırılma
        /// (DMCA) sebebidir. Görsellerin kendisi değişmedi - yalnızca adlandırma nötrleştirildi.
        ///
        /// `Vehicle.Brand` kayıt dosyalarında saklandığı için (bkz. AutoMotionData.Brand) eski
        /// kayıtlar hâlâ eski anahtarları taşır; bunlar yüklenirken buradan geçirilir, aksi halde
        /// araçlar görselini kaybedip jenerik emoji çizimine düşerdi.
        /// </summary>
        private static readonly Dictionary<string, string> LegacyBrandKeys = new()
        {
            { "car:audi", "sedan" },
            { "car:bmw", "sport" },
            { "car:mercedes", "luxury" },
            { "truck:man", "hauler" },
            { "truck:scania", "rig" },
            { "truck:volvo", "freight" },
            { "motorcycle:honda", "sport" },
            { "motorcycle:kawasaki", "race" },
            { "bus:mercedes", "coach" },
            { "bus:neoplan", "intercity" },
            { "bus:iveco", "midi" },
            { "tractor:newholland", "farm" },
        };

        /// <summary>Eski (marka adlı) bir varyant anahtarını güncel karşılığına çevirir; zaten güncel
        /// veya bilinmeyen bir anahtar olduğu gibi döner. Tip duyarlıdır: "mercedes" otomobilde
        /// "luxury", otobüste "coach" olur.</summary>
        public static string MigrateBrandKey(string type, string brand)
        {
            if (string.IsNullOrEmpty(brand)) return brand;
            return LegacyBrandKeys.TryGetValue(Key(type, brand), out var migrated) ? migrated : brand;
        }

        private static void Register(string type, string brand, string label, double aspectRatio, params WheelSpec[] wheels)
        {
            var visual = new VehicleVisual
            {
                Type = type,
                Brand = brand,
                Label = label,
                LabelKey = $"vehicle.model.{type}.{brand}",
                ImagePath = $"/Assets/Vehicles/{type}/{type}_{brand}.png",
                AspectRatio = aspectRatio,
                Wheels = wheels,
                WheelImages = VehicleVisual.WheelImagesFor($"/Assets/Vehicles/{type}/{type}_{brand}.png", wheels.Length),
                ForegroundImage = ForegroundKeys.Contains(Key(type, brand)) ? $"/Assets/Vehicles/{type}/{type}_{brand}_fg.png" : ""
            };

            _catalog[Key(type, brand)] = visual;

            if (!_brandsByType.TryGetValue(type, out var brands))
            {
                brands = new List<string>();
                _brandsByType[type] = brands;
            }
            brands.Add(brand);
        }

        private static string Key(string type, string brand) => $"{type}:{brand}";

        /// <summary>Tekerleğinin önünde sabit parça (egzoz, çatal, çamurluk) olan varyantlar.</summary>
        private static readonly HashSet<string> ForegroundKeys = new() { "motorcycle:sport", "motorcycle:race", "tractor:farm", "tractor:dozer" };

        public static VehicleVisual Get(string type, string brand)
        {
            if (string.IsNullOrEmpty(brand)) return null;
            // Eski kayıtlardan gelen marka adlı anahtarlar da çözümlensin (bkz. MigrateBrandKey).
            return _catalog.TryGetValue(Key(type, MigrateBrandKey(type, brand)), out var v) ? v : null;
        }

        public static IReadOnlyList<string> BrandsFor(string type)
        {
            return _brandsByType.TryGetValue(type, out var brands) ? brands : System.Array.Empty<string>();
        }

        public static bool HasVisuals(string type) => _brandsByType.ContainsKey(type);

        private static readonly Dictionary<string, (double Length, double Height)> _packDimensions = new();

        /// <summary>
        /// Oyuncunun yüklediği bir araç paketini kataloğa ekler (bkz. <see cref="VehiclePack"/>).
        /// <see cref="BrandsFor"/> listesine BİLEREK girmez: rastgele doğan araçlar yerleşik
        /// görsellerle kalır, paket aracı yalnızca oyuncu seçince ya da kayıttan geri gelince çizilir.
        /// </summary>
        public static void RegisterPack(VehiclePack pack)
        {
            if (pack == null) return;
            _catalog[Key(pack.Type, pack.BrandKey)] = pack.ToVisual();
            if (double.IsNaN(pack.LengthMetres)) _packDimensions.Remove(Key(pack.Type, pack.BrandKey));
            else _packDimensions[Key(pack.Type, pack.BrandKey)] = (pack.LengthMetres, pack.HeightMetres);
        }

        /// <summary>Paketin bildirdiği gerçek ölçü; paket değilse ya da ölçü yoksa false.</summary>
        public static bool TryGetPackDimensions(string type, string brand, out (double Length, double Height) dimensions) =>
            _packDimensions.TryGetValue(Key(type, brand ?? ""), out dimensions);
    }

    /// <summary>
    /// "Araç Listesi/Ekipmanlar" klasöründen entegre edilen gerçek dorse/römork görselleri.
    /// Vehicle.TrailerType değerine göre (flatbed/tanker/equipment/wagon) eşleşir.
    /// </summary>
    public static class TrailerVisuals
    {
        private static readonly Dictionary<string, VehicleVisual> _catalog = new();

        static TrailerVisuals()
        {
            // Dorse tekerlekleri de görsellerden otomatik ölçülür (bkz. araç tablosu).
            Register("flatbed", "/Assets/Vehicles/trailer/trailer_flatbed.png", 579.0 / 180.0,
                new WheelSpec(0.6336, 0.8339, 0.1374), new WheelSpec(0.7372, 0.8339, 0.1374), new WheelSpec(0.8406, 0.8339, 0.1374));
            Register("tanker", "/Assets/Vehicles/trailer/trailer_tanker.png", 583.0 / 203.0,
                new WheelSpec(0.6140, 0.8446, 0.1359), new WheelSpec(0.7294, 0.8446, 0.1359), new WheelSpec(0.8432, 0.8446, 0.1359));
            Register("equipment", "/Assets/Vehicles/trailer/trailer_equipment.png", 497.0 / 174.0,
                new WheelSpec(0.6174, 0.7963, 0.1870), new WheelSpec(0.7694, 0.7963, 0.1870));
            // wagon: kaynak görsel yatayda çevrilmiş, çeki oku SAĞ tarafta (hitchOnRight).
            Register("wagon", "/Assets/Vehicles/trailer/trailer_wagon.png", 479.0 / 228.0,
                new[] { new WheelSpec(0.1842, 0.7973, 0.1902), new WheelSpec(0.3952, 0.7973, 0.1902) }, hitchOnRight: true);
        }

        private static void Register(string trailerType, string imagePath, double aspectRatio, params WheelSpec[] wheels)
        {
            Register(trailerType, imagePath, aspectRatio, wheels, hitchOnRight: false);
        }

        private static void Register(string trailerType, string imagePath, double aspectRatio, WheelSpec[] wheels, bool hitchOnRight)
        {
            _catalog[trailerType] = new VehicleVisual
            {
                Type = "trailer",
                Brand = trailerType,
                Label = trailerType,
                ImagePath = imagePath,
                AspectRatio = aspectRatio,
                Wheels = wheels,
                WheelImages = VehicleVisual.WheelImagesFor(imagePath, wheels.Length),
                HitchOnRight = hitchOnRight
            };
        }

        public static VehicleVisual Get(string trailerType)
        {
            if (string.IsNullOrEmpty(trailerType)) return null;
            return _catalog.TryGetValue(trailerType, out var v) ? v : null;
        }
    }
}
