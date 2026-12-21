using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using AutoMotion.Utilities;

namespace AutoMotion.Models
{
    /// <summary>Vehicle: Ezilme/esneme, durum geri bildirimi ve görsel canlılık animasyonları.</summary>
    public partial class Vehicle
    {
        // ─────────────────────────────────────────────────────────────────────────────────────────
        // EZİLME / ESNEME (squash & stretch)
        //
        // Araç yere değdiği an yayvanlaşır (enine genişler, boyuna basılır), sonra YAYLANARAK
        // toparlanır - yumuşak bir top ya da oyun hamuru gibi. Toparlanırken hedefi bir miktar aşar,
        // yani kısa bir an ince-uzun kalır; "canlı" hissini veren asıl ayrıntı bu aşma.
        //
        // Pozitif = ezilmiş (yayvan), NEGATİF = gerilmiş (ince-uzun). Eskiden değer yalnızca
        // pozitifti ve üstel sönümle sıfıra iniyordu: araç eziliyor ama geri yaylanmıyordu.
        // ─────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>Çarpma anında ulaşılabilecek en yüksek ezilme. Yüksek tutuluyor: kullanıcı
        /// isteği "yumuşak top gibi belirgin genişlesin".</summary>
        private const double MaxSquash = 0.85;

        /// <summary>Bu hızın üstündeki çarpmalar tam ezilme üretir (piksel/kare).</summary>
        private const double FullSquashSpeed = 9.0;

        /// <summary>Yayın sertliği - toparlanma süresini belirler (~0.5 sn).</summary>
        private const double SquashStiffness = 0.06;

        public double SquashAmount { get; set; } = 0;

        private double squashVelocity;

        // ─────────────────────────────────────────────────────────────────────────────────────────
        // DURUM DEĞİŞİMİ GERİ BİLDİRİMİ (3.4 / A-6)
        //
        // Duygu rozeti (😢/😰/🤕) yalnızca fare aracın üzerindeyken görünüyordu; yani araç
        // yakıtsız kaldığı ya da ağır hasar aldığı AN fark edilmiyordu - kullanıcı ancak tesadüfen
        // üzerine gelirse görüyordu. Rozeti kalıcı yapmak da istenmiyor (her araçta sürekli duran
        // rozet ekranı dağıtıyor, bilinçli olarak kaldırılmıştı).
        //
        // Çözüm ikisinin arası: durum DEĞİŞTİĞİ anda rozet kısa süre belirip solar. Böylece geçiş
        // fark edilir ama kalıcı gürültü olmaz.
        // ─────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>Durum değişiminden sonra rozetin görünürlüğü (1 = yeni değişti, 0 = solmuş).</summary>
        public double MoodPulse { get; private set; }

        /// <summary>Aracın en son bilinen hâli - değişimi yakalamak için.</summary>
        public MoodState CurrentMood { get; private set; } = MoodState.Normal;

        /// <summary>Rozetin görünür kalma süresi (60 FPS'te kare). ~2.5 saniye: fark edilecek
        /// kadar uzun, rahatsız edecek kadar değil.</summary>
        private const double MoodPulseFrames = 150;

        private void UpdateMood(double dt)
        {
            var mood = Mood.Classify(Happiness, Fuel, MaxFuel, HP, MaxHP);

            if (mood != CurrentMood)
            {
                CurrentMood = mood;
                // Yalnızca KÖTÜ bir duruma geçince rozet çıkar; düzelme sessizce olur (araç
                // iyileştiğinde ekranda rozet patlaması olması gereksiz gürültü olurdu).
                MoodPulse = mood == MoodState.Normal ? 0 : 1;
            }
            else if (MoodPulse > 0)
            {
                MoodPulse = Math.Max(0, MoodPulse - dt / MoodPulseFrames);
            }
        }

        /// <summary>Zemine/duvara çarpma anında ezilmeyi başlatır. Çarpma hızı ne kadar yüksekse
        /// araç o kadar yayvanlaşır.</summary>
        private void ApplyGroundSquash(double impactSpeed)
        {
            double target = Math.Clamp(impactSpeed / FullSquashSpeed, 0, 1) * MaxSquash;

            // Zaten eziliyorsa daha güçlü olanı kazanır (arka arkaya sekmelerde titremesin).
            if (target > SquashAmount)
            {
                SquashAmount = target;
                squashVelocity = 0;
            }
        }

