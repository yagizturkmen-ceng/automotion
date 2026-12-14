using System;
using System.Collections.Generic;
using AutoMotion.Models;
using AutoMotion.Utilities;

namespace AutoMotion.Services
{
    /// <summary>
    /// Oyunun ses arayüzü: "korna çal", "para sesi çal" gibi OYUN kavramlarını bilir; ses aygıtı ve
    /// karıştırma işini <see cref="AudioEngine"/>'e devreder.
    ///
    /// Ses verisi hâlâ tamamen kod içinde üretiliyor (bkz. Utilities/WaveSynth.cs) - dış ses dosyası
    /// indirmek lisans/telif doğrulaması gerektirdiğinden bilinçli bir tercih. Değişen şey ÇALMA
    /// katmanı: eskiden System.Media.SoundPlayer aynı anda TEK ses çalabiliyor (her yeni çalma bir
    /// öncekini kesiyordu - 10 araçlık filoda seslerin çoğu hiç duyulmuyordu) ve yalnızca topyekûn
    /// sustur sunuyordu. Artık NAudio mikseri sayesinde sesler üst üste binebiliyor ve Ana/Efekt/
    /// Müzik seviyeleri ayrı ayrı ayarlanabiliyor.
    /// </summary>
    public class SoundEngine : IDisposable
    {
        private readonly AudioEngine _audio = new();
        private readonly Dictionary<string, CachedSound> _cache = new();
        private readonly object _cacheGate = new();

        private float _masterVolume = 0.8f;

        public bool IsMuted { get; private set; }

        /// <summary>Ses aygıtı açılabildi mi (aygıt yoksa oyun sessiz ama sorunsuz çalışır).</summary>
        public bool IsAudioAvailable => _audio.IsAvailable;

        public void ToggleMute()
        {
            IsMuted = !IsMuted;
            // Sustur, seviyeleri SIFIRLAMAZ: kullanıcının ayarladığı denge korunur, yalnızca ana
            // çıkış kısılır. Ses tekrar açılınca eski seviyeler geri gelir.
            _audio.MasterVolume = IsMuted ? 0f : _masterVolume;
            if (IsMuted) _audio.StopEngineTone();
        }

        // ------------------------------------------------------------------ seviyeler (0..1)

        public float MasterVolume
        {
            get => _masterVolume;
            set
            {
                _masterVolume = Math.Clamp(value, 0f, 1f);
                if (!IsMuted) _audio.MasterVolume = _masterVolume;
            }
        }

        public float SfxVolume
        {
            get => _audio.SfxVolume;
            set => _audio.SfxVolume = value;
        }

        public float MusicVolume
        {
            get => _audio.MusicVolume;
            set => _audio.MusicVolume = value;
        }

        // ------------------------------------------------------------------ efektler

        // Aynı sesin art arda çalmasını sınırlar: otomatik olaylardan (korna, başarı, kasa, çarpışma)
        // gelen seslerin sürekli "dit dit" diye tekrarlanmasını önler. Arayüz tıklaması serbest.
        private readonly System.Collections.Generic.Dictionary<string, long> _lastPlayed = new();
        internal static int MinIntervalMs(string key) => key switch
        {
            "click" => 0,
            _ when key.StartsWith("gearclick", StringComparison.Ordinal) => 0,
            _ when key.StartsWith("starter_", StringComparison.Ordinal) => 400,
            "crash" => 3000,
            _ when key.StartsWith("horn_", StringComparison.Ordinal) => 1500,
            _ => 5000
        };

        private void Play(string key, Func<short[]> build)
        {
            if (IsMuted) return;
            long now = Environment.TickCount64;
            lock (_lastPlayed)
            {
                if (_lastPlayed.TryGetValue(key, out long last) && now - last < MinIntervalMs(key)) return;
                _lastPlayed[key] = now;
            }

            CachedSound sound;
            lock (_cacheGate)
            {
                if (!_cache.TryGetValue(key, out sound))
                {
                    sound = new CachedSound(build(), AudioEngine.SampleRate);
                    _cache[key] = sound;
                }
            }
            _audio.PlayOneShot(sound);
        }

