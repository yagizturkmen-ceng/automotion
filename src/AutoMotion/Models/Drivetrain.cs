using System;
using System.Collections.Generic;

namespace AutoMotion.Models
{
    /// <summary>Vites kutusunun ekrandaki görünüşü. Her araç türü kendi gerçek kumanda düzenini görür.</summary>
    public enum GearboxStyle
    {
        /// <summary>Otomobil: körüklü, deri topuzlu 6 ileri H düzeni.</summary>
        Manual,
        /// <summary>Kamyon/otobüs: uzun kollu, topuzunda Düşük/Yüksek aralık anahtarı olan H düzeni.</summary>
        HeavyRange,
        /// <summary>Traktör: 8 ileri, çamurluk yanında duran sağlam kol.</summary>
        Tractor,
        /// <summary>Motosiklet: ayak pedalı, 1 aşağı, N ve kalanlar yukarı (sıralı).</summary>
        FootShift,
        /// <summary>Bisiklet: gidondaki döner vites kolu (sıralı).</summary>
        GripShift,
        /// <summary>Lokomotif: kademeli gaz kolu (8 kademe) ve geri yön anahtarı.</summary>
        ThrottleNotch,
        /// <summary>Helikopter: kolektif kolu (güç kademeleri).</summary>
        Collective
    }

    /// <summary>
    /// Bir araç türünün güç aktarma organı: motor devir aralığı, gerçek dişli oranları, diferansiyel
    /// ve lastik yarıçapı. Değerler yaygın gerçek araçlardan alınmış yaklaşık değerlerdir; her satırın
    /// yanında hangi araca dayandığı yazar.
    /// </summary>
    public sealed class DrivetrainSpec
    {
        public string Type { get; init; } = "";
        /// <summary>Hangi gerçek motor/şanzımana dayandığı (belgeleme için).</summary>
        public string Reference { get; init; } = "";
        public GearboxStyle Style { get; init; }
        public int Cylinders { get; init; }
        public bool TwoStroke { get; init; }
        public bool IsDiesel { get; init; }
        public double IdleRpm { get; init; }
        public double PeakTorqueRpm { get; init; }
        public double RedlineRpm { get; init; }
        /// <summary>İleri vites oranları (1. vitesten en yükseğe). Aralık anahtarlı araçlarda
        /// Yüksek aralıktaki oranlardır.</summary>
        public double[] Ratios { get; init; } = Array.Empty<double>();
        public double ReverseRatio { get; init; }
        public double FinalDrive { get; init; } = 1.0;
        public double TyreRadiusM { get; init; } = 0.3;
        /// <summary>Düşük aralığın Yüksek aralığa göre çarpanı (1 = aralık anahtarı yok).</summary>
        public double RangeLowFactor { get; init; } = 1.0;
        /// <summary>Devir hıza değil kola bağlı (dizel-elektrik lokomotif, türbinli helikopter).</summary>
        public bool NotchControl { get; init; }
        /// <summary>Vites ivme çarpanını gerçek hızlanma süresine bağlayan ölçek. Değerler yarı oyun
        /// temposuna göre ayarlıdır: her tür, gerçek 0-100 (ağır araçlarda 0-80, bisiklette 0-25,
        /// traktörde 0-30, trende 0-60) süresinin yaklaşık yarısında hızlanır.</summary>
        public double AccelScale { get; init; } = 0.08;
        /// <summary>Tam frende yavaşlama (km/s her saniye), yarı oyun temposunda.</summary>
        public double BrakeKmhPerSec { get; init; } = 60;
        /// <summary>Boşta gaz verilince devrin rölantiden kırmızı çizgiye çıkma süresi (saniye):
        /// motorun dönen kütlesi devrin bir anda tavana fırlamasını engeller.</summary>
        public double RevRiseSec { get; init; } = 1.0;

        public int ForwardGears => Ratios.Length;
        public bool HasReverse => Style is not (GearboxStyle.FootShift or GearboxStyle.GripShift);
        public bool HasRange => RangeLowFactor > 1.0;
    }

