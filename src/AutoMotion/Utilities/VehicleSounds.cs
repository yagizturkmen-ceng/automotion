using System;

namespace AutoMotion.Utilities
{
    /// <summary>
    /// Kornalar ve lastik sesi. Hepsi kodla, gerçek cihazların çalışma biçimi taklit edilerek üretilir;
    /// dış ses dosyası kullanılmadığı için lisans sorunu yoktur.
    /// </summary>
    public static class VehicleSounds
    {
        private const int SampleRate = 44100;

        /// <summary>Bir korna "sesi": temel frekans ve o notanın karışımdaki payı.</summary>
        private readonly record struct Note(double Hz, double Gain);

        /// <summary>
        /// Araç tipine uygun korna:
        ///  - otomobil: elektrikli disk korna çifti (~410 ve ~510 Hz). Diyafram metal bir yuvaya
        ///    çarptığı için ses sinüs değil, harmonikçe zengin ve vızıltılıdır,
        ///  - motosiklet ve traktör: tek disk korna,
        ///  - kamyon ve otobüs: havalı trompet korna çifti (hava basıncı dolarken kısa gecikme),
        ///  - tren: beş borulu havalı düdük akoru (Re# minör 6; Kuzey Amerika lokomotiflerindeki gibi),
        ///  - bisiklet: korna yerine iki kez çalınan zil.
        /// </summary>
        public static short[] Horn(string vehicleType)
        {
            switch (vehicleType)
            {
                case "bike":
                    return BicycleBell();
                case "truck":
                    return AirHorn(new[] { new Note(277.2, 1.0), new Note(349.2, 0.85) }, 0.55, attack: 0.045);
                case "bus":
                    return AirHorn(new[] { new Note(311.1, 1.0), new Note(392.0, 0.8) }, 0.45, attack: 0.04);
                case "train":
                    return AirHorn(new[] { new Note(311.1, 1.0), new Note(370.0, 0.9), new Note(415.3, 0.85), new Note(493.9, 0.8), new Note(622.3, 0.6) }, 1.0, attack: 0.09);
                case "tractor":
                    return DiscHorn(new[] { new Note(360, 1.0) }, 0.32);
                case "motorcycle":
                    return DiscHorn(new[] { new Note(430, 1.0) }, 0.26);
                default:
                    return DiscHorn(new[] { new Note(410, 1.0), new Note(510, 0.85) }, 0.34);
            }
        }

        /// <summary>
        /// Elektromanyetik disk korna: diyafram her titreşimde yuvaya vurur, çıkan dalga kare/darbe
        /// benzeri zengin bir seridir; korna kapağı 2-3 kHz civarını öne çıkarır.
        /// </summary>
        private static short[] DiscHorn(Note[] notes, double seconds)
        {
            int n = (int)(SampleRate * seconds);
            var buf = new double[n];
            var rng = new Random(17);
            foreach (var note in notes)
            {
                double phase = rng.NextDouble();
                double bpLow = 0, bpHigh = 0;
                for (int i = 0; i < n; i++)
                {
                    double t = i / (double)SampleRate;
                    // Diyafram oturana kadar ilk ~25 ms perde biraz pes başlar.
                    double hz = note.Hz * (1 - 0.035 * Math.Exp(-t / 0.012)) * (1 + 0.002 * Math.Sin(2 * Math.PI * 6.3 * t));
                    phase += hz / SampleRate;
                    phase -= Math.Floor(phase);
                    // Darbe dalgası (görev oranı ~%30): çift harmonikler de duyulur, ses "vızıltılı" olur.
                    double pulse = (phase < 0.3 ? 1.0 : -0.43);
                    // Kaba kenarları biraz yumuşat ve korna kapağının parlak bölgesini öne çıkar.
                    bpLow += (pulse - bpLow) * 0.45;
                    bpHigh += (bpLow - bpHigh) * 0.06;
                    double shaped = bpLow * 0.55 + (bpLow - bpHigh) * 0.6;
                    buf[i] += shaped * note.Gain;
                }
            }
            return Finish(buf, attack: 0.008, release: 0.035, peak: 0.36);
        }

        /// <summary>
        /// Havalı (trompet) korna: titreşen zar + uzun boru. Testere dişine yakın, çok harmonikli ve
        /// biraz hırıltılı bir ses; hava basıncı dolarken perde ve ses kısa sürede yükselir.
        /// </summary>
        private static short[] AirHorn(Note[] notes, double seconds, double attack)
        {
            int n = (int)(SampleRate * seconds);
            var buf = new double[n];
            var rng = new Random(23);
            foreach (var note in notes)
            {
                double phase = rng.NextDouble(), lp = 0, lp2 = 0, air = 0;
                for (int i = 0; i < n; i++)
                {
                    double t = i / (double)SampleRate;
                    double hz = note.Hz * (1 - 0.06 * Math.Exp(-t / (attack * 0.6))) * (1 + 0.003 * Math.Sin(2 * Math.PI * 4.7 * t + note.Hz));
                    phase += hz / SampleRate;
                    phase -= Math.Floor(phase);
                    double saw = 1 - 2 * phase;
                    // Boru tını süzgeci: ~1.2 kHz üstü yumuşak düşüş, gövde dolgun kalır.
                    lp += (saw - lp) * 0.22;
                    lp2 += (lp - lp2) * 0.22;
                    // Zarın hırıltısı: notayla birlikte titreşen az miktarda hava gürültüsü.
                    air += ((rng.NextDouble() * 2 - 1) - air) * 0.25;
                    double rasp = air * 0.12 * (phase < 0.5 ? 1 : 0.3);
                    buf[i] += (lp2 + rasp) * note.Gain;
                }
            }
            // Başta kısa bir "pff": valf açılınca hava boruya dolar.
            var r = new Random(5);
            double hp = 0;
            for (int i = 0; i < Math.Min(n, (int)(SampleRate * attack * 1.5)); i++)
            {
                double t = i / (double)SampleRate;
                double x = r.NextDouble() * 2 - 1;
                hp += (x - hp) * 0.3;
                buf[i] += (x - hp) * 0.25 * notes.Length * Math.Exp(-t / (attack * 0.5));
            }
            return Finish(buf, attack, release: 0.09, peak: 0.36);
        }

