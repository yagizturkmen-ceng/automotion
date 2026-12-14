using System;
using AutoMotion.Models;

namespace AutoMotion.Utilities
{
    /// <summary>
    /// Bir motorun ses karakteri. Değerler gerçek motor yapısından gelir (silindir sayısı, zamanı,
    /// yakıtı); egzoz rezonansı ve pürüzlülük ise kulakla ayarlanmış tını parametreleridir.
    /// </summary>
    public sealed class EngineVoice
    {
        public string Type { get; init; } = "";
        /// <summary>0 = motor yok (bisiklet).</summary>
        public int Cylinders { get; init; }
        public bool TwoStroke { get; init; }
        public bool Diesel { get; init; }
        /// <summary>Helikopter: silindir yerine türbin uğultusu ve pervane palası vuruşu.</summary>
        public bool Rotor { get; init; }
        public bool Turbo { get; init; }
        /// <summary>Egzoz borusunun çınlama frekansı (Hz): kısa boru tiz, büyük susturucu pes.</summary>
        public double Resonance { get; init; }
        /// <summary>Patlamalar arası düzensizlik (0..1): dizel ve tek silindirli motorlar daha pürüzlü.</summary>
        public double Roughness { get; init; }
        public double IdleRpm { get; init; }
        public double RedlineRpm { get; init; }

        public bool IsSilent => Cylinders <= 0 && !Rotor;

        public static EngineVoice For(string vehicleType)
        {
            var d = Drivetrain.For(vehicleType);
            return vehicleType switch
            {
                "bike" => new EngineVoice { Type = vehicleType, Cylinders = 0, IdleRpm = d.IdleRpm, RedlineRpm = d.RedlineRpm },
                "helicopter" => new EngineVoice { Type = vehicleType, Rotor = true, Resonance = 70, Roughness = 0.05, IdleRpm = d.IdleRpm, RedlineRpm = d.RedlineRpm },
                "motorcycle" => Make(d, resonance: 420, roughness: 0.08, turbo: false),
                "truck" or "bus" => Make(d, resonance: 140, roughness: 0.22, turbo: true),
                "tractor" => Make(d, resonance: 120, roughness: 0.30, turbo: false),
                "train" => Make(d, resonance: 95, roughness: 0.18, turbo: true),
                _ => Make(d, resonance: 230, roughness: 0.10, turbo: false)
            };

            static EngineVoice Make(DrivetrainSpec d, double resonance, double roughness, bool turbo) => new()
            {
                Type = d.Type,
                Cylinders = Math.Max(1, d.Cylinders),
                TwoStroke = d.TwoStroke,
                Diesel = d.IsDiesel,
                Turbo = turbo,
                Resonance = resonance,
                Roughness = roughness,
                IdleRpm = d.IdleRpm,
                RedlineRpm = d.RedlineRpm
            };
        }

        /// <summary>
        /// Saniyedeki patlama (ateşleme) sayısı: dört zamanlı motorda her silindir iki devirde bir,
        /// iki zamanlıda her devirde bir ateşler. 4 silindirli otomobil 800 dev/dk rölantide 26.7 Hz,
        /// 6500 dev/dk'da 216.7 Hz "bas" verir - motor sesinin perdesini bu belirler.
        /// </summary>
        public static double FiringFrequency(EngineVoice voice, double rpm)
        {
            if (voice.Cylinders <= 0) return 0;
            return rpm / 60.0 * voice.Cylinders / (voice.TwoStroke ? 1.0 : 2.0);
        }
    }

    /// <summary>
    /// Gerçek zamanlı motor sesi sentezleyicisi (dış ses dosyası kullanmaz).
    ///
    /// Eski motor sesi devirle perdesi değişen tek bir üçgen dalgaydı - "vınlayan oyuncak" gibi
    /// duyuluyordu. Gerçek bir motorun sesi ise ayrı ayrı egzoz patlamalarından oluşur: her ateşlemede
    /// egzoz borusu kısa bir an çınlar ve söner. Bu sınıf tam olarak bunu yapar:
    ///  - ateşleme sıklığı = devir x silindir / zaman (bkz. EngineVoice.FiringFrequency),
    ///  - her patlama sönümlü bir rezonans (egzoz borusu) + gövde titreşimi,
    ///  - silindirler arası küçük güç farkları (pürüzlü rölanti, dizel takırtısı),
    ///  - yük (gaz) arttıkça emme/egzoz hırıltısı ve turbo ıslığı,
    ///  - helikopterde türbin uğultusu ve pala vuruşu.
    /// Ses ses kartı iş parçacığında üretilir; UI yalnızca hedef devri/yükü bildirir.
    /// </summary>
    public sealed class EngineSynth
    {
        private sealed record Target(EngineVoice Voice, float Rpm, float Load, float Amplitude);