        /// <summary>Ezilmeyi yay-sönümleyici ile normale döndürür: sıfıra doğru çekilir, hedefi
        /// bir miktar aşar (kısa bir esneme) ve sönerek durur. Kargo taşıyan araç daha ağır/hantal
        /// toparlanır.</summary>
        private void UpdateSquashSpring(double dt)
        {
            if (SquashAmount == 0 && squashVelocity == 0) return;

            squashVelocity += -SquashStiffness * SquashAmount * dt;
            squashVelocity *= Damp(HasCargo ? 0.90 : 0.85, dt);
            SquashAmount += squashVelocity * dt;

            // Yeterince sakinleştiyse tam olarak sıfıra otur (sonsuza kadar titremesin).
            if (Math.Abs(SquashAmount) < 0.005 && Math.Abs(squashVelocity) < 0.005)
            {
                SquashAmount = 0;
                squashVelocity = 0;
            }
        }
        public double SquashAxisIsVertical { get; set; } = 1; // 1: dikey eksende sekme (zemin), 0: yatay eksende (duvar)

        // ─────────────────────────────────────────────────────────────────────────────────────────
        // GÖRSEL CANLILIK ANİMASYONLARI
        //
        // Hepsi SADECE render katmanını etkiler - fizik/hız/çarpışma hesaplarına hiç dokunmazlar.
        // Bu ayrım bilinçli: bir animasyonun yanlış ayarlanması oyunun oynanışını asla bozmamalı.
        // Tümü kare hızından bağımsız ilerler (bkz. Utilities/Easing.cs).
        // ─────────────────────────────────────────────────────────────────────────────────────────

        /// <summary>Bu araç tipinin motoru var mı? (bisiklet hariç hepsi) - rölanti titreşimi,
        /// egzoz ve motor sesi bu bayrağa bakar.</summary>
        public bool HasEngine => Type != "bike";

        /// <summary>Rölanti titreşimi: motor çalışırken duran aracın gövdesinde hissedilen küçük
        /// dikey titreme (piksel). Duran araç eskiden TAMAMEN hareketsizdi ve bu onu "ölü bir resim"
        /// gibi gösteriyordu - masaüstü pet türünde canlılık hissinin en büyük tek kaynağı budur.
        /// Ağır dizel araçlarda (kamyon/otobüs/traktör/tren) daha yavaş ve daha belirgin,
        /// otomobil/motosikletde daha hızlı ve ince titrer.</summary>
        public double IdleShakeOffset { get; private set; }
        private double idlePhase;
        private double idleIntensity;

        /// <summary>Süspansiyon sıkışması (piksel, pozitif = gövde aşağı çökmüş). Zemine inişte
        /// darbeyle sıkışır, yay-sönümleyici ile geri açılır. SquashAmount tüm gövdeyi ezerken bu
        /// yalnızca gövdeyi tekerlekler üzerinde alçaltıp yükseltir - gerçek bir süspansiyon gibi.</summary>
        public double SuspensionOffset { get; private set; }
        private double suspensionVelocity;

        /// <summary>Doğuş (spawn) animasyonu ilerlemesi 0→1. Araç eskiden aniden beliriyordu;
        /// artık kısa bir ölçek+opaklık girişiyle "yaylanarak" sahneye giriyor.</summary>
        public double SpawnProgress { get; private set; }
        private const double SpawnDurationFrames = 22; // ~0.37 sn @60 FPS

        /// <summary>Kayıttan yüklenen araçlarda doğuş animasyonunu atlamak için (oyun zaten
        /// devam eden bir duruma geri dönüyor, her araç yeniden "doğmuş" gibi görünmemeli).</summary>
        public void SkipSpawnAnimation() => SpawnProgress = 1.0;

        /// <summary>Dönüş sinyali: -1 sol, 0 kapalı, +1 sağ. Sürüşte direksiyon girdisinden,
        /// AI'da yön değişiminden set edilir.</summary>
        public int SignalDirection { get; private set; }
        private double signalHoldTimer;
        private double signalBlinkPhase;

        /// <summary>Sinyal lambasının o anki yanık/sönük durumu (yanıp sönme fazı).</summary>
        public bool SignalLampOn { get; private set; }

        /// <summary>Geri vites lambası (beyaz) - gerçek araçlarda olduğu gibi yalnızca geri viteste
        /// ve gerçekten geri hareket ederken yanar.</summary>
        public bool IsReversing => IsDriven && Gear == -1 && !IsDragged;

        /// <summary>Ağır hasarlı araç motor bölmesinden duman çıkarır - HP barı yalnızca fare
        /// üzerine gelince göründüğü için, hasarın uzaktan da fark edilmesini sağlayan görsel ipucu.</summary>
        public bool IsSmoking => !IsDestroyed && HP > 0 && HP < MaxHP * 0.35;