    /// <summary>
    /// Vitese göre ivmelenme ve devir hesabının saf mantığı. Pencere/WPF'ye bağlı değildir, testlidir.
    /// </summary>
    public static class Drivetrain
    {
        private static readonly Dictionary<string, DrivetrainSpec> specs = new()
        {
            // 1.6 benzinli, 4 silindir, 6 ileri manuel (VW MQ250 6 ileri sınıfı), 205/55 R16.
            ["car"] = new DrivetrainSpec
            {
                Type = "car", Reference = "4 silindir benzinli, 6 ileri manuel, 205/55 R16",
                Style = GearboxStyle.Manual, Cylinders = 4, IdleRpm = 800, PeakTorqueRpm = 4200, RedlineRpm = 6500,
                Ratios = new[] { 3.62, 2.09, 1.47, 1.10, 0.87, 0.73 }, ReverseRatio = 3.39, FinalDrive = 3.65, TyreRadiusM = 0.316,
                AccelScale = 0.082, BrakeKmhPerSec = 70, RevRiseSec = 0.9
            },
            // 13 litre 6 silindir dizel, 12 ileri (6 ana x aralık, ZF AS-Tronic sınıfı), 315/80 R22.5.
            ["truck"] = new DrivetrainSpec
            {
                Type = "truck", Reference = "13 L 6 silindir dizel, 12 ileri aralıklı şanzıman, 315/80 R22.5",
                Style = GearboxStyle.HeavyRange, Cylinders = 6, IsDiesel = true, IdleRpm = 600, PeakTorqueRpm = 1100, RedlineRpm = 2300,
                Ratios = new[] { 3.47, 2.70, 2.10, 1.63, 1.29, 1.00 }, ReverseRatio = 3.75, FinalDrive = 2.85, TyreRadiusM = 0.52,
                RangeLowFactor = 4.57,
                AccelScale = 0.055, BrakeKmhPerSec = 40, RevRiseSec = 1.8
            },
            // Turizm otobüsü: 12 L 6 silindir dizel, 12 ileri aralıklı şanzıman, 295/80 R22.5.
            ["bus"] = new DrivetrainSpec
            {
                Type = "bus", Reference = "12 L 6 silindir dizel, 12 ileri aralıklı şanzıman, 295/80 R22.5",
                Style = GearboxStyle.HeavyRange, Cylinders = 6, IsDiesel = true, IdleRpm = 600, PeakTorqueRpm = 1100, RedlineRpm = 2200,
                Ratios = new[] { 3.47, 2.70, 2.10, 1.63, 1.29, 1.00 }, ReverseRatio = 3.75, FinalDrive = 3.08, TyreRadiusM = 0.51,
                RangeLowFactor = 4.57,
                AccelScale = 0.068, BrakeKmhPerSec = 40, RevRiseSec = 1.8
            },
            // 1000 cc sıra 4 süper spor, 6 ileri sıralı; birincil 1.681, zincir 39/17, 190/55 R17.
            ["motorcycle"] = new DrivetrainSpec
            {
                Type = "motorcycle", Reference = "1000 cc sıra 4, 6 ileri sıralı, birincil 1.681, zincir 39/17",
                Style = GearboxStyle.FootShift, Cylinders = 4, IdleRpm = 1100, PeakTorqueRpm = 11500, RedlineRpm = 14000,
                Ratios = new[] { 2.600, 2.053, 1.737, 1.524, 1.381, 1.304 }, FinalDrive = 1.681 * 39.0 / 17.0, TyreRadiusM = 0.316,
                AccelScale = 0.23, BrakeKmhPerSec = 70, RevRiseSec = 0.6
            },
            // Şehir bisikleti: 3 vitesli göbek (0.733 / 1.0 / 1.364), 38/18 dişli, 700c lastik.
            // "Devir" burada pedal kadansıdır (dakikada tur).
            ["bike"] = new DrivetrainSpec
            {
                Type = "bike", Reference = "3 vitesli göbek, 38/18 zincir dişlisi, 700c lastik; devir = pedal kadansı",
                Style = GearboxStyle.GripShift, Cylinders = 0, IdleRpm = 20, PeakTorqueRpm = 60, RedlineRpm = 120,
                Ratios = new[] { 18.0 / 38.0 / 0.733, 18.0 / 38.0, 18.0 / 38.0 / 1.364 }, FinalDrive = 1.0, TyreRadiusM = 0.34,
                AccelScale = 0.031, BrakeKmhPerSec = 35, RevRiseSec = 0.8
            },
            // Tarım traktörü: 4 silindir dizel, 8 ileri; 2200 dev/dk'da 2.6 - 40 km/s, arka lastik ~0.9 m.
            ["tractor"] = new DrivetrainSpec
            {
                Type = "tractor", Reference = "4 silindir dizel, 8 ileri; nominal devirde 2.6-40 km/s",
                Style = GearboxStyle.Tractor, Cylinders = 4, IsDiesel = true, IdleRpm = 850, PeakTorqueRpm = 1500, RedlineRpm = 2200,
                Ratios = new[] { 15.35, 10.24, 6.88, 4.75, 3.27, 2.24, 1.48, 1.00 }, ReverseRatio = 12.0, FinalDrive = 18.7, TyreRadiusM = 0.9,
                AccelScale = 0.062, BrakeKmhPerSec = 35, RevRiseSec = 1.6
            },
            // Dizel-elektrik lokomotif: 16 silindir iki zamanlı dizel, 8 kademe. Motor devri hıza değil
            // kademeye bağlıdır (jeneratör çevirir).
            ["train"] = new DrivetrainSpec
            {
                Type = "train", Reference = "16 silindir iki zamanlı dizel-elektrik, 8 gaz kademesi",
                Style = GearboxStyle.ThrottleNotch, Cylinders = 16, TwoStroke = true, IsDiesel = true, IdleRpm = 318, PeakTorqueRpm = 904, RedlineRpm = 904,
                Ratios = new[] { 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0 }, NotchControl = true,
                AccelScale = 0.017, BrakeKmhPerSec = 15, RevRiseSec = 2.5
            },
            // Hafif helikopter: türbin motor; rotor sabit devirde döner, kolektif güç ister.
            // "Devir" türbin gaz üreticisi yüzdesidir (%60 rölanti, %100 tam güç).
            ["helicopter"] = new DrivetrainSpec
            {
                Type = "helicopter", Reference = "turboşaft motor, 2 palli ana rotor; devir = türbin yüzdesi",
                Style = GearboxStyle.Collective, Cylinders = 0, IdleRpm = 60, PeakTorqueRpm = 100, RedlineRpm = 100,
                Ratios = new[] { 1.0, 1.0, 1.0, 1.0 }, NotchControl = true,
                AccelScale = 0.064, BrakeKmhPerSec = 45, RevRiseSec = 1.5
            },
        };