        public void PlayClick() =>
            Play("click", () => WaveSynth.RenderTone(1100, 28, 0.18, WaveSynth.Wave.Sine));

        public void PlaySuccess() =>
            Play("success", () => WaveSynth.Concat(
                WaveSynth.RenderTone(880, 70, 0.24, WaveSynth.Wave.Triangle),
                WaveSynth.RenderTone(1320, 110, 0.22, WaveSynth.Wave.Triangle)));

        public void PlayCash() =>
            // "Cha-ching": iki yükselen üçgen-dalga nota + hafif tiz parıltı katmanı (bozuk para hissi)
            Play("cash", () => WaveSynth.Concat(
                WaveSynth.RenderTone(1200, 70, 0.35, WaveSynth.Wave.Triangle),
                WaveSynth.Mix(
                    WaveSynth.RenderTone(1600, 100, 0.32, WaveSynth.Wave.Triangle),
                    WaveSynth.RenderTone(3200, 100, 0.10, WaveSynth.Wave.Sine))));

        public void PlayCrash() =>
            // Alçak "gövde" darbesi (sine, hızlı sönümlü) + kısa gürültü patlaması
            Play("crash", () => WaveSynth.Mix(
                WaveSynth.RenderTone(110, 180, 0.55, WaveSynth.Wave.Sine, freqEnd: 60),
                WaveSynth.RenderTone(0, 120, 0.30, WaveSynth.Wave.Noise)));

        /// <summary>Vites kolunun yuvaya oturma sesi: eskiden tiz bir kare dalga "bip"iydi, artık
        /// şanzıman türüne göre metal-metal "tak" ve gövde titreşimi (bkz. MechanicalSounds.GearClunk).</summary>
        public void PlayGearShift(GearboxStyle style = GearboxStyle.Manual) =>
            Play("gearclick_" + style, () => MechanicalSounds.GearClunk(style));

        /// <summary>Kamyon menzil değişimi: havalı valfin "pışş" sesi.</summary>
        public void PlayRangeShift() =>
            Play("gearclick_air", MechanicalSounds.AirValve);

        /// <summary>Araç ilk doğduğunda motorun marşla çalışması (motoru olmayan araçta sessiz).</summary>
        public void PlayStarter(string vehicleType)
        {
            var voice = VoiceFor(vehicleType);
            if (voice.IsSilent) return;
            Play("starter_" + vehicleType, () => MechanicalSounds.Starter(voice));
        }

        public void PlayDrift() =>
            // Tiz frekanstan pes frekansa hızlı kayan testere dalga + hafif gürültü (lastik cıyaklaması)
            Play("drift", () => WaveSynth.Mix(
                WaveSynth.RenderTone(1400, 90, 0.28, WaveSynth.Wave.Sawtooth, freqEnd: 500),
                WaveSynth.RenderTone(0, 90, 0.12, WaveSynth.Wave.Noise)));

        /// <summary>Yumuşak çift tonlu korna: kare dalganın sert "bip"i yerine, gerçek kornalar gibi
        /// aralarında büyük üçlü olan iki sinüs ve hafif bir üçgen gövde. Ağır araçlar daha pes ve uzun.</summary>
        public void PlayHorn(string vehicleType)
        {
            var (freq, durationMs, volume) = vehicleType switch
            {
                "truck" => (196.0, 340, 0.16),
                "bus" => (220.0, 320, 0.16),
                "train" => (165.0, 480, 0.16),
                "tractor" => (247.0, 260, 0.14),
                _ => (392.0, 220, 0.13)
            };

            Play("horn_" + vehicleType, () => WaveSynth.Mix(
                WaveSynth.RenderTone(freq, durationMs, volume, WaveSynth.Wave.Sine),
                WaveSynth.RenderTone(freq * 1.26, durationMs, volume * 0.8, WaveSynth.Wave.Sine),
                WaveSynth.RenderTone(freq, durationMs, volume * 0.25, WaveSynth.Wave.Triangle)));
        }

