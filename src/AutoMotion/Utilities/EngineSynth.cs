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
        /// <summary>Susturucunun kestiği tiz sınırı (Hz): büyük dizel susturucu boğuk, spor motosiklet açık.</summary>
        public double MufflerCutoff { get; init; } = 1500;
        /// <summary>Benzinli motor: yüksek devirde gaz kesilince egzozda çıtırtı olur.</summary>
        public bool Crackle { get; init; }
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
                "motorcycle" => Make(d, resonance: 420, roughness: 0.08, turbo: false, muffler: 2800, crackle: true),
                "truck" or "bus" => Make(d, resonance: 140, roughness: 0.22, turbo: true, muffler: 850, crackle: false),
                "tractor" => Make(d, resonance: 120, roughness: 0.30, turbo: false, muffler: 1000, crackle: false),
                "train" => Make(d, resonance: 95, roughness: 0.18, turbo: true, muffler: 700, crackle: false),
                _ => Make(d, resonance: 230, roughness: 0.10, turbo: false, muffler: 1500, crackle: true)
            };

            static EngineVoice Make(DrivetrainSpec d, double resonance, double roughness, bool turbo, double muffler, bool crackle) => new()
            {
                Type = d.Type,
                Cylinders = Math.Max(1, d.Cylinders),
                TwoStroke = d.TwoStroke,
                Diesel = d.IsDiesel,
                Turbo = turbo,
                Resonance = resonance,
                Roughness = roughness,
                MufflerCutoff = muffler,
                Crackle = crackle && !d.IsDiesel,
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
    /// Gerçek bir motorun sesi tek bir tondan değil, egzoz valfi her açıldığında boruya çarpan basınç
    /// darbelerinden oluşur. Bu darbeler egzoz borusunda gidip gelir (boru rezonansı), susturucuda
    /// tizlerini kaybeder ve kulağa o tanıdık "tok" uğultu olarak ulaşır. Bu sınıf aynı zinciri izler:
    ///  - ateşleme sıklığı = devir x silindir / zaman (bkz. EngineVoice.FiringFrequency),
    ///  - her ateşlemede gerçek süreli bir basınç darbesi (egzoz valfi ~240 krank derecesi açık kalır),
    ///    darbenin içinde de akışın türbülans hışırtısı,
    ///  - egzoz borusu: geri beslemeli gecikme hattı (boru boyu = rezonans frekansı),
    ///  - susturucu: iki kademeli alçak geçiren süzgeç; gaz açıldıkça ses açılır, kapanınca boğuklaşır,
    ///  - silindirler arası küçük güç farkları (pürüzlü rölanti, dizel takırtısı),
    ///  - yüksek devirde gaz kesilince benzinli motorda egzoz patlaması ("geri tepme" çıtırtısı),
    ///  - turbo: yavaş dolan ıslık ve gaz kesilince tahliye valfinin "pışş" sesi,
    ///  - helikopterde pala vuruşu, kuyruk rotoru vızıltısı ve türbin uğultusu.
    /// Ses ses kartı iş parçacığında üretilir; UI yalnızca hedef devri/yükü bildirir.
    /// </summary>
    public sealed class EngineSynth
    {
        private sealed record Target(EngineVoice Voice, float Rpm, float Load, float Amplitude);

        private const int PipeBufferSize = 2048;

        private readonly int _sampleRate;
        private volatile Target _target = new(new EngineVoice(), 0, 0, 0);

        private double _rpm, _load, _amp;
        private double _phase;          // ateşleme fazı (0..1)
        private double _pulseTime;      // son patlamadan beri geçen süre (s)
        private double _pulseGain = 1;  // o patlamanın gücü (silindirler arası fark)
        private int _cylinderIndex;
        private uint _rng = 0x9E3779B9;
        private readonly double[] _cylinderBias = new double[16];

        // Egzoz borusu (gecikme hattı) ve susturucu durumları.
        private readonly double[] _pipe = new double[PipeBufferSize];
        private int _pipePos;
        private double _pipeDamp, _muffler1, _muffler2, _dcIn, _dcOut;
        private double _turbulenceLp, _intakeLp, _intakeLp2, _clatterLp1, _clatterLp2, _valveLp1, _valveLp2;

        // Turbo, geri tepme ve tahliye valfi.
        private double _boost, _turboPhase, _blowOff, _blowLp;
        private bool _blowArmed;
        private double _popTime = 1, _popGain;

        // Helikopter.
        private double _tailPhase, _tailTime, _turbinePhase, _rotorLp, _rotorLp2;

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

        private static double Coef(double cutoffHz, double dt) => 1 - Math.Exp(-2 * Math.PI * cutoffHz * dt);

        public void Render(float[] buffer, int offset, int count)
        {
            var target = _target;
            var v = target.Voice;
            double dt = 1.0 / _sampleRate;
            // Devir motorun ataletiyle (~60 ms) değişir; yük (gaz kelebeği) daha hızlı (~20 ms);
            // ses şiddeti ~40 ms yumuşatılır: gaz açılıp kapanırken tık sesi olmaz.
            double kRpm = 1 - Math.Exp(-dt / 0.060);
            double kLoad = 1 - Math.Exp(-dt / 0.020);
            double kAmp = 1 - Math.Exp(-dt / 0.040);

            for (int i = 0; i < count; i++)
            {
                _rpm += (target.Rpm - _rpm) * kRpm;
                _load += (target.Load - _load) * kLoad;
                _amp += (target.Amplitude - _amp) * kAmp;

                double sample = 0;
                if (_amp > 1e-4 && !v.IsSilent)
                    sample = v.Rotor ? RotorSample(v, dt) : PistonSample(v, dt);

                // Yumuşak sınırlama: patlamalar üst üste binince bile -1..1 dışına taşmaz.
                double s = sample * _amp;
                buffer[offset + i] = (float)(s / (1.0 + Math.Abs(s)));
            }
        }

        private double PistonSample(EngineVoice v, double dt)
        {
            double range = Math.Max(1, v.RedlineRpm - v.IdleRpm);
            double rpm = Math.Max(_rpm, v.IdleRpm * 0.2);
            double frac = Math.Clamp((_rpm - v.IdleRpm) / range, 0, 1);
            double firing = EngineVoice.FiringFrequency(v, rpm);
            double load = _load;

            _phase += firing * dt;
            _pulseTime += dt;
            _popTime += dt;
            if (_phase >= 1)
            {
                _phase -= Math.Floor(_phase);
                _pulseTime = 0;
                _cylinderIndex = (_cylinderIndex + 1) % Math.Max(1, v.Cylinders);
                // Patlama gücü: silindirin sabit farkı + anlık düzensizlik. Rölantide daha pürüzlü.
                double rough = v.Roughness * (1.3 - 0.8 * frac);
                _pulseGain = 1 + _cylinderBias[_cylinderIndex % _cylinderBias.Length] * rough + NextNoise() * rough * 0.6;
                // Gaz kapalıyken silindire az hava girer: darbeler zayıflar (motor freni sesi).
                _pulseGain *= 0.45 + 0.75 * load;

                // Geri tepme: benzinli motorda yüksek devirde gaz kesilince egzozda yanan yakıt.
                if (v.Crackle && load < 0.08 && frac > 0.35 && NextNoise() > 0.93)
                {
                    _popTime = 0;
                    _popGain = 0.6 + 0.4 * Math.Abs(NextNoise());
                }
            }

            // Egzoz darbesi: valf açılınca basınç hızla yükselir, valf açık kaldığı sürece söner.
            // Valf ~240 krank derecesi açıktır; rölantide darbeler ayrı ayrı duyulur ("güp güp"),
            // yüksek devirde üst üste biner ve sürekli bir çığlığa dönüşür - tıpkı gerçeğindeki gibi.
            double exhaustOpen = (v.TwoStroke ? 130.0 : 240.0) / 360.0 * 60.0 / rpm;
            double tau = Math.Min(exhaustOpen * 0.22, 0.7 / Math.Max(1, firing));
            double env = (1 - Math.Exp(-_pulseTime / 0.00035)) * Math.Exp(-_pulseTime / tau);
            _turbulenceLp += (NextNoise() - _turbulenceLp) * Coef(2500, dt);
            double excitation = env * _pulseGain * (1 + _turbulenceLp * (0.5 + 0.6 * load));

            if (_popTime < 0.02)
            {
                _valveLp1 += (NextNoise() - _valveLp1) * 0.5;
                excitation += _valveLp1 * Math.Exp(-_popTime / 0.003) * _popGain * 2.2;
            }

            // Egzoz borusu: darbe borunun ucundan ters işaretle geri yansır; gecikme = boru boyu.
            int delay = (int)Math.Clamp(_sampleRate / (2.0 * Math.Max(40, v.Resonance)), 8, PipeBufferSize - 1);
            int readPos = _pipePos - delay;
            if (readPos < 0) readPos += PipeBufferSize;
            _pipeDamp += (_pipe[readPos] - _pipeDamp) * 0.55;          // boru duvarında tiz kaybı
            double pipeOut = excitation - 0.58 * _pipeDamp;
            _pipe[_pipePos] = pipeOut;
            _pipePos = (_pipePos + 1) % PipeBufferSize;

            // Susturucu: gaz açıldıkça ve devir arttıkça ses açılır, gaz kapalıyken boğuklaşır.
            double cutoff = v.MufflerCutoff * (0.45 + 0.85 * load) * (0.75 + 0.5 * frac);
            double m = Coef(cutoff, dt);
            _muffler1 += (pipeOut - _muffler1) * m;
            _muffler2 += (_muffler1 - _muffler2) * m;

            // Darbeler tek yönlü (hep pozitif) basınçtır: hoparlöre DC gitmesin.
            double dc = _muffler2 - _dcIn + 0.995 * _dcOut;
            _dcIn = _muffler2;
            _dcOut = dc;
            // Rölantide kulak düşük frekansa daha az duyarlıdır: devir düştükçe kazancı biraz artır.
            double sample = dc * 2.0 * (1.9 - 1.0 * frac);

            // Emme hırıltısı: gaz açıkken hava filtresinden gelen, darbelerle nabız atan gürültü.
            double n = NextNoise();
            _intakeLp += (n - _intakeLp) * Coef(900 + 900 * frac, dt);
            _intakeLp2 += (_intakeLp - _intakeLp2) * Coef(250, dt);
            sample += (_intakeLp - _intakeLp2) * load * (0.15 + 0.35 * frac) * (0.55 + 0.45 * env);

            // Supap mekanizması: hafif, tiz tıkırtı (yüksek devirde motorun "metal" sesi).
            _valveLp2 += (n - _valveLp2) * Coef(5000, dt);
            sample += (n - _valveLp2) * 0.02 * (0.3 + frac) * Math.Exp(-_pulseTime / 0.0015);

            // Dizel takırtısı: her yanmada enjektörün ve sert yanmanın kuru, tiz vuruşu.
            if (v.Diesel)
            {
                double click = Math.Exp(-_pulseTime / 0.0012);
                _clatterLp1 += (n - _clatterLp1) * Coef(4500, dt);
                _clatterLp2 += (_clatterLp1 - _clatterLp2) * Coef(1200, dt);
                sample += (_clatterLp1 - _clatterLp2) * click * (0.9 - 0.45 * frac) * (0.6 + 0.4 * _pulseGain);
            }

            // Turbo: türbin yavaş dolar (gecikme), ıslığı devirle yükselir; gaz kesilince tahliye
            // valfi fazla basıncı "pışş" diye boşaltır.
            if (v.Turbo)
            {
                double want = frac * load;
                double kBoost = 1 - Math.Exp(-dt / (want > _boost ? 0.7 : 0.35));
                _boost += (want - _boost) * kBoost;
                _turboPhase += (2600 + 5200 * _boost) * dt;
                if (_turboPhase > 1e6) _turboPhase -= Math.Floor(_turboPhase);
                sample += Math.Sin(2 * Math.PI * _turboPhase) * 0.035 * _boost;

                if (_boost > 0.35) _blowArmed = true;
                if (_blowArmed && load < 0.1) { _blowOff = _boost; _blowArmed = false; }
                if (_blowOff > 1e-3)
                {
                    _blowLp += (n - _blowLp) * 0.3;
                    sample += (n - _blowLp) * _blowOff * 0.5;
                    _blowOff *= Math.Exp(-dt / 0.12);
                }
            }

            return sample;
        }

        private double RotorSample(EngineVoice v, double dt)
        {
            double range = Math.Max(1, v.RedlineRpm - v.IdleRpm);
            double frac = Math.Clamp((_rpm - v.IdleRpm) / range, 0, 1);
            double n = NextNoise();

            // Ana rotor pala vuruşu ("vop-vop"): ~5 tur/s, 4 pala = ~20 Hz. Kolektif çekildikçe
            // palalar havayı daha sert keser ve vuruş belirginleşir.
            double bladeRate = 13 + 7 * frac;
            _phase += bladeRate * dt;
            _pulseTime += dt;
            if (_phase >= 1)
            {
                _phase -= Math.Floor(_phase);
                _pulseTime = 0;
                _pulseGain = 0.7 + 0.5 * _load + n * 0.06;
            }
            _rotorLp += (n - _rotorLp) * Coef(220, dt);
            _rotorLp2 += (_rotorLp - _rotorLp2) * Coef(60, dt);
            double thumpEnv = Math.Exp(-_pulseTime / 0.022);
            double thump = (Math.Sin(2 * Math.PI * v.Resonance * _pulseTime) * 0.8 + (_rotorLp - _rotorLp2) * 3) * thumpEnv * _pulseGain;

            // Kuyruk rotoru: ana rotordan ~5 kat hızlı, daha tiz bir vızıltı.
            _tailPhase += bladeRate * 5.2 * dt;
            _tailTime += dt;
            if (_tailPhase >= 1) { _tailPhase -= Math.Floor(_tailPhase); _tailTime = 0; }
            double tail = Math.Sin(2 * Math.PI * 340 * _tailTime) * Math.Exp(-_tailTime / 0.003) * 0.25;

            // Türbin: kompresörün yüksek, ince ıslığı ve geniş bantlı jet uğultusu.
            _turbinePhase += (5200 + 1400 * frac) * dt;
            if (_turbinePhase > 1e6) _turbinePhase -= Math.Floor(_turbinePhase);
            double whine = Math.Sin(2 * Math.PI * _turbinePhase) * 0.025;
            _muffler1 += (n - _muffler1) * Coef(1400, dt);
            double roar = _muffler1 * (0.18 + 0.12 * frac);

            return thump * 1.2 + tail + whine + roar;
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
        /// <summary>Geri vites uyarı sesi: yarım saniyelik keskin bir bip (yaklaşık 1,15 kHz).</summary>
        public static short[] ReverseBeep() =>
            Render(0.5, (t, noise) =>
            {
                if (t >= 0.45) return 0;
                double env = Math.Min(1, t / 0.01) * Math.Min(1, (0.45 - t) / 0.02);
                return (Math.Sin(2 * Math.PI * 1150 * t) * 0.6 + Math.Sin(2 * Math.PI * 2300 * t) * 0.15) * env;
            }, seed: 1150);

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
        /// Tek seferlik gaz verme ("vrınn"): motor rölantiden hızla yükselir, gaz bırakılınca yavaşça
        /// rölantiye iner. Ses, sürekli motor sesiyle aynı sentezleyiciden gelir; yani her araç kendi
        /// motoruyla bağırır (dizel kamyon tok, motosiklet tiz).
        /// </summary>
        public static short[] Rev(EngineVoice voice)
        {
            if (voice == null || voice.IsSilent) return Array.Empty<short>();
            var synth = new EngineSynth(SampleRate);
            const double total = 1.1;
            int n = (int)(SampleRate * total);
            var engine = new float[n];
            double peak = voice.IdleRpm + (voice.RedlineRpm - voice.IdleRpm) * 0.6;
            const int block = 128;
            for (int i = 0; i < n; i += block)
            {
                double t = i / (double)SampleRate;
                bool throttle = t < 0.28;
                double rpm = throttle
                    ? voice.IdleRpm + (peak - voice.IdleRpm) * (1 - Math.Exp(-t / 0.12))
                    : voice.IdleRpm + (peak - voice.IdleRpm) * Math.Exp(-(t - 0.28) / 0.25);
                double amp = 0.9 * Math.Min(1, t / 0.03) * Math.Min(1, (total - t) / 0.15);
                synth.Set(voice, rpm, throttle ? 1 : 0, amp);
                synth.Render(engine, i, Math.Min(block, n - i));
            }
            var buf = new short[n];
            for (int i = 0; i < n; i++)
                buf[i] = (short)Math.Clamp(engine[i] * 0.85 * short.MaxValue, short.MinValue, short.MaxValue);
            return buf;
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
            double whinePhase = 0, gritLp = 0;
            for (int i = 0; i < n; i++)
            {
                double t = i / (double)SampleRate;
                double starter = 0;
                if (!voice.Rotor && t < 0.012)
                    starter += (rng.NextDouble() * 2 - 1) * Math.Exp(-t / 0.002) * 0.5;   // marş rölesi "tık"
                if (t < crank && !voice.Rotor)
                {
                    // Marş motoru: dişlinin vızıltılı vınlaması; her sıkıştırma zamanında motor marşı
                    // zorlar, vınlama yavaşlayıp hızlanır ("rır-rır-rır").
                    double compressions = voice.IdleRpm * 0.25 / 60.0 * Math.Max(1, voice.Cylinders) / 2.0;
                    double load = 0.5 + 0.5 * Math.Sin(2 * Math.PI * compressions * t);
                    whinePhase += (240 + 70 * load) / SampleRate;
                    double whine = Math.Sin(2 * Math.PI * whinePhase) + 0.5 * Math.Sin(4 * Math.PI * whinePhase) + 0.3 * Math.Sin(6 * Math.PI * whinePhase);
                    gritLp += ((rng.NextDouble() * 2 - 1) - gritLp) * 0.3;
                    starter += (whine * 0.11 + gritLp * 0.1) * (0.55 + 0.45 * load);
                }
                double s = engine[i] + starter;
                double fade = Math.Min(1, (total - t) / 0.1);
                buf[i] = (short)Math.Clamp(s * fade * 0.8 * short.MaxValue, short.MinValue, short.MaxValue);
            }
            return buf;
        }
    }
}