        private readonly int _sampleRate;
        private volatile Target _target = new(new EngineVoice(), 0, 0, 0);

        private double _rpm, _load, _amp;
        private double _phase;          // ateşleme fazı (0..1)
        private double _pulseTime;      // son patlamadan beri geçen süre (s)
        private double _pulseGain = 1;  // o patlamanın gücü (silindirler arası fark)
        private int _cylinderIndex;
        private double _noiseLp, _clatterLp;
        private double _turboPhase, _turbinePhase, _bodyPhase;
        private uint _rng = 0x9E3779B9;
        private readonly double[] _cylinderBias = new double[16];

        public EngineSynth(int sampleRate)
        {
            _sampleRate = sampleRate;
            // Her silindirin sabit, küçük bir güç farkı vardır (gerçek motorda dengesizlik).
            for (int i = 0; i < _cylinderBias.Length; i++) _cylinderBias[i] = NextNoise() * 0.5;
        }

        /// <summary>Hedef devir (dev/dk; helikopterde türbin %'si), yük (0..1) ve ses şiddeti (0..1).</summary>
        public void Set(EngineVoice voice, double rpm, double load, double amplitude)
        {
            _target = new Target(voice ?? new EngineVoice(), (float)Math.Max(0, rpm), (float)Math.Clamp(load, 0, 1), (float)Math.Clamp(amplitude, 0, 1));
        }

        public void Silence()
        {
            var t = _target;
            _target = t with { Amplitude = 0 };
        }

        private double NextNoise()
        {
            // xorshift32: ses iş parçacığında ayırma (allocation) yapmayan hızlı gürültü kaynağı.
            _rng ^= _rng << 13;
            _rng ^= _rng >> 17;
            _rng ^= _rng << 5;
            return _rng / (double)uint.MaxValue * 2.0 - 1.0;
        }

        public void Render(float[] buffer, int offset, int count)
        {
            var target = _target;
            var v = target.Voice;
            double dt = 1.0 / _sampleRate;
            // ~25 ms devir, ~40 ms ses şiddeti yumuşatması: gaz açılıp kapanırken tık sesi olmaz.
            double kRpm = 1 - Math.Exp(-dt / 0.025);
            double kAmp = 1 - Math.Exp(-dt / 0.040);

            for (int i = 0; i < count; i++)
            {
                _rpm += (target.Rpm - _rpm) * kRpm;
                _load += (target.Load - _load) * kRpm;
                _amp += (target.Amplitude - _amp) * kAmp;

                double sample = 0;
                if (_amp > 1e-4 && !v.IsSilent)
                    sample = v.Rotor ? RotorSample(v, dt) : PistonSample(v, dt);

                // Yumuşak sınırlama: gürültü + patlama üst üste binince bile -1..1 dışına taşmaz.
                double s = sample * _amp;
                buffer[offset + i] = (float)(s / (1.0 + Math.Abs(s)));
            }
        }