        /// <summary>Tek seferlik kısa gaz sesi - sürekli motor tonundan farklı olarak anlık bir
        /// tepki için (ör. araç sevildiğinde). Araç tipine göre perdesi değişir.</summary>
        public void PlayRev(string vehicleType)
        {
            float baseFreq = IdleFrequencyFor(vehicleType);
            if (baseFreq <= 0f) return; // motoru olmayan araç (bisiklet)

            Play("rev_" + vehicleType, () => WaveSynth.Concat(
                WaveSynth.RenderTone(baseFreq, 90, 0.26, WaveSynth.Wave.Triangle, freqEnd: baseFreq * 1.9),
                WaveSynth.RenderTone(baseFreq * 1.9, 70, 0.20, WaveSynth.Wave.Triangle, freqEnd: baseFreq * 1.2)));
        }

        // ------------------------------------------------------------------ motor sesi (sürekli)

        /// <summary>Her araç tipinin rölanti frekansı - ağır dizel pes gürler, motosiklet tiz vınlar.
        /// 0 döndürmek "bu araçta motor yok" demektir.</summary>
        public static float IdleFrequencyFor(string vehicleType) => vehicleType switch
        {
            "truck" => 62f,
            "bus" => 58f,
            "train" => 44f,
            "tractor" => 54f,
            "helicopter" => 120f,
            "motorcycle" => 150f,
            "bike" => 0f,
            _ => 88f
        };

        private readonly Dictionary<string, EngineVoice> _voices = new();

        private EngineVoice VoiceFor(string vehicleType)
        {
            lock (_voices)
            {
                if (!_voices.TryGetValue(vehicleType ?? "", out var voice))
                {
                    voice = EngineVoice.For(vehicleType ?? "");
                    _voices[vehicleType ?? ""] = voice;
                }
                return voice;
            }
        }

        /// <summary>
        /// Sürekli motor sesini günceller: aracın GERÇEK motor devri (dev/dk) ve yükü verilir, ses
        /// egzoz patlamalarından sentezlenir (bkz. EngineSynth). Devir vitese bağlı olduğu için
        /// vites yükseltince ses düşer, düşürünce bağırır.
        /// </summary>
        /// <param name="rpm">Motor devri (helikopterde türbin yüzdesi).</param>
        /// <param name="load">0 = boşta/gaz kapalı, 1 = tam gaz.</param>
        /// <param name="loudness">0 = duyulmaz, 1 = tam.</param>
        public void UpdateEngine(string vehicleType, double rpm, double load, double loudness)
        {
            var voice = VoiceFor(vehicleType);
            if (IsMuted || voice.IsSilent || rpm <= 0) { _audio.StopEngineTone(); return; }
            // 0.45 tavanı: motor sesi sürekli çaldığı için efektlerden belirgin kısık kalmalı.
            _audio.SetEngine(voice, rpm, load, Math.Clamp(loudness, 0, 1) * 0.45);
        }

        /// <summary>Devri bilinmeyen durumlar için: 0..1 oranını motorun rölanti-kırmızı bölge
        /// aralığına çevirir.</summary>
        public void UpdateEngineTone(string vehicleType, double rpmRatio, double loudness)
        {
            if (IdleFrequencyFor(vehicleType) <= 0f) { _audio.StopEngineTone(); return; }
            var voice = VoiceFor(vehicleType);
            double rpm = voice.IdleRpm + (voice.RedlineRpm - voice.IdleRpm) * Math.Clamp(rpmRatio, 0, 1);
            UpdateEngine(vehicleType, rpm, rpmRatio, loudness);
        }

        public void StopEngineTone() => _audio.StopEngineTone();

        /// <summary>Sahne tamamen boşken ses aygıtını uykuya alır (boşta CPU için - bkz.
        /// AudioEngine.Suspend). Herhangi bir ses çalınmak istendiğinde kendiliğinden uyanır.</summary>
        public void SuspendAudioDevice()
        {
            _audio.StopEngineTone();
            _audio.Suspend();
        }

        public void Dispose()
        {
            _audio.Dispose();
            lock (_cacheGate) _cache.Clear();
        }
    }
}