        /// <summary>Türün güç aktarma organı. Bilinmeyen türler otomobil gibi davranır.</summary>
        public static DrivetrainSpec For(string type) =>
            type != null && specs.TryGetValue(type, out var spec) ? spec : specs["car"];

        public static IEnumerable<DrivetrainSpec> All => specs.Values;

        private const double MsToKmh = 3.6;

        /// <summary>Verilen viteste motordan tekerleğe toplam dişli oranı (0 = N).</summary>
        public static double OverallRatio(DrivetrainSpec s, int gear, bool rangeHigh)
        {
            if (gear == 0 || s.NotchControl) return 0;
            double box = gear < 0 ? s.ReverseRatio : s.Ratios[Math.Clamp(gear, 1, s.ForwardGears) - 1];
            if (box <= 0) return 0;
            if (s.HasRange && !rangeHigh) box *= s.RangeLowFactor;
            return box * s.FinalDrive;
        }

        /// <summary>Verilen devir ve viteste tekerlek hızı (km/s).</summary>
        public static double SpeedAtRpm(DrivetrainSpec s, double rpm, int gear, bool rangeHigh)
        {
            double ratio = OverallRatio(s, gear, rangeHigh);
            if (ratio <= 0) return 0;
            double wheelRevPerSec = rpm / 60.0 / ratio;
            return wheelRevPerSec * 2 * Math.PI * s.TyreRadiusM * MsToKmh;
        }

        /// <summary>Tekerlek hızından motor devri (debriyaj tam bırakılmış kabul edilir). Rölantinin
        /// altına düşmez: kalkışta debriyaj kayar, motor rölantide kalır.</summary>
        public static double RpmAtSpeed(DrivetrainSpec s, double speedKmh, int gear, bool rangeHigh)
        {
            double ratio = OverallRatio(s, gear, rangeHigh);
            if (ratio <= 0) return s.IdleRpm;
            double wheelRevPerSec = Math.Abs(speedKmh) / MsToKmh / (2 * Math.PI * s.TyreRadiusM);
            return Math.Max(s.IdleRpm, wheelRevPerSec * 60.0 * ratio);
        }