        private double PistonSample(EngineVoice v, double dt)
        {
            double range = Math.Max(1, v.RedlineRpm - v.IdleRpm);
            double frac = Math.Clamp((_rpm - v.IdleRpm) / range, 0, 1);
            double firing = EngineVoice.FiringFrequency(v, Math.Max(_rpm, v.IdleRpm * 0.5));

            _phase += firing * dt;
            _pulseTime += dt;
            if (_phase >= 1)
            {
                _phase -= Math.Floor(_phase);
                _pulseTime = 0;
                _cylinderIndex = (_cylinderIndex + 1) % Math.Max(1, v.Cylinders);
                // Patlama gücü: silindirin sabit farkı + anlık düzensizlik. Rölantide daha pürüzlü.
                double rough = v.Roughness * (1.2 - 0.7 * frac);
                _pulseGain = 1 + _cylinderBias[_cylinderIndex % _cylinderBias.Length] * rough + NextNoise() * rough * 0.5;
                _pulseGain *= 0.75 + 0.5 * _load;
            }

            // Egzoz çınlaması: her patlamada sönümlü bir rezonans. Yüksek devirde patlamalar sıklaşıp
            // üst üste biner, ses "brap"tan sürekli bir uğultuya döner - tıpkı gerçeğindeki gibi.
            double period = 1.0 / Math.Max(1, firing);
            double tau = Math.Min(period * 0.55, 0.006);
            double decay = Math.Exp(-_pulseTime / tau);
            double ring = Math.Sin(2 * Math.PI * v.Resonance * (1 + 0.25 * frac) * _pulseTime);
            double pulse = decay * (0.65 * ring + 0.35) * _pulseGain;

            // Gövde: ateşleme frekansında yumuşak bir taban (motorun "dolgunluğu").
            _bodyPhase += firing * dt;
            if (_bodyPhase > 1e6) _bodyPhase -= Math.Floor(_bodyPhase);
            double body = Math.Sin(2 * Math.PI * _bodyPhase) * 0.45;

            // Emme/egzoz hırıltısı: yükle ve devirle artan, filtrelenmiş gürültü.
            double cutoff = 300 + firing * 6;
            double a = 1 - Math.Exp(-2 * Math.PI * cutoff * dt);
            _noiseLp += (NextNoise() - _noiseLp) * a;
            double breath = _noiseLp * (0.12 + 0.45 * _load) * (0.4 + 0.6 * frac);

            double sample = pulse * 0.9 + body + breath;

            // Dizel takırtısı: her patlamanın başında kısa, sert, tiz bir vuruş (enjektör/yanma sesi).
            if (v.Diesel)
            {
                double click = Math.Exp(-_pulseTime / 0.0007);
                _clatterLp += (NextNoise() - _clatterLp) * 0.6;
                sample += _clatterLp * click * (0.55 - 0.25 * frac);
            }

            // Turbo ıslığı: devir ve yükle yükselen ince bir ton.
            if (v.Turbo)
            {
                double boost = frac * (0.3 + 0.7 * _load);
                _turboPhase += (1800 + 3200 * boost) * dt;
                if (_turboPhase > 1e6) _turboPhase -= Math.Floor(_turboPhase);
                sample += Math.Sin(2 * Math.PI * _turboPhase) * 0.05 * boost;
            }

            return sample * 0.9;
        }

        private double RotorSample(EngineVoice v, double dt)
        {
            double range = Math.Max(1, v.RedlineRpm - v.IdleRpm);
            double frac = Math.Clamp((_rpm - v.IdleRpm) / range, 0, 1);

            // Türbin: yüksek, düz bir uğultu (iki yakın ton - hafif dalgalanma verir).
            _turbinePhase += (700 + 500 * frac) * dt;
            if (_turbinePhase > 1e6) _turbinePhase -= Math.Floor(_turbinePhase);
            double whine = (Math.Sin(2 * Math.PI * _turbinePhase) + 0.5 * Math.Sin(2 * Math.PI * _turbinePhase * 1.503)) * 0.07;

            // Pala vuruşu ("vop-vop"): ana rotor ~5 tur/s, 4 pala = ~20 Hz. Yük arttıkça (kolektif
            // çekildikçe) palalar havayı daha sert keser.
            double bladeRate = 13 + 7 * frac;
            _phase += bladeRate * dt;
            _pulseTime += dt;
            if (_phase >= 1)
            {
                _phase -= Math.Floor(_phase);
                _pulseTime = 0;
                _pulseGain = 0.8 + 0.4 * _load + NextNoise() * 0.05;
            }
            double thump = Math.Exp(-_pulseTime / 0.018) * Math.Sin(2 * Math.PI * v.Resonance * _pulseTime) * _pulseGain;

            _noiseLp += (NextNoise() - _noiseLp) * 0.08;
            double swish = _noiseLp * Math.Exp(-_pulseTime / 0.03) * 0.5;

            return thump * 1.1 + swish + whine;
        }
    }

    /// <summary>
    /// Tek seferlik mekanik sesler (vites geçişi, havalı menzil valfi, marş). Hepsi kodla üretilir:
    /// dış ses dosyası kullanılmadığı için lisans sorunu yoktur.
    /// </summary>
    public static class MechanicalSounds
    {
        private const int SampleRate = 44100;

        private static short[] Render(double seconds, Func<double, Func<double>, double> sample, int seed)
        {
            int n = (int)(SampleRate * seconds);
            var buf = new short[n];
            var rng = new Random(seed);
            double Noise() => rng.NextDouble() * 2 - 1;
            for (int i = 0; i < n; i++)
            {
                double t = i / (double)SampleRate;
                double s = sample(t, Noise);
                s = s / (1 + Math.Abs(s));
                buf[i] = (short)Math.Clamp(s * short.MaxValue, short.MinValue, short.MaxValue);
            }
            return buf;
        }