        /// <summary>Bisiklet zili: çekiçle vurulan metal çan, uyumsuz (harmonik olmayan) kısmi seslerle
        /// uzun süre çınlar. İki vuruş: "zırr-zırr".</summary>
        private static short[] BicycleBell()
        {
            const double seconds = 0.9;
            int n = (int)(SampleRate * seconds);
            var buf = new double[n];
            double[] ratios = { 1.0, 1.52, 2.43, 3.36, 4.42 };
            double[] gains = { 1.0, 0.55, 0.4, 0.25, 0.15 };
            double[] decays = { 0.45, 0.30, 0.18, 0.11, 0.07 };
            const double f0 = 2350;
            foreach (double strike in new[] { 0.0, 0.16 })
            {
                int start = (int)(strike * SampleRate);
                for (int i = start; i < n; i++)
                {
                    double t = (i - start) / (double)SampleRate;
                    double s = 0;
                    for (int k = 0; k < ratios.Length; k++)
                        s += Math.Sin(2 * Math.PI * f0 * ratios[k] * t + k) * gains[k] * Math.Exp(-t / decays[k]);
                    // Çekicin metale vurduğu an: çok kısa, tiz bir tık.
                    s += Math.Sin(2 * Math.PI * 6100 * t) * Math.Exp(-t / 0.0015) * 0.5;
                    buf[i] += s * (strike > 0 ? 0.9 : 1.0);
                }
            }
            return Finish(buf, attack: 0.001, release: 0.08, peak: 0.30);
        }

        /// <summary>
        /// Lastik cıyaklaması: lastik asfaltta tutunup kayarken (yapış-kay titreşimi) ~1 kHz civarında
        /// dar bantlı, perdesi titreyen bir ses çıkar. Rezonans süzgeçten geçirilmiş gürültüyle üretilir;
        /// eski "testere dalgası" gibi elektronik duyulmaz.
        /// </summary>
        public static short[] TireSqueal()
        {
            const double seconds = 0.42;
            int n = (int)(SampleRate * seconds);
            var buf = new double[n];
            var rng = new Random(77);
            double y1 = 0, y2 = 0, y1b = 0, y2b = 0, wob = 0;
            for (int i = 0; i < n; i++)
            {
                double t = i / (double)SampleRate;
                wob += ((rng.NextDouble() * 2 - 1) - wob) * 0.002;
                double f = 1150 * (1 - 0.18 * t / seconds) * (1 + 0.06 * wob + 0.015 * Math.Sin(2 * Math.PI * 23 * t));
                double r = 0.9985;
                double c = 2 * r * Math.Cos(2 * Math.PI * f / SampleRate);
                double x = rng.NextDouble() * 2 - 1;
                double y = x * (1 - r) * 6 + c * y1 - r * r * y2;
                y2 = y1; y1 = y;
                // İkinci harmonik: cıyaklamanın "tiz kenarı".
                double c2 = 2 * r * Math.Cos(2 * Math.PI * f * 2.02 / SampleRate);
                double yb = x * (1 - r) * 6 + c2 * y1b - r * r * y2b;
                y2b = y1b; y1b = yb;
                buf[i] = y + yb * 0.35 + x * 0.03;
            }
            return Finish(buf, attack: 0.03, release: 0.12, peak: 0.28);
        }

        /// <summary>Zarf uygular, tepe değerine ölçekler ve 16 bit PCM'e çevirir.</summary>
        private static short[] Finish(double[] buf, double attack, double release, double peak)
        {
            int n = buf.Length;
            double max = 1e-9;
            for (int i = 0; i < n; i++)
            {
                double t = i / (double)SampleRate;
                double env = Math.Min(1, t / Math.Max(1e-4, attack)) * Math.Min(1, (n - 1 - i) / (release * SampleRate));
                buf[i] *= env;
                max = Math.Max(max, Math.Abs(buf[i]));
            }
            double k = peak / max;
            var pcm = new short[n];
            for (int i = 0; i < n; i++)
                pcm[i] = (short)Math.Clamp(buf[i] * k * short.MaxValue, short.MinValue, short.MaxValue);
            return pcm;
        }
    }
}