        /// <summary>Kademeli araçlarda (lokomotif, helikopter) kola bağlı motor devri.</summary>
        public static double NotchRpm(DrivetrainSpec s, int gear)
        {
            if (gear <= 0) return s.IdleRpm;
            double k = Math.Clamp((double)gear / Math.Max(1, s.ForwardGears), 0, 1);
            return s.IdleRpm + (s.RedlineRpm - s.IdleRpm) * k;
        }

        /// <summary>
        /// Normalize motor torku (0-1). Rölantide düşük başlar, en yüksek tork devrinde 1'e ulaşır,
        /// kırmızı çizgiye doğru azalır, devir sınırlayıcıda sıfırlanır (yakıt kesilir).
        /// </summary>
        public static double TorqueFactor(DrivetrainSpec s, double rpm)
        {
            if (s.NotchControl) return 1.0;
            double idleTorque = s.IsDiesel ? 0.72 : 0.55;
            double endTorque = s.IsDiesel ? 0.74 : 0.82;
            if (rpm <= s.IdleRpm) return idleTorque;
            if (rpm <= s.PeakTorqueRpm)
            {
                double t = (rpm - s.IdleRpm) / Math.Max(1, s.PeakTorqueRpm - s.IdleRpm);
                t = t * t * (3 - 2 * t);
                return idleTorque + (1 - idleTorque) * t;
            }
            double limiterStart = s.RedlineRpm * 0.985;
            if (rpm <= limiterStart)
            {
                double t = (rpm - s.PeakTorqueRpm) / Math.Max(1, limiterStart - s.PeakTorqueRpm);
                return 1 - (1 - endTorque) * Math.Clamp(t, 0, 1);
            }
            double cut = Math.Clamp((rpm - limiterStart) / (s.RedlineRpm * 1.02 - limiterStart), 0, 1);
            return endTorque * (1 - cut);
        }

        /// <summary>Vitesin tekerleğe verdiği çekiş çarpanı. Düşük vites kısa oran = güçlü çekiş.
        /// Oyun hissi için oran farkı 0.6 üssüyle yumuşatılır ve 3.5 ile sınırlanır.</summary>
        public static double AccelMultiplier(DrivetrainSpec s, int gear, bool rangeHigh)
        {
            if (gear == 0) return 0;
            if (s.NotchControl)
            {
                if (gear < 0) return 0.6;
                return 0.55 + 0.9 * Math.Clamp((double)gear / Math.Max(1, s.ForwardGears), 0, 1);
            }
            double top = OverallRatio(s, s.ForwardGears, true);
            double r = OverallRatio(s, gear, rangeHigh);
            if (top <= 0 || r <= 0) return 0;
            return Math.Min(3.5, 0.8 * Math.Pow(r / top, 0.6));
        }

        /// <summary>Vitesin izin verdiği tepe hız (km/s): kırmızı çizgideki tekerlek hızı ile aracın
        /// kendi azami hızından küçüğü.</summary>
        public static double GearTopSpeedKmh(DrivetrainSpec s, int gear, bool rangeHigh, double vehicleTopKmh)
        {
            if (gear == 0) return 0;
            if (s.NotchControl)
            {
                if (gear < 0) return vehicleTopKmh * 0.28;
                double k = Math.Clamp((double)gear / Math.Max(1, s.ForwardGears), 0, 1);
                return vehicleTopKmh * (0.2 + 0.8 * k);
            }
            double top = SpeedAtRpm(s, s.RedlineRpm, gear, rangeHigh);
            if (gear < 0) return Math.Min(top, vehicleTopKmh * 0.28);
            return Math.Min(top, vehicleTopKmh);
        }