        /// <summary>
        /// Vites kolunun yuvaya oturması: metal-metal "tak" + gövdenin kısa, pes titreşimi.
        /// Ağır şanzımanda daha pes ve uzun ("tonk"), ayak vitesinde kısa ve kuru bir "klik".
        /// </summary>
        public static short[] GearClunk(GearboxStyle style)
        {
            (double body, double length, double clickGain) = style switch
            {
                GearboxStyle.HeavyRange => (95.0, 0.16, 0.5),
                GearboxStyle.Tractor => (80.0, 0.18, 0.55),
                GearboxStyle.FootShift => (210.0, 0.07, 0.8),
                GearboxStyle.GripShift => (900.0, 0.04, 0.6),
                GearboxStyle.ThrottleNotch => (160.0, 0.10, 0.7),
                GearboxStyle.Collective => (140.0, 0.08, 0.3),
                _ => (140.0, 0.11, 0.65)
            };
            double lp = 0;
            return Render(length, (t, noise) =>
            {
                lp += (noise() - lp) * 0.5;
                double click = lp * Math.Exp(-t / 0.0025) * clickGain;
                double thunk = Math.Sin(2 * Math.PI * body * t) * Math.Exp(-t / (length * 0.3)) * 0.8;
                double rattle = Math.Sin(2 * Math.PI * body * 2.7 * t) * Math.Exp(-t / 0.012) * 0.25;
                return (click + thunk + rattle) * 0.9;
            }, seed: (int)style * 31 + 7);
        }

        /// <summary>Kamyon menzil değişimi: havalı valfin kısa "pışş" sesi ve mekanik tık.</summary>
        public static short[] AirValve()
        {
            double lp = 0, hp = 0;
            return Render(0.32, (t, noise) =>
            {
                double n = noise();
                lp += (n - lp) * 0.35;
                hp = n - lp; // tiz hava sesi
                double env = t < 0.015 ? t / 0.015 : Math.Exp(-(t - 0.015) / 0.09);
                double click = Math.Sin(2 * Math.PI * 180 * t) * Math.Exp(-t / 0.01) * 0.5;
                return hp * env * 0.7 + click;
            }, seed: 4242);
        }

        /// <summary>
        /// Marş: marş motorunun dişli vınlaması ile birlikte motorun birkaç kez "öksürüp" çalışması.
        /// Patlama sıklığı EngineVoice'tan gelir, yani dizel kamyon tok ve yavaş, motosiklet hızlı
        /// ve tiz uyanır.
        /// </summary>
        public static short[] Starter(EngineVoice voice)
        {
            if (voice == null || voice.IsSilent) return Array.Empty<short>();
            var synth = new EngineSynth(SampleRate);
            double crank = voice.Rotor ? 0.9 : voice.Diesel ? 0.75 : 0.5;
            double total = crank + 0.6;
            int n = (int)(SampleRate * total);
            var engine = new float[n];
            int block = 256;
            for (int i = 0; i < n; i += block)
            {
                double t = i / (double)SampleRate;
                double rpm;
                if (voice.Rotor) rpm = voice.IdleRpm * Math.Min(1, t / total);
                else if (t < crank) rpm = voice.IdleRpm * 0.25;        // marş motoru döndürüyor
                else
                {
                    double k = (t - crank) / 0.6;                         // ilk patlamalar: kısa gaz kabarması
                    rpm = voice.IdleRpm * (1 + 0.9 * Math.Sin(Math.PI * Math.Min(1, k * 1.6)) * (1 - k));
                }
                double amp = t < crank ? 0.35 : 0.9 * Math.Min(1, (total - t) / 0.12 + 0.2);
                synth.Set(voice, rpm, t < crank ? 0.1 : 0.6, amp);
                synth.Render(engine, i, Math.Min(block, n - i));
            }

            var rng = new Random(99);
            var buf = new short[n];
            for (int i = 0; i < n; i++)
            {
                double t = i / (double)SampleRate;
                double starter = 0;
                if (t < crank && !voice.Rotor)
                {
                    // Marş motoru: hızlı dönen dişlinin vınlaması + kompresyonla gelen salınım.
                    double wobble = 0.6 + 0.4 * Math.Sin(2 * Math.PI * (voice.Diesel ? 5 : 8) * t);
                    starter = (Math.Sin(2 * Math.PI * 320 * t) * 0.25 + (rng.NextDouble() * 2 - 1) * 0.08) * wobble;
                }
                double s = engine[i] + starter;
                double fade = Math.Min(1, (total - t) / 0.1);
                buf[i] = (short)Math.Clamp(s * fade * 0.8 * short.MaxValue, short.MinValue, short.MaxValue);
            }
            return buf;
        }
    }
}