        /// <summary>Bir dönüş sinyalini dışarıdan tetikler (sürüş girdisi / AI yön değişimi).</summary>
        public void TriggerSignal(int direction)
        {
            if (direction == 0) return;
            SignalDirection = Math.Sign(direction);
            signalHoldTimer = 55; // ~0.9 sn boyunca yanıp söner
        }

        /// <summary>Tüm görsel animasyon durumlarını bir kare ilerletir. Update() sonunda,
        /// fizik tamamlandıktan sonra çağrılır - böylece hız/konum değerleri o karenin nihai
        /// haliyle okunur.</summary>
        private void UpdateVisualAnimationState(double dt, bool airborne)
        {
            // ── Doğuş animasyonu
            if (SpawnProgress < 1.0)
                SpawnProgress = Math.Min(1.0, SpawnProgress + dt / SpawnDurationFrames);

            UpdateEngineRpm(dt);

            double speed = Math.Sqrt(VelocityX * VelocityX + VelocityY * VelocityY);

            // ── Rölanti titreşimi
            // Yalnızca motor çalışırken (yakıt var), araç zeminde ve neredeyse dururken hissedilir.
            // Hareket halindeyken zaten süspansiyon/tekerlek animasyonu devrede olduğundan kapanır.
            bool engineIdling = HasEngine && Fuel > 0 && !IsDragged && !airborne
                                && EdgeSide == 0 && speed < 0.7;

            idleIntensity = Easing.Approach(idleIntensity, engineIdling ? 1.0 : 0.0, 0.12, dt);

            if (idleIntensity > 0.001)
            {
                // Ağır dizel: yavaş/güçlü titreşim. Hafif benzinli: hızlı/ince titreşim.
                // Eski değerler (0.85/1.35 rad/kare, 2.7 kat harmonik, boyun %3'ü) 60 FPS'te 8-36 Hz
                // titreşim üretiyordu; harmonik kare hızını aşıp kırık bir sarsıntıya dönüşüyor,
                // bırakılıp duran araç belirgin şekilde titriyordu. Artık yavaş ve en fazla ~1 piksel.
                double freq = IsHeavyVehicle ? 0.30 : 0.45;
                double amplitude = Math.Min(Height * (IsHeavyVehicle ? 0.010 : 0.006), 1.2);

                idlePhase += freq * dt;
                if (idlePhase > 1e6) idlePhase = 0;

                // İki farklı frekansın toplamı tek bir sinüsten daha "mekanik"/düzensiz hissettirir.
                double wave = Math.Sin(idlePhase) * 0.75 + Math.Sin(idlePhase * 1.6) * 0.25;
                IdleShakeOffset = wave * amplitude * idleIntensity;
            }
            else
            {
                IdleShakeOffset = 0;
            }

            // ── Süspansiyon yayı (hedef her zaman 0 = dinlenme konumu; darbeler hızı iter)
            Easing.Spring(ref suspensionOffsetBacking, ref suspensionVelocity, 0.0,
                          stiffness: 0.22, damping: 0.14, dt);
            suspensionOffsetBacking = Math.Clamp(suspensionOffsetBacking, -Height * 0.35, Height * 0.35);
            SuspensionOffset = suspensionOffsetBacking;

            UpdateMotionLayer(dt, airborne, speed);

            // ── Dönüş sinyali yanıp sönmesi
            if (signalHoldTimer > 0)
            {
                signalHoldTimer -= dt;
                signalBlinkPhase += dt;
                // ~0.45 sn yanık / 0.45 sn sönük (gerçek bir sinyal flaşörü ritmi)
                SignalLampOn = (signalBlinkPhase % 54.0) < 27.0;
            }
            else
            {
                SignalDirection = 0;
                SignalLampOn = false;
                signalBlinkPhase = 0;
            }
        }

        private double suspensionOffsetBacking;

        /// <summary>Zemine/duvara inişte süspansiyonu sıkıştırır (darbe şiddetiyle orantılı).
        /// Squash/stretch ile aynı anda tetiklenir ama farklı bir şey anlatır: squash gövdenin
        /// esnemesi, bu ise gövdenin tekerlekler üzerine çökmesidir.</summary>
        private void ApplySuspensionImpact(double impactSpeed)
        {
            // Ağır araç aynı hızda daha çok çöker ama daha yavaş geri açılır (yay sabiti aynı,
            // itiş kütleyle ölçekli).
            double push = Math.Clamp(impactSpeed * 0.30 * Math.Sqrt(Mass), 0, 9);
            suspensionVelocity += push;
        }
    }
}