        /// <summary>
        /// Lugging (boğulma): yüksek viteste çok düşük hızda motor rölantinin altına inmek ister.
        /// Debriyaj kayarak araç yine kalkar ama çekiş belirgin zayıflar; bu da vites düşürmeyi
        /// gerçek bir araçtaki gibi gerekli kılar.
        /// </summary>
        public static double LugFactor(DrivetrainSpec s, double speedKmh, int gear, bool rangeHigh)
        {
            if (s.NotchControl || gear == 0) return 1.0;
            double ratio = OverallRatio(s, gear, rangeHigh);
            if (ratio <= 0) return 1.0;
            double wheelRevPerSec = Math.Abs(speedKmh) / MsToKmh / (2 * Math.PI * s.TyreRadiusM);
            double natural = wheelRevPerSec * 60.0 * ratio;
            if (natural >= s.IdleRpm) return 1.0;
            // 1. viteste kalkış tam güçle olur; daha uzun vitesler kalkışta oranla zayıflar.
            double firstRatio = OverallRatio(s, 1, rangeHigh);
            double gearPenalty = Math.Clamp(firstRatio > 0 ? ratio / firstRatio : 1, 0.15, 1);
            double k = natural / s.IdleRpm;
            return Math.Clamp(gearPenalty + (1 - gearPenalty) * k, 0.15, 1);
        }

        /// <summary>
        /// Sürüşe başlarken takılan vites. Traktörün ilk vitesleri sürünme (tarla işi) vitesleridir,
        /// gerçek bir traktör yolda 4. vitesten kalkar; diğer araçlar 1'den başlar.
        /// </summary>
        public static int StartGear(DrivetrainSpec s) =>
            s.Style == GearboxStyle.Tractor ? Math.Min(4, s.ForwardGears) : 1;

        /// <summary>
        /// Otomatik vites seçimi (yapay zekâyla gezen araçlar için, motor sesi ve gösterge): devri
        /// rölantinin biraz üstünde tutan en yüksek vitesi seçer.
        /// </summary>
        /// <summary>Vites geçişi sırasında tekerleğe giden güç oranı (0-1). progress: 0 geçişin başı,
        /// 1 sonu. İlk yarıda debriyaj basılıdır (güç yok), ikinci yarıda debriyaj yumuşakça bırakılır.</summary>
        public static double ShiftPowerFactor(double progress)
        {
            progress = Math.Clamp(progress, 0, 1);
            if (progress < 0.45) return 0.03;
            double t = (progress - 0.45) / 0.55;
            return 0.03 + 0.97 * t * t * (3 - 2 * t);
        }

        /// <summary>Küçültme motoru kırmızı çizginin üstüne çıkaracaksa vites girmez (aşırı devir koruması).</summary>
        public static bool DownshiftAllowed(DrivetrainSpec s, double speedKmh, int toGear, bool rangeHigh) =>
            s.NotchControl || toGear <= 0 || RpmAtSpeed(s, speedKmh, toGear, rangeHigh) <= s.RedlineRpm * 1.03;

        /// <summary>Otomatik şanzıman kararı: gaz ne kadar basılıysa o kadar yüksek devirde büyütür,
        /// devir düşünce küçültür. Değişim yoksa aynı vitesi döndürür. Yalnız ileri viteslerde çalışır.</summary>
        public static int AutoShiftTarget(DrivetrainSpec s, double speedKmh, double throttle, int gear, bool rangeHigh)
        {
            if (s.NotchControl || gear < 1 || s.ForwardGears < 2) return gear;
            throttle = Math.Clamp(throttle, 0, 1);
            double band = s.RedlineRpm - s.IdleRpm;
            double rpm = RpmAtSpeed(s, speedKmh, gear, rangeHigh);
            double up = s.IdleRpm + band * (0.5 + 0.42 * throttle);
            if (gear < s.ForwardGears && rpm >= up && RpmAtSpeed(s, speedKmh, gear + 1, rangeHigh) > s.IdleRpm * 1.05)
                return gear + 1;
            double down = s.IdleRpm + band * (0.18 + 0.25 * throttle);
            if (gear > 1 && rpm <= down && RpmAtSpeed(s, speedKmh, gear - 1, rangeHigh) < up * 0.95)
                return gear - 1;
            return gear;
        }

        public static int AutoGear(DrivetrainSpec s, double speedKmh, bool rangeHigh = true)
        {
            if (s.NotchControl)
            {
                double k = Math.Clamp(speedKmh / 100.0, 0, 1);
                return Math.Clamp((int)Math.Ceiling(k * s.ForwardGears), 1, s.ForwardGears);
            }
            double minRpm = s.IdleRpm + (s.PeakTorqueRpm - s.IdleRpm) * 0.45;
            for (int g = s.ForwardGears; g > 1; g--)
            {
                if (RpmAtSpeed(s, speedKmh, g, rangeHigh) >= minRpm) return g;
            }
            return 1;
        }
    }
}
