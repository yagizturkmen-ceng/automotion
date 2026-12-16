using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using AutoMotion.Utilities;

namespace AutoMotion.Models
{
    /// <summary>
    /// Vehicle - Sanal araç (VPet'deki Pet yerine)
    /// </summary>
    public partial class Vehicle
    {
        // Pozisyon ve hareket
        public double X { get; set; }
        public double Y { get; set; }
        public double VelocityX { get; set; }
        public double VelocityY { get; set; }
        public double Angle { get; set; }

        // Araç özellikleri
        public string Type { get; set; }
        public string Emoji { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public string Color { get; set; }
        public double MaxSpeed { get; set; }
        public double Acceleration { get; set; }

        /// <summary>Kargo taşırken ivmelenme düşer - yük hissi verir (Kargo Ağırlık Fiziği).</summary>
        public double EffectiveAcceleration => HasCargo ? Acceleration * 0.55 : Acceleration;

        // Ağırlık (kütle) - gerçekçi fizik hissi için: sekme sönümlemesi, çarpışma tepkisi ve
        // fırlatma/atma davranışı bu değere göre ölçeklenir (ağır araç daha az zıplar, daha az fırlar,
        // çarpışmada hafif aracı iter, kendisi neredeyse hiç itilmez).
        public double Mass { get; set; } = 1.0;

        // Gerçek marka görseli (Araç Listesi entegrasyonu) ve tekerlek dönüş animasyonu
        public string Brand { get; set; } = "";

        /// <summary>Kümülatif kat edilen mesafe (piksel, işaretli) - render sırasında her tekerleğin
        /// KENDİ yarıçapına bölünerek gerçek "kaymadan yuvarlanma" (rolling without slipping) açısı
        /// hesaplanır. Böylece büyük tekerlekler (kamyon) aynı gövde hızında küçük tekerleklerden
        /// (motosiklet) daha yavaş döner - tek bir sabit çarpanla tüm tekerlekleri aynı hızda
        /// döndürmek yerine fiziksel olarak doğru bir his verir.</summary>
        public double WheelTravelDistance { get; set; }

        /// <summary>Tekerleğin o anki dönüş hızı (kare başına çevre yolu, işaretli). Yerde yol
        /// hızını izler; havada eskiden anında %15'e düşüyordu, artık ataletle yavaşça söner.</summary>
        public double WheelSpinRate { get; private set; }

        /// <summary>Tekerlek dönüş hızının bir sonraki değeri: yerde lastik yola tutunup birkaç
        /// karede yol hızına oturur, havada sürtünmeyle yavaş yavaş durur.</summary>
        internal static double NextWheelSpin(double current, double groundRate, bool onSurface, double dt)
            => onSurface
                ? Easing.Approach(current, groundRate, 0.45, dt)
                : current * Easing.Damp(0.985, dt);
        public bool FacingLeft { get; set; }

        /// <summary>FacingLeft'in render'daki karşılığı olan yatay ayna ölçeği (-1..1) - anlık bir
        /// -1/1 sıçraması yerine her karede hedefe doğru yumuşakça kayar. Böylece yön değişince araç
        /// aniden "ışınlanıp" ters dönmüyor, kısa ama akıcı bir geçişle çevriliyor.</summary>
        public double MirrorScaleX { get; set; } = -1;

        /// <summary>EdgeSide'a karşılık gelen gövde açısının (0/90/-90/180) yumuşatılmış hali - köşe
        /// dönüşlerinde (zemin→duvar→tavan) ani 90°'lik sıçrama yerine akıcı bir çevrilme sağlar.</summary>
        public double WallAngleSmoothed { get; set; }

        /// <summary>0 = zemin/tavan gibi (yatay) yönelim, 1 = duvar gibi (dikey) yönelim. WallAngleSmoothed
        /// ile aynı hızda hedefe kayar; köşe geçişinde HalfX/HalfY'nin ANINDA (Width/2 ↔ Height/2) yer
        /// değiştirmesi yerine bu değere göre kademeli karışır. Eskiden konum köşeye anlık "oturuyordu" -
        /// gövde 90° dönerken pozisyon zaten yeni kenarın (daha dar) yarı-genişliğine sıçrıyor, bu da
        /// aracın ekranın içine doğru ani bir adım atmış gibi görünmesine sebep oluyordu.</summary>
        public double CornerBlendSmoothed { get; set; } = -1;

        /// <summary>Sürüş sırasındaki gövde eğimi (derece) - hızlanma/frenleme kaynaklı "ağırlık
        /// aktarımı" (dive/squat) ve zeminde A/D ile viraj alırken oluşan hafif yatık duruşun
        /// toplamıdır. Sadece render katmanında `Rotation`'a eklenir, fizik/hıza dokunmaz.</summary>
        public double DriveTilt { get; set; }
        private double prevSpeedForTilt;

        /// <summary>Vites değiştirildiğinde MainWindow tarafından kısa bir süreliğine (kare sayısı)
        /// ayarlanır - bu süre boyunca motor gücü neredeyse kesilir (gerçek bir manuel şanzımanda
        /// debriyaj/vites değişimi sırasında hissedilen kısa güç kesintisi).</summary>
        public double GearShiftCooldown { get; set; }

        // Ekran kenarına tırmanma (kenar "yermiş" gibi davranır): 0=zemin, -1=sol duvar, 1=sağ duvar
        public int EdgeSide { get; set; } = 0;
        private double wanderTimer;
        private int wanderDir = 1;

        /// <summary>Bir duvar/tavan köşesinde ne kadar süredir (saniye) neredeyse hareketsiz kaldığını
        /// sayar - kenar geçiş eşiklerinin (ör. büyük/uzun araçlarda) hiç tutmayıp aracın köşede sonsuza
        /// kadar sıkışıp kalmasına karşı bir güvenlik ağı. Zemindeyken (EdgeSide==0) sıkışma sayılmaz,
        /// orada zaten AI serbestçe hareket edebiliyor.</summary>
        private double cornerStuckTimer;

        /// <summary>Bir EdgeSide (zemin/duvar/tavan) geçişinden sonra kısa bir süre yeni bir geçişi
        /// engeller. Eşiklerin hemen ötesinde (ör. tam köşede, iki araç birbirini itiştirirken veya
        /// yüksek FPS'te tek karede eşiği aşıp geri dönen büyük bir dt ile) EdgeSide her karede 0↔-1
        /// gibi ileri geri "flip-flop" yapabiliyordu - bu da WallAngleSmoothed hedefinin her karede
        /// 0°↔90° arasında zıplamasına, dolayısıyla aracın köşede hızlıca "dönüyor/takla atıyormuş"
        /// gibi görünmesine sebep oluyordu.</summary>
        private double edgeTransitionCooldown;

        /// <summary>Bir kenar geçişi başladığı anki WallAngleSmoothed değeri ve hedefe olan (en kısa
        /// yoldan hesaplanmış) toplam açı farkı - gövdenin dönüşü artık kendi ayrı zaman sabitiyle
        /// lerp'lenmiyor, doğrudan CornerBlendSmoothed'in (aracın gövdesinin ne kadarının diğer
        /// kenara "geçtiğinin" ölçüsü - ör. Width/2↔Height/2 boyut karışımında da kullanılan aynı
        /// değer) ilerleme yüzdesine bağlanıyor: gövde %70 diğer kenara geçtiyse ön taraf da tam
        /// olarak %70 oranında o kenarın açısına dönmüş olur.</summary>
        private double wallAngleFrom;
        private double wallAngleDeltaTotal;

        // Boyut ölçeği (büyüt/küçült özelliği) - değiştirildiğinde Width/Height'ı temel
        // boyutlardan yeniden hesaplar, böylece fizik/çizim kodunun geri kalanı hiç
        // değişmeden ölçeklenmiş boyutları kullanmış olur.
        private int baseWidth;
        private int baseHeight;
        /// <summary>Varsayılan doğuş büyüklüğü artık %200 - eskiden %100'de başlayan araçlar
        /// masaüstünde çok küçük/fark edilmez kalıyordu.</summary>
        public const double DefaultScale = 2.0;
        private double _scale = DefaultScale;
        public double Scale
        {
            get => _scale;
            set
            {
                _scale = Math.Clamp(value, 0.2, 4.0);
                if (baseWidth > 0)
                {
                    Width = Math.Max(6, (int)Math.Round(baseWidth * _scale));
                    Height = Math.Max(6, (int)Math.Round(baseHeight * _scale));
                }
            }
        }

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
                double freq = IsHeavyVehicle ? 0.85 : 1.35;
                double amplitude = Height * (IsHeavyVehicle ? 0.030 : 0.018);

                idlePhase += freq * dt;
                if (idlePhase > 1e6) idlePhase = 0;

                // İki farklı frekansın toplamı tek bir sinüsten daha "mekanik"/düzensiz hissettirir.
                double wave = Math.Sin(idlePhase) * 0.75 + Math.Sin(idlePhase * 2.7) * 0.25;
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

        // Sağlık ve yakıt
        public int HP { get; set; }
        public int MaxHP { get; set; }
        public double Fuel { get; set; }
        public double MaxFuel { get; set; }
        public double FuelConsumption { get; set; } = FuelRules.BaseConsumption;
        public double Mileage { get; set; }

        /// <summary>Lastik aşınması: 0 (yeni) - 100 (tamamen aşınmış). Kat edilen mesafeyle birlikte
        /// yavaşça artar, aracı hafifçe yavaşlatır (kayganlık hissi). RepairKit kullanılınca sıfırlanır
        /// (bkz. Models/Item.cs RepairKit.Use).</summary>
        public double TireWear { get; set; }

        // Durum
        public double Happiness { get; set; } = 100;
        public string State { get; set; } = "wandering"; // wandering, chasing, fleeing
        public bool IsClicked { get; set; }
        /// <summary>Tıklama animasyonunun ilerlemesi - 60 FPS karesi cinsinden (kesirli olabilir).</summary>
        public double ClickTime { get; set; }
        public double Rotation { get; set; }
        public int AnimationFrame { get; set; }

        // Sürükleme ve VPet Fizik Özellikleri
        public bool IsDragged { get; set; }
        public double DragRotation { get; set; }
        public double DragLastX { get; set; }
        public double DragLastY { get; set; }

        /// <summary>Sürüklerken Ctrl+fare tekerleği ile kullanıcının manuel ayarladığı ek döndürme
        /// (derece) - aracı düşürmeden önce yönünü elle düzeltebilmesi için (bkz. MainWindow
        /// Canvas_MouseWheel). Her yeni sürükleme başladığında sıfırlanır.</summary>
        public double DragManualRotation { get; set; }

        /// <summary>Detaylı Yıkama: zamanla yavaşça artar (0-1), araç üzerinde çamur lekesi olarak
        /// görünür; "W" tuşu basılıyken fareyle üzerine gelinip sürülünce azalır (sünger hareketi).</summary>
        public double Dirtiness { get; set; }

        // Uçuş Modu ve Kilit (Kullanılabilirlik Özellikleri)
        public bool IsFlying { get; set; }
        public bool IsLocked { get; set; }

        /// <summary>Sanal Otopark: kilitlenen araçlar rastgele durdukları yerde donmak yerine bu
        /// konuma (varsa) yumuşakça kayarak nizami şekilde park eder. -1 = atanmış slot yok.</summary>
        public double DockX { get; set; } = -1;
        public double DockY { get; set; } = -1;

        // Sürüş Modu (1:1 Kontrol) ve Vites Sistemi: oyuncu bu aracı tekil olarak kullanmaya
        // başladığında (IsDriven=true) AI durur, WASD/ok tuşları doğrudan aracı kontrol eder.
        // Vites (Gear): -1=R (geri), 0=N (boşta, güçsüz), 1-4=D (ileri viteslar, düşük vites güçlü
        // ivme/düşük tepe hız, yüksek vites zayıf ivme/yüksek tepe hız - gerçek şanzıman hissi).
        public bool IsDriven { get; set; }

        /// <summary>Sürüşte kayma oldu; çizim/ses tarafı okuyup sıfırlar.</summary>
        public bool PendingSkid { get; set; }
        public int Gear { get; set; } = 1;

        /// <summary>Bu araç tipinin gerçek şanzımanındaki ileri vites sayısı (otomobil 6, motosiklet
        /// 6, bisiklet 3, kamyon/otobüs 6 ana + Range ile 12 efektif, traktör 8). Vites arayüzü ve
        /// hız/ivme eğrileri bu değere göre orantılı ölçeklenir.</summary>
        public int TopGear { get; set; } = 6;

        /// <summary>Bu aracın gerçek dünyadaki azami hızı (km/s cinsinden, en yüksek viteste/Range
        /// Yüksek'te ulaşılır) - HUD'daki "km/s" değeri artık gerçekten bu sayıya ulaşıyor.</summary>
        public double RealTopSpeedKmh { get; set; } = 180;

        /// <summary>Ağır ticari araçlarda (kamyon/otobüs) gerçek 12 viteslik şanzımanların çoğu, ana
        /// 6 pozisyonluk bir H-yuvası + ayrı bir Düşük/Yüksek Range (aralık) anahtarından oluşur -
        /// bu iki durumu çarparak 12 vites elde edilir. Bu araç için bu anahtar var mı?</summary>
        public bool HasRangeSplitter { get; set; }

        /// <summary>Range anahtarının konumu: true=Yüksek (yol hızı), false=Düşük (çekiş/tırmanma,
        /// yarı hız ama çok daha güçlü ivme) - gerçek bir kamyon şanzımanındaki gibi.</summary>
        public bool RangeHigh { get; set; } = true;

        /// <summary>Oyuncu sert fren yaparken (MainWindow sürüş döngüsünde set edilir) true olur -
        /// render katmanında araç arkasında kısa süreli kırmızı fren lambası parıltısı için kullanılır.</summary>
        public bool IsBraking { get; set; }

        // Polis Kovalamacası: hız upgrade'i alan bir araç için sahneye çıkan polis aracı bu
        // referansı kalıcı olarak takip eder (rastgele "chasing" state'inden bağımsız).
        public bool IsPolice { get; set; }
        public Vehicle ChaseTarget { get; set; }

        /// <summary>Araç tipine göre "sürüş kişiliği" profili: ağır ticari araçlar (kamyon/otobüs/
        /// traktör/tren) daha güçlü motor freniyle "hantal" hissettirir. Vites sayısı artık her araç
        /// tipinde farklı olduğundan (bkz. TopGear), çarpanlar sabit switch yerine gerçek bir
        /// şanzımandaki gibi ORANTISAL (gear/TopGear) formüllerle hesaplanır - böylece 6 viteslik bir
        /// otomobil ile 12 efektif viteslik (6 ana x Range) bir kamyon aynı mantıkla ama kendi vites
        /// sayısına göre ölçeklenmiş şekilde doğru çalışır.</summary>
        private bool IsHeavyVehicle => Type is "truck" or "bus" or "tractor" or "train";

        /// <summary>Bu türün güç aktarma organı (gerçek dişli oranları, devir aralığı, lastik).</summary>
        public DrivetrainSpec Drive => Drivetrain.For(Type);

        /// <summary>Aralık anahtarı yoksa her zaman "Yüksek" sayılır.</summary>
        private bool EffectiveRangeHigh => !HasRangeSplitter || RangeHigh;

        /// <summary>Anlık motor devri (dev/dk). Sürülen araçta seçili vitesten, yapay zekâyla gezen
        /// araçta otomatik vites seçiminden hesaplanır; motor sesi ve devir göstergesi bunu okur.</summary>
        public double EngineRpm { get; private set; }

        /// <summary>Motor yükü 0-1 (gaz pedalı). Ses tonunun parlaklığını belirler.</summary>
        public double EngineLoad { get; private set; }

        /// <summary>Son sürüş girdisindeki gaz (-1..1). Yalnızca sürülen araçta anlamlıdır.</summary>
        public double ThrottleInput { get; private set; }

        /// <summary>Gezinen araçlar için seçilen otomatik vites (ses/gösterge).</summary>
        public int AutoGearNow { get; private set; } = 1;

        private double lastRpmSpeed;

        /// <summary>
        /// Motor devrini bir kare ilerletir. Devir motor ataletiyle hedefe kayar: gaz verince hızlı
        /// yükselir, gaz kesilince daha yavaş düşer; boşta (N) gaz verince serbestçe yükselir.
        /// </summary>
        private void UpdateEngineRpm(double dt)
        {
            var d = Drive;
            double speedKmh = Math.Sqrt(VelocityX * VelocityX + VelocityY * VelocityY) * SpeedDisplayScale;
            double target;
            double load;
            if (IsDestroyed || (HasEngine && Fuel <= 0))
            {
                target = 0;
                load = 0;
            }
            else if (IsDriven)
            {
                double throttle = Math.Abs(ThrottleInput);
                if (d.NotchControl)
                    target = Drivetrain.NotchRpm(d, Gear);
                else if (Gear == 0 || GearShiftCooldown > 0)
                    target = d.IdleRpm + (d.RedlineRpm * 0.9 - d.IdleRpm) * throttle * (Gear == 0 ? 1.0 : 0.35);
                else
                    target = Drivetrain.RpmAtSpeed(d, speedKmh, Gear, EffectiveRangeHigh);
                load = throttle;
            }
            else
            {
                int g = Drivetrain.AutoGear(d, speedKmh, true);
                AutoGearNow = g;
                target = d.NotchControl ? Drivetrain.NotchRpm(d, g) : Drivetrain.RpmAtSpeed(d, speedKmh, g, true);
                double accel = dt > 0 ? (speedKmh - lastRpmSpeed) / dt : 0;
                load = Math.Clamp(0.25 + accel * 1.5, 0, 1);
            }
            lastRpmSpeed = speedKmh;
            if (target > 0) target = Math.Min(target, d.RedlineRpm * 1.02);

            double range = Math.Max(1, d.RedlineRpm);
            double rate = target > EngineRpm ? 0.22 : 0.12;
            EngineRpm += (target - EngineRpm) * LerpK(rate, dt);
            if (Math.Abs(target - EngineRpm) < range * 0.001) EngineRpm = target;
            EngineLoad += (load - EngineLoad) * LerpK(0.15, dt);
        }

        /// <summary>Devrin kırmızı çizgiye oranı (0-1) - gösterge ve vites ışığı için.</summary>
        public double RpmFraction
        {
            get
            {
                var d = Drive;
                return d.RedlineRpm > 0 ? Math.Clamp(EngineRpm / d.RedlineRpm, 0, 1.05) : 0;
            }
        }

        /// <summary>Gaz bırakıldığında viteste kalan motor freni (kompresyon) etkisi - düşük vites
        /// güçlü/hızlı yavaşlatır (gerçek dişli oranı gibi), yüksek vites uzun süzülmeye izin verir.
        /// Ağır araçlarda (daha büyük motor/şanzıman kütlesi) motor freni belirgin daha güçlüdür.</summary>
        private double GearCoastFrictionMult(int gear)
        {
            double baseMult;
            if (gear == 0)
            {
                baseMult = 0.985; // Boşta: motor gücü yok, araç yuvarlanarak yavaşça durur
            }
            else if (gear == -1)
            {
                baseMult = 0.965;
            }
            else
            {
                double r = Math.Clamp((double)gear / Math.Max(1, TopGear), 0, 1);
                baseMult = 0.955 + 0.03 * r;
            }
            if (IsHeavyVehicle) return baseMult - 0.03; // daha hızlı yavaşlar (motor freni güçlü)
            return baseMult;
        }

        /// <summary>Geçerli vitesin izin verdiği tepe hızı döndürür (piksel/kare) - HUD'da "redline"
        /// göstergesi ve hız göstergesi için kullanılır. Artık eski soyut `MaxSpeed` (AI gezinme hız
        /// tavanı, dokunulmadı) yerine dokrudan gerçekçi `RealTopSpeedKmh` değerinden hesaplanır -
        /// TopGear'da/Range Yüksek'te HUD gerçekten o aracın gerçek km/s tavanını gösterir.</summary>
        public double CurrentGearMaxSpeed => GearMaxSpeedFor(Gear);

        /// <summary>Verilen vites için tepe hız (piksel/kare). Motor sesi gibi N'de referans gerektiren
        /// hesaplar bu yolu kullanır.</summary>
        public double GearMaxSpeedFor(int gear) =>
            Drivetrain.GearTopSpeedKmh(Drive, gear, EffectiveRangeHigh, RealTopSpeedKmh) / SpeedDisplayScale;

        /// <summary>HUD'daki "km/s" değerine çevirmek için piksel-hızı bu sayıyla çarpılır (bkz.
        /// MainWindow SpeedTxt) - iki tarafta da aynı sabit kullanılmalı ki kalibrasyon tutarlı olsun.</summary>
        public const double SpeedDisplayScale = 22.0;

        /// <summary>
        /// Sürüş modundayken her tikte çağrılır: throttle (-1..1, ileri/geri) ve strafe (-1..1,
        /// sol/sağ - helikopter/uçuş modunda dikey kontrol) girdisini geçerli vitese göre
        /// ölçeklenmiş ivme/tepe hız ile doğrudan hıza uygular (1:1 kontrol hissi).
        /// </summary>
        public void ApplyDriveInput(double throttle, double strafe, double dt = 1.0)
        {
            if (dt <= 0) dt = 1.0;

            ThrottleInput = Math.Clamp(throttle, -1, 1);
            var drive = Drive;
            double gearAccel = Acceleration * Drivetrain.AccelMultiplier(drive, Gear, EffectiveRangeHigh) * 2.5;
            double gearMaxSpeed = CurrentGearMaxSpeed;
            double dirSign = Gear == -1 ? -1.0 : 1.0; // R vitesi girdiyi ters çevirir

            // Dorse/ekipman takılıyken (kamyon/traktör) ek yük ivmeyi belirgin düşürür - gerçek bir
            // çekicinin yüklü dorseyle çok daha ağır kalkması gibi. Kargo cezasıyla (EffectiveAcceleration)
            // aynı anda uygulanabilir (ikisi de aktifse üst üste biner - gerçekçi, "hem yüklü hem çekiyor").
            double trailerPenalty = string.IsNullOrEmpty(TrailerType) ? 1.0 : 0.65;
            gearAccel *= trailerPenalty;

            // Vites değişimi sonrası kısa "debriyaj" kesintisi: motor gücü birkaç kare boyunca
            // neredeyse sıfıra iner, gerçek bir manuel şanzımanda vites geçişinde hissedilen kısa
            // güç kesintisini taklit eder.
            if (GearShiftCooldown > 0)
            {
                gearAccel *= 0.12;
                GearShiftCooldown -= dt;
            }

            // Gerçek motor tork eğrisi: düşük hızda (vites tepe hızına uzakken) güçlü ivme
            // uygulanır, tepe hıza yaklaştıkça ivme kareye orantılı olarak yumuşar - sabit güçle
            // gidip aniden tavana çarpmak yerine gerçekçi, kademeli bir hızlanma hissi verir.
            // Tork motor devrinden gelir: düşük vitesler kırmızı çizgiye hızla ulaşır ve devir
            // sınırlayıcıya dayanır; yüksek viteste düşük hızda motor boğulur (lugging). Azami hıza
            // yaklaştıkça hava direnci itişi yer, bu yüzden son vitesler kademeli olarak tavana yanaşır.
            double currentSpeed = Math.Sqrt(VelocityX * VelocityX + VelocityY * VelocityY);
            double speedKmh = currentSpeed * SpeedDisplayScale;
            double torque;
            if (drive.NotchControl)
            {
                double speedRatio = gearMaxSpeed > 0 ? Math.Clamp(currentSpeed / gearMaxSpeed, 0, 1) : 0;
                torque = Math.Max(0.08, 1.0 - speedRatio * speedRatio);
            }
            else
            {
                double rpm = Drivetrain.RpmAtSpeed(drive, speedKmh, Gear, EffectiveRangeHigh);
                double aero = RealTopSpeedKmh > 0 ? Math.Clamp(speedKmh / RealTopSpeedKmh, 0, 1) : 0;
                torque = Drivetrain.TorqueFactor(drive, rpm)
                         * Drivetrain.LugFactor(drive, speedKmh, Gear, EffectiveRangeHigh)
                         * Math.Max(0.05, 1.0 - aero * aero);
            }
            double appliedAccel = gearAccel * torque;

            steerLean = 0;
            if (Type == "helicopter" || IsFlying)
            {
                VelocityY += -throttle * appliedAccel * dirSign * dt;
                VelocityX += strafe * appliedAccel * dirSign * dt;
            }
            else
            {
                VelocityX += throttle * appliedAccel * dirSign * dt;

                // Gaz bırakılınca (throttle ~0) motor freni/yuvarlanma direnci ile akışkan bir
                // yavaşlama uygulanır - önceden hız sabit kalıp aniden duruyordu, artık gerçek bir
                // araç gibi yumuşakça yavaşlayarak süzülüyor. Motor freni vitese göre değişir: düşük
                // vitesde (küçük dişli oranı) motor kompresyonu daha güçlü hissedilir ve araç hızla
                // yavaşlar, yüksek vitesde (overdrive hissi) çok daha uzun süzülür - gerçek bir
                // şanzımanda vites düşürünce/yükseltince hissedilen fark buna benzer.
                if (Math.Abs(throttle) < 0.05)
                {
                    double engineBraking = GearCoastFrictionMult(Gear);
                    VelocityX *= Damp(engineBraking, dt);
                }

                // Zeminde A/D (strafe) artık işlevsiz değil: gövdede hafif bir viraj/manevra yatışı
                // (lean) oluşturur - gerçek bir aracın viraja girerken yaptığı küçük yatık duruş
                // hissi. Sadece görsel (Rotation'a eklenir), hıza dokunmaz.
                if (EdgeSide == 0)
                {
                    steerLean = strafe * 5.0;

                    // Direksiyon belirgin şekilde çevrildiyse dönüş sinyali yanar.
                    if (Math.Abs(strafe) > 0.35)
                        TriggerSignal(strafe > 0 ? 1 : -1);

                    // Kayma: hızlıyken direksiyon çevrilince tutuş azalır. Hız sıyrılır, gövde
                    // yana yatar ve yüksek hızda lastik cıyaklama sesi çalınır (PendingSkid).
                    if (gearMaxSpeed > 0 && Math.Abs(strafe) > 0.2)
                    {
                        double speedFrac = Math.Clamp(Math.Abs(VelocityX) / gearMaxSpeed, 0, 1);
                        double slip = Math.Abs(strafe) * speedFrac;
                        if (slip > 0.05)
                        {
                            VelocityX *= Damp(1.0 - 0.05 * slip, dt);
                            steerLean *= 1.0 + slip;
                        }
                        if (slip > 0.5) PendingSkid = true;
                    }
                }
            }

            double speed = Math.Sqrt(VelocityX * VelocityX + VelocityY * VelocityY);
            if (gearMaxSpeed > 0 && speed > gearMaxSpeed)
            {
                // Tepe hızı aşınca sert bir "duvara çarpma" gibi anında kırpmak yerine, birkaç kare
                // içinde yumuşakça tepe hıza yaklaştırılır (yumuşak limitleyici) - ani bir üst hız
                // kaynağından (çarpışma/itme eşyası) gelen fazlalık daha akıcı sönümlenir.
                // Vites düşürünce tepe hız aniden düşer; sınır kare başına en fazla %3 kadar
                // kademeli uygulanır, böylece araç gerçek bir motor freni gibi yavaşlar.
                double excess = speed - gearMaxSpeed;
                double maxDrop = gearMaxSpeed * 0.03 * dt;
                double drop = Math.Min(excess * LerpK(0.35, dt), maxDrop);
                double scale = (speed - drop) / speed;
                VelocityX *= scale;
                VelocityY *= scale;
            }

            // Ağırlık aktarımı (dive/squat): hızlanınca gövde hafifçe arkaya yaslanır (squat),
            // frenlerken/yavaşlarken öne yaslanır (dive) - gerçek bir aracın süspansiyon tepkisine
            // benzer, sadece görsel (DriveTilt render'da Rotation'a eklenir).
            double newSpeed = Math.Sqrt(VelocityX * VelocityX + VelocityY * VelocityY);
            double speedDelta = newSpeed - prevSpeedForTilt;
            prevSpeedForTilt = newSpeed;
            // İşaret yöne bağlı: sola bakan araçta da frende burun aşağı iner.
            double diveLean = Math.Clamp(-speedDelta * 26.0, -6.0, 6.0) * NoseDownSign;
            DriveTilt = diveLean + steerLean;
        }

        private double steerLean;

        // Dorse / Ekipman Sistemi: yarı dorseler (flatbed/tanker) yalnızca tır çekicisine, römorklar
        // (equipment/wagon) yalnızca tarım traktörüne takılır (bkz. TrailerHitch). Kural burada
        // zorlanır: uymayan bir dorse atanamaz (mevcut dorse yerinde kalır), "" her zaman çıkarır.
        private string trailerType = "";
        public string TrailerType
        {
            get => trailerType;
            set
            {
                if (string.IsNullOrEmpty(value)) trailerType = "";
                else if (TrailerHitch.CanTow(Type, Brand, value)) trailerType = value;
            }
        }

        /// <summary>Dorseyi takmayı dener; araç bu dorseyi çekemiyorsa false döner ve hiçbir şey değişmez.</summary>
        public bool TryAttachTrailer(string trailer)
        {
            if (!TrailerHitch.CanTow(Type, Brand, trailer)) return false;
            trailerType = trailer;
            return true;
        }

        public static readonly Dictionary<string, (string label, string emoji)> TrailerCatalog = new()
        {
            { "flatbed", ("Açık Kasa Dorse", "🚛") },
            { "tanker", ("Tanker Dorse", "🛢️") },
            { "equipment", ("Tarım Römorku 1", "🌾") },
            { "wagon", ("Tarım Römorku 2", "🌾") }
        };

        /// <summary>Dorsenin arayüzde gösterilecek (yerelleştirilmiş) adı. Katalogdaki Türkçe ad
        /// sözlükte karşılığı yoksa kullanılan yedektir.</summary>
        public static string TrailerLabel(string trailerType)
        {
            if (string.IsNullOrEmpty(trailerType)) return "";
            string fallback = TrailerCatalog.TryGetValue(trailerType, out var info) ? info.label : trailerType;
            return Services.Loc.TOrDefault($"trailer.{trailerType}", fallback);
        }

        // Yan Saklanma ve Kargo/Hedef Özellikleri (VPet ve Görevler için)
        public bool IsSideHidden { get; set; }
        public string HiddenDirection { get; set; } = "";
        public double TargetX { get; set; } = -1;
        public double TargetY { get; set; } = -1;
        public bool HasCargo { get; set; }
        public bool IsWet { get; set; }

        /// <summary>Açıkken kargo/hedef navigasyonu düz vektör-yönelme yerine bir Q-learning ajanı
        /// (bkz. QLearningAgent, UpdateLearningNavigation) tarafından yönetilir - araç zamanla
        /// (tekrarlanan teslimatlarla) duvara çarpmadan hedefe ulaşmayı öğrenir. Kalıcı değildir:
        /// öğrenilen Q-tablosu yalnızca bellekte tutulur, kayıt/yükleme veya uygulama yeniden
        /// başlatıldığında sıfırlanır (bilinçli kapsam sınırlaması).</summary>
        public bool UseLearningAI { get; set; }
        private QLearningAgent learningAgent;
        private int lastLearningState = -1;
        private int lastLearningAction = -1;
        private double lastLearningDistance = -1;
        private double learningDecisionTimer;
        public string NeonColor { get; set; } = "#00E5FF";

        // Gelişmiş Seçim ve Rota Özellikleri
        public string Name { get; set; } = "";
        public List<Point> CustomPath { get; set; } = new();

        /// <summary>Hedef pimi yalnızca kullanıcı Shift ile yol çizdiğinde gösterilir; sistem yolları (kapı, çağırma, gezinme) gizli kalır.</summary>
        public bool RoutePinVisible { get; set; }

        private static readonly Dictionary<string, string> TypeLabelsTr = new()
        {
            { "car", "Otomobil" }, { "truck", "Kamyon" }, { "bus", "Otobüs" },
            { "bike", "Bisiklet" }, { "motorcycle", "Motosiklet" }, { "train", "Tren" },
            { "helicopter", "Helikopter" }, { "tractor", "Traktör" }
        };

        /// <summary>"Aktif Araçlar" listesinde ismin altında/yanında gösterilecek model etiketi -
        /// çizilmiş bir model varyantı varsa ("Lüks Sedan" gibi) onu, yoksa aracın genel Türkçe
        /// tipini döndürür. Kullanıcı aracı hiç yeniden adlandırmadıysa (Name boş/"İsimsiz" kalırsa)
        /// listede tek başına emoji görünüp hangi aracın hangisi olduğu anlaşılmıyordu.</summary>
        public string DisplayModel
        {
            get
            {
                var visual = VehicleVisuals.Get(Type, Brand);
                if (visual != null) return visual.Label;
                return TypeLabelsTr.TryGetValue(Type, out var label)
                    ? Services.Loc.TOrDefault($"vehicle.type.{Type}", label)
                    : Type;
            }
        }

        // Upgrade ve Dekorasyon Sistemi
        public List<string> Upgrades { get; set; } = new();
        public List<string> Decorations { get; set; } = new();

        public bool IsDestroyed { get; private set; }

        /// <summary>
        /// Bozulan Araç Çekicisi: HP sıfırlanan araç anında silinmez, kısa bir "çekiliyor" süresi
        /// (grace period) boyunca solarak ekranda kalır - -1 = henüz çekilmiyor.
        /// </summary>
        public double TowCountdown { get; set; } = -1;
        /// <summary>Çekici sayacının kurulup kurulmadığı (sayaç kesirli adımlarla 0'ın altına inebildiği için ayrı tutulur).</summary>
        public bool TowStarted { get; set; }
        public const double TowDurationFrames = 90; // ~1.5 sn (60 FPS karesi cinsinden)

        /// <summary>Ekran duvarına çarpıp sekince tetiklenir (ses efekti bağlamak için).</summary>
        public event Action OnWallBounce;

        /// <summary>Sürükle-bırak sonrası (veya fare yakalamasının beklenmedik kaybı durumunda)
        /// çağrılır: EdgeSide'ı zemin moduna sıfırlar VE önceki kenarın (ör. tavan = 180°, duvar =
        /// ±90°) gövde açısını da zemin açısına (0°) doğru akıcı bir geçişle sıfırlar. Önceden
        /// yalnızca "vehicle.EdgeSide = 0" atanıyordu; bu, normal kenar-geçiş algılama bloğunun
        /// (Update() içindeki edgeSideBeforeTransition karşılaştırması) "gerçekten değişti" farkını
        /// hiç göremediği bir dıştan-atama olduğundan WallAngleSmoothed asla güncellenmiyordu - araç
        /// tavandan/duvardan tutulup zemine bırakılınca kalıcı olarak ters/yan görünüyordu.</summary>
        public void ResetEdgeStateAfterDrag() => ResetEdgeToGround();

        /// <summary>
        /// EdgeSide'ı zemin moduna sıfırlarken gövde açısını (WallAngleSmoothed) da 0°'ye doğru
        /// akıcı bir geçişe sokar.
        ///
        /// Update() dışından YA DA Update() içindeki normal kenar-geçiş bloğunun DIŞINDAN yapılan
        /// her "EdgeSide = 0" ataması bu metottan geçmelidir. Aksi halde geçiş algılama bloğu
        /// (edgeSideBeforeTransition karşılaştırması) değişimi hiç göremez, wallAngleFrom/
        /// wallAngleDeltaTotal güncellenmez ve araç zeminde kalıcı olarak TERS (tavandan geldiyse
        /// 180°) veya YAN (duvardan geldiyse ±90°) görünür.
        ///
        /// Bu hata uygulama çalıştırılarak gözlendi: otomatik hareket kapalıyken duvarda hareketsiz
        /// kalan araçlar "köşe sıkışma güvenlik ağı" tarafından zemine indiriliyor, ama gövde açıları
        /// duvardaki değerinde donuyordu - otomobil baş aşağı, motosiklet yan yatmış duruyordu.
        /// </summary>
        private void ResetEdgeToGround()
        {
            if (EdgeSide != 0)
            {
                double rawDelta = 0 - WallAngleSmoothed;
                rawDelta = ((rawDelta + 180) % 360 + 360) % 360 - 180;
                wallAngleFrom = WallAngleSmoothed;
                wallAngleDeltaTotal = rawDelta;
                edgeTransitionCooldown = 0.3;
            }
            EdgeSide = 0;
        }

        public Vehicle(double x, double y, string type, string brand = "")
        {
            X = x;
            Y = y;
            Type = type;
            Brand = brand;
            VelocityX = (Random.Shared.NextDouble() - 0.5) * 4;
            VelocityY = (Random.Shared.NextDouble() - 0.5) * 4;

            InitializeVehicleStats();
            Scale = DefaultScale; // baseWidth/Height InitializeVehicleStats'ta atandıktan SONRA - setter buna göre Width/Height'ı hesaplıyor
            HP = MaxHP;
            Fuel = MaxFuel * FuelRules.SpawnFraction;
            DragLastX = x;
            DragLastY = y;

            // wanderTimer varsayılan (0) olduğunda ilk AI tikinde hemen "yön değiştir" tetiklenip
            // wanderDir anında -1'e (geri) dönüyordu - araçların doğuşta hep geriye gitmesine sebep
            // olan hataydı. Başlangıçta pozitif (ileri) yönde bir süre kalmasını sağlıyoruz.
            wanderTimer = 150 + Random.Shared.Next(210);
        }

        /// <summary>
        /// Ekrandaki bir metrenin kaç piksel ettiği. Tip tablosundaki ölçünün ta kendisi
        /// (otomobil 4.5 m = 40 px), artık örtük olmaktan çıkarılıp adlandırıldı - tüm araç
        /// boyutları tek bir gerçek-dünya ölçeğine dayanıyor.
        /// </summary>
        public const double PixelsPerMetre = 40.0 / 4.5;

        private static string BrandSizeKey(string type, string brand) => $"{type}_{brand}";

        /// <summary>
        /// Marka görseli olan araçların gerçek boyutları: (uzunluk, yükseklik) metre. Her satır
        /// görselin temsil ettiği araç sınıfının tipik üretici ölçüsüdür (yanında örnek sınıf yazar).
        ///
        /// Görseller çizim tarzında olduğundan en/boy oranları gerçeğinden biraz farklıdır (ör.
        /// otobüs görseli gerçeğine göre daha tıknaz). Görseli esnetmeden hem uzunluğu hem yüksekliği
        /// gerçeğe yakın tutmak için çizim boyu uzunluğa ağırlık veren bir ortalamaya oturtulur
        /// (bkz. <see cref="FittedLengthMetres"/>): göz araçları önce boylarıyla kıyasladığı için
        /// uzunluk hatası küçük tutulur, yükseklik hatası en çok %18'e izin verilir.
        /// Görseli olmayan araçlarda doğrudan uzunluk kullanılır.
        ///
        /// Dorseler ayrı tabloda (TrailerRealLengthMetres / TrailerRealHeightMetres).
        /// </summary>
        public static readonly Dictionary<string, (double Length, double Height)> RealDimensions = new()
        {
            { "car_sedan",        (4.76, 1.43) },  // D sınıfı sedan (ör. Audi A4 sınıfı)
            { "car_sport",        (4.71, 1.44) },  // spor sedan (ör. BMW 3 Serisi sınıfı)
            { "car_luxury",       (4.94, 1.47) },  // üst orta sınıf sedan (ör. Mercedes E sınıfı)
            { "car_pickup",       (5.33, 1.82) },  // çift kabin pikap (ör. Toyota Hilux sınıfı)
            { "car_ambulance",    (5.93, 2.65) },  // yüksek tavanlı panelvan ambulans (tepe lambası dahil)
            { "truck_hauler",     (5.95, 3.95) },  // 4x2 çekici, yüksek kabin (ör. Volvo FH sınıfı)
            { "truck_rig",        (5.85, 3.95) },  // 4x2 çekici (ör. MAN TGX sınıfı)
            { "truck_freight",    (5.90, 3.95) },  // 4x2 çekici (ör. Scania R sınıfı)
            { "truck_firetruck",  (8.50, 3.30) },  // merdivenli itfaiye aracı
            { "truck_crane",     (11.40, 3.95) },  // 3 akslı mobil vinç, yol konumunda
            { "bus_coach",       (12.20, 3.80) },  // turizm otobüsü (ör. Travego sınıfı)
            { "bus_intercity",   (12.00, 3.60) },  // şehirlerarası otobüs
            { "bus_midi",         (8.50, 3.10) },  // midibüs
            { "bus_camper",       (7.40, 3.15) },  // kamyonet tabanlı motokaravan
            { "motorcycle_sport", (2.09, 1.65) },  // 1000 cc süper spor, sürücü dahil yükseklik
            { "motorcycle_race",  (2.10, 1.65) },  // 1000 cc yarış motosikleti, sürücü dahil
            { "tractor_farm",     (4.90, 3.05) },  // 150-200 hp kabinli tarım traktörü
            { "tractor_dozer",    (7.20, 3.30) },  // orta boy lastikli yükleyici, kepçe dahil
        };

        /// <summary>
        /// Görseli esnetmeden gerçek uzunluk ve yüksekliğe yakın çizim uzunluğu (metre):
        /// L = L_gerçek^(2/3) × (H_gerçek × görselOranı)^(1/3); ardından çizilen yükseklik gerçeğinin
        /// %82-118 aralığına sıkıştırılır. Görsel oranı gerçeğiyle aynıysa sonuç birebir gerçek
        /// uzunluktur. Uzunluğa ağırlık verilmesi aynı türdeki araçların gerçek boy sırasını korur
        /// (ör. 4.94 m lüks sedan, 4.71 m spor sedandan uzun görünür).
        /// </summary>
        public static double FittedLengthMetres(double realLength, double realHeight, double aspectRatio)
        {
            if (realHeight <= 0 || aspectRatio <= 0) return realLength;
            double imageLengthAtRealHeight = realHeight * aspectRatio;
            double fitted = Math.Pow(realLength, 2.0 / 3.0) * Math.Pow(imageLengthAtRealHeight, 1.0 / 3.0);
            return Math.Clamp(fitted, imageLengthAtRealHeight * 0.82, imageLengthAtRealHeight * 1.18);
        }

        /// <summary>Marka görselli bir aracın ekrandaki uzunluğunun karşılığı (metre); tabloda yoksa NaN.</summary>
        public static double DrawLengthMetresFor(string type, string brand)
        {
            if (!RealDimensions.TryGetValue(BrandSizeKey(type, brand), out var dim)
                && !VehicleVisuals.TryGetPackDimensions(type, brand, out dim)) return double.NaN;
            var visual = VehicleVisuals.Get(type, brand);
            return FittedLengthMetres(dim.Length, dim.Height, visual?.AspectRatio ?? 0);
        }

        /// <summary>
        /// Dorse/römork gerçek uzunlukları (metre). Araç tablosuyla AYNI yerde tutuluyor ki bir
        /// görsel değişince tek noktadan düzeltilebilsin. Dorseler ayrı bir çizim yolundan
        /// (bkz. MainWindow.DrawTrailerImage) boyutlanır.
        /// </summary>
        public static readonly Dictionary<string, double> TrailerRealLengthMetres = new()
        {
            { "flatbed",   13.6 },  // standart lowbed/açık yarı-römork (yüklü)
            { "tanker",    12.0 },  // akaryakıt tankeri
            { "wagon",      7.0 },  // tandem akslı damperli römork, çeki oku dahil
            { "equipment",  6.0 },  // tek akslı ekipman römorku, çeki oku dahil
        };

        /// <summary>Dorselerin gerçek yükseklikleri (metre, yük dahil).</summary>
        public static readonly Dictionary<string, double> TrailerRealHeightMetres = new()
        {
            { "flatbed",   3.6 },
            { "tanker",    3.7 },
            { "wagon",     3.0 },
            { "equipment", 2.4 },
        };

        /// <summary>Dorsenin çizim uzunluğu (metre): araçlarla aynı oturtma.</summary>
        public static double TrailerDrawLengthMetres(string trailerType, double aspectRatio)
        {
            if (!TrailerRealLengthMetres.TryGetValue(trailerType, out double length)) return double.NaN;
            TrailerRealHeightMetres.TryGetValue(trailerType, out double height);
            return FittedLengthMetres(length, height, aspectRatio);
        }

        private void InitializeVehicleStats()
        {
            // Boyutlar gerçek dünya uzunluk oranlarına göre hesaplanır (referans: otomobil ≈ 4.5m = 40px,
            // yani ~8.89 px/m). Her tipin eski en/boy oranı korunarak sadece gerçekçi göreli büyüklük
            // uygulanmıştır - artık bir kamyon otomobilden, bir otobüs/tren kamyondan küçük görünmüyor.
            // Kütle (mass) gerçek ağırlık sıralamasına göre: bisiklet/motor çok hafif, otomobil
            // referans (1.0), kamyon/otobüs/traktör belirgin ağır, tren en ağır.
            var stats = new Dictionary<string, (string emoji, int w, int h, string color, double speed, double accel, int hp, int fuel, double mass, int topGear, double realTopKmh, bool splitter)>
            {
                // realTopKmh: gerçek dünya azami hız yaklaşık değerleri. topGear: gerçek şanzıman
                // vites sayısı (kamyon/otobüs 6 ana + Range Düşük/Yüksek = 12 efektif vites).
                { "car",        ("🚗", 40, 25, "#FF6B6B", 2.0, 0.16, 100, 100, 1.0, 6, 200, false) },   // ~4.5m, 6 viteslik manuel
                { "truck",      ("🚚", 71, 36, "#4ECDC4", 1.5, 0.13, 150, 150, 3.0, 6, 120, true) },    // ~8.0m, 6x2 Range = 12 vites
                { "bus",        ("🚌", 107, 54, "#FFE66D", 1.2, 0.10, 120, 120, 3.5, 6, 100, true) },   // ~12.0m, 6x2 Range = 12 vites
                { "bike",       ("🚲", 16, 11, "#95E1D3", 2.5, 0.22, 70, 80, 0.3, 3, 40, false) },      // ~1.8m, 3 vitesli göbek, sprintte ~40 km/s
                { "motorcycle", ("🏍️", 20, 13, "#F38181", 3.0, 0.30, 80, 90, 0.5, 6, 260, false) },     // ~2.2m, 6 viteslik sekans şanzıman
                { "train",      ("🚂", 178, 89, "#696969", 1.0, 0.08, 200, 200, 6.0, 8, 140, false) },  // ~20.0m, 8 kademeli gaz (throttle notch)
                { "helicopter", ("🚁", 107, 107, "#A8E6CF", 2.2, 0.18, 110, 100, 2.0, 4, 250, false) },  // ~12.0m (pervane açıklığı)
                { "tractor",    ("🚜", 37, 25, "#2ECC71", 1.3, 0.14, 130, 110, 2.5, 8, 42, false) }     // ~4.2m (gövde), 8 viteslik ağır şanzıman
            };

            if (stats.TryGetValue(Type, out var stat))
            {
                Emoji = stat.emoji;
                baseWidth = stat.w;
                baseHeight = stat.h;

                // Tip tablosu doğru ORANI veriyor ama tipin İÇİNDEKİ farkları göz ardı ediyordu:
                // midi otobüs (8.5 m) ile turizm otobüsü (12.5 m) aynı boyda çiziliyordu. Marka
                // görseli olan araçlarda gerçek uzunluk kullanılıp boyut ona göre düzeltilir.
                double metres = DrawLengthMetresFor(Type, Brand);
                if (!double.IsNaN(metres) && baseWidth > 0)
                {
                    int scaledWidth = Math.Max(6, (int)Math.Round(metres * PixelsPerMetre));
                    double factor = scaledWidth / (double)baseWidth;
                    baseHeight = Math.Max(4, (int)Math.Round(baseHeight * factor));
                    baseWidth = scaledWidth;
                }

                Width = baseWidth;
                Height = baseHeight;
                Color = stat.color;
                MaxSpeed = stat.speed;
                Acceleration = stat.accel;
                MaxHP = stat.hp;
                MaxFuel = stat.fuel;
                Mass = stat.mass;
                // Vites sayısı güç aktarma organı tablosundan gelir (bkz. Drivetrain) - iki tablo
                // ayrışırsa gösterge ile hız eğrisi farklı vites sayısı görürdü.
                TopGear = Drivetrain.For(Type).ForwardGears > 0 ? Drivetrain.For(Type).ForwardGears : stat.topGear;
                RealTopSpeedKmh = stat.realTopKmh;
                HasRangeSplitter = stat.splitter;
            }
        }

        /// <summary>Ekranın bir kenarına tırmanmış araç 90° döndürülmüş çizilir (bkz. WallAngleSmoothed):
        /// duvardayken gövdenin YATAY kapladığı yarı-genişlik artık Width/2 değil Height/2, DİKEY
        /// kapladığı yarı-yükseklik ise Height/2 değil Width/2 olur. Fizik eskiden bunu hesaba
        /// katmadığı için araç duvara yapışmak yerine (Width-Height)/2 kadar boşlukta duruyor, tavana
        /// geçerken de gövdenin bir kısmı ekranın dışına taşıyordu.</summary>
        private bool OnVerticalWall => EdgeSide == -1 || EdgeSide == 1;
        private double HalfX => OnVerticalWall ? Height / 2.0 : Width / 2.0;
        private double HalfY => OnVerticalWall ? Width / 2.0 : Height / 2.0;

        /// <summary>Kare hızından bağımsız üstel sönümleme: "60 FPS'te kare başına k ile çarp"
        /// davranışını, geçen gerçek süreye (dt kare) göre birebir aynı sonucu verecek şekilde uygular.</summary>
        private static double Damp(double perFrameFactor, double dt) => Math.Pow(perFrameFactor, dt);

        /// <summary>Kare hızından bağımsız doğrusal yaklaşma (lerp) katsayısı.</summary>
        private static double LerpK(double perFrameK, double dt) => 1.0 - Math.Pow(1.0 - perFrameK, dt);

        /// <summary>Araç şu an içinde bulunduğu kenarın (zemin/duvar/tavan) yüzeyine değmiyorsa true.
        /// Hem AI'nin havada devreye girmemesi hem de tekerleklerin havadayken yuvarlanmaması için
        /// tek bir kaynaktan hesaplanır.</summary>
        private bool IsAirborne(double canvasWidth, double canvasHeight, double activeWinTop, double activeWinLeft, double activeWinRight)
        {
            if (EdgeSide == 0)
            {
                double groundY = canvasHeight - HalfY;
                if (WindowPlatforms.TryFindUnder(currentPlatforms, X, Y + HalfY, 8, out var p))
                    groundY = Math.Min(groundY, p.Top - HalfY);
                return Y < groundY - 5;
            }
            if (EdgeSide == 2) return Y > HalfY + 5;

            double wallX = EdgeSide == -1 ? HalfX : canvasWidth - HalfX;
            return Math.Abs(X - wallX) > 5;
        }

        public void Update(int gameTime, List<Vehicle> otherVehicles, List<Obstacle> obstacles, double canvasWidth = 1200, double canvasHeight = 800, double activeWinTop = -1, double activeWinLeft = -1, double activeWinRight = -1, bool autoMoveEnabled = true, double dt = 1.0, double elapsedSeconds = 0, double dirtMultiplier = 1.0, double fuelMultiplier = 1.0, Func<double, double> floorAt = null,
            IReadOnlyList<WindowPlatform> platforms = null)
        {
            roamCanvasWidth = canvasWidth;
            roamCanvasHeight = canvasHeight;
            // Zemin olabilecek pencere kenarları: masaüstündeki tüm görünür pencereler (platforms) ya da
            // eski çağrılar için yalnızca tek bir aktif pencere.
            currentPlatforms = platforms
                ?? (activeWinTop > 0 ? new[] { new WindowPlatform(-1, activeWinLeft, activeWinRight, activeWinTop) } : null);

            if (canvasWidth <= 0) canvasWidth = 1200;
            if (canvasHeight <= 0) canvasHeight = 800;
            if (dt <= 0) dt = 1.0;

            // NaN/Infinity Kurtarma: bir bölme hatası (ör. iki aracın tam aynı noktaya denk gelip
            // mesafe sıfır çıkması) X/Y/Velocity'ye NaN sızdırırsa, araç köşede sonsuza kadar donup
            // titriyormuş gibi kalırdı - üstelik "Köşe Sıkışma Güvenlik Ağı" bile bunu kurtaramazdı,
            // çünkü NaN < 0.3 gibi karşılaştırmalar HER ZAMAN false döner ve sayaç hiç işlemezdi. Bu
            // yüzden konum/hız değerleri her karede en başta kontrol edilip, bozulmuşsa ekranın
            // ortasına, sıfır hızla geri getirilir.
            if (double.IsNaN(X) || double.IsNaN(Y) || double.IsInfinity(X) || double.IsInfinity(Y)
                || double.IsNaN(VelocityX) || double.IsNaN(VelocityY) || double.IsInfinity(VelocityX) || double.IsInfinity(VelocityY))
            {
                X = canvasWidth / 2.0;
                Y = canvasHeight / 2.0;
                VelocityX = 0;
                VelocityY = 0;
                // Gövde açısı da sıfırlanmalı (bkz. ResetEdgeToGround) - aksi halde kurtarılan araç
                // ekranın ortasında ters/yan duruyordu.
                ResetEdgeToGround();
            }

            // Çoklu-monitör modunda her ekranın çözünürlüğü/konumu farklı olabileceğinden tek bir
            // global "zemin" (canvasHeight) yanlış olurdu - ikincil ekranlarda araçlar sahte bir
            // zeminde havada asılı kalır ya da gerçek zeminin altına batardı. floorAt verildiğinde
            // (bkz. MainWindow.FloorYForX) aracın KENDİ X konumuna karşılık gelen ekranın taban
            // çizgisi kullanılır; tek monitör modunda floorAt null'dur ve eski davranış korunur.
            double effectiveFloorY = floorAt != null ? floorAt(X) : canvasHeight;

            if (IsDestroyed)
            {
                // Çekiliyor (tow) süresince araç hareketsiz kalır, sadece görsel olarak solar
                VelocityX = 0;
                VelocityY = 0;
                return;
            }

            if (IsSideHidden)
            {
                // Yan saklanma durumunda dur
                VelocityX = 0;
                VelocityY = 0;
                Rotation = 0;
                return;
            }

            if (IsLocked && !IsDragged)
            {
                // Sanal Otopark: atanmış bir garaj slotu varsa oraya yumuşakça kayar, yoksa
                // (eski davranış) olduğu yerde donar.
                if (DockX >= 0 && DockY >= 0)
                {
                    double dx = DockX - X;
                    double dy = DockY - Y;
                    double dist = Math.Sqrt(dx * dx + dy * dy);
                    if (dist > 2)
                    {
                        VelocityX = Math.Clamp(dx * 0.12, -3, 3);
                        VelocityY = Math.Clamp(dy * 0.12, -3, 3);
                        X += VelocityX * dt;
                        Y += VelocityY * dt;
                        FacingLeft = VelocityX < -0.1;
                    }
                    else
                    {
                        X = DockX;
                        Y = DockY;
                        VelocityX = 0;
                        VelocityY = 0;
                    }
                }
                else
                {
                    VelocityX = 0;
                    VelocityY = 0;
                }
                return;
            }

            if (IsDragged)
            {
                // Sürüklenirken VelocityX/Y ARTIK sıfırlanmıyor: bu değerler MouseMove sırasında
                // fare hareketinden fırlatma (fling) hızı olarak hesaplanıyor (bkz. Canvas_MouseMove).
                // Eskiden burada her fizik karesinde 0'a sıfırlanıyordu, bu yüzden fare bırakıldığı
                // anda gerçek hız neredeyse her zaman kayboluyor, araç bırakılınca zemine "yapışmış"
                // gibi çok yavaş/geç düşüyordu. Sadece dönme (tilt/sway) efekti sıfırlanır, hareket
                // düz kalır; hız bilgisi bırakma anında olduğu gibi korunup yerçekimine devrediliyor.
                DragLastX = X;
                DragLastY = Y;
                DragRotation = 0;
                Rotation = DragManualRotation;
            }
            else
            {
                // Yakıt tüketimi
                if (Fuel > 0)
                {
                    double speed = Math.Sqrt(VelocityX * VelocityX + VelocityY * VelocityY);
                    Fuel -= FuelConsumption * (speed / 2) * dt * fuelMultiplier;
                    Mileage += speed * 0.01 * dt;
                    TireWear = Math.Min(100, TireWear + speed * 0.004 * dt);

                    // Aşınmış lastikler tutuşu azaltır - hafif ekstra sürtünme olarak hissettirilir.
                    // %100 aşınmada hızın ~%15'i her karede ekstra kaybedilir; MaxSpeed/Acceleration'a
                    // dokunulmadığı için upgrade sistemiyle çakışmaz.
                    if (TireWear > 0)
                    {
                        double wearDamp = Damp(1.0 - (TireWear / 100.0) * 0.15, dt);
                        VelocityX *= wearDamp;
                        VelocityY *= wearDamp;
                    }
                }
                else
                {
                    // Yakıt yok - hızla yavaşla
                    double noFuelDamp = Damp(0.95, dt);
                    VelocityX *= noFuelDamp;
                    VelocityY *= noFuelDamp;
                }

                // Mutluluk azal
                Happiness = Math.Max(0, Happiness - 0.05 * dt);

                // Detaylı Yıkama: zamanla yavaşça kirlenir (hız ne kadar yüksekse o kadar hızlı -
                // toz/çamur toplama hissi)
                double dirtSpeed = Math.Sqrt(VelocityX * VelocityX + VelocityY * VelocityY);
                Dirtiness = Math.Min(1.0, Dirtiness + (0.00025 + dirtSpeed * 0.00015) * dt * dirtMultiplier);

                // Sürüş Modu: oyuncu doğrudan kontrol ederken (ApplyDriveInput ile) AI/rota
                // mantığı devre dışı kalır, sadece fizik (yerçekimi/sürtünme/çarpışma) işler.
                if (!IsDriven && DriveTilt != 0)
                {
                    // Sürüşten çıkınca gövde eğimi (dive/squat/lean) yumuşakça düzleşir.
                    DriveTilt *= Damp(0.85, dt);
                    if (Math.Abs(DriveTilt) < 0.05) DriveTilt = 0;
                }

                // Yön çevirmesi ve köşe dönüşleri artık ANINDA sıçramıyor, her karede hedefe doğru
                // akıcı bir şekilde kayıyor - genel hareket hissini belirgin şekilde yumuşatır.
                double mirrorTarget = FacingLeft ? 1.0 : -1.0;
                MirrorScaleX += (mirrorTarget - MirrorScaleX) * LerpK(0.35, dt);

                // Gövde dönüşü (WallAngleSmoothed) artık CornerBlendSmoothed'e bağlı olarak, geçişin
                // GERÇEK kenar-değişim anından itibaren hesaplanıyor - bkz. aşağıdaki kenar geçiş
                // bloğu ve wallAngleFrom/wallAngleDeltaTotal alanları.
                double cornerBlendTarget = (EdgeSide == -1 || EdgeSide == 1) ? 1.0 : 0.0;
                if (CornerBlendSmoothed < 0) CornerBlendSmoothed = cornerBlendTarget;
                CornerBlendSmoothed += (cornerBlendTarget - CornerBlendSmoothed) * LerpK(0.25, dt);

                if (IsDriven)
                {
                    // hiçbir şey - VelocityX/Y zaten ApplyDriveInput tarafından ayarlandı
                }
                // Rota Takip Fiziği (Custom Pathing)
                else if (CustomPath.Count > 0)
                {
                    // Masaüstü molasındayken başka bir akış (dosya açma, pencere kapatma) rota verdiyse
                    // bu artık masaüstü gezinmesi değildir: varışta düşmez beklemesi uygulanmaz.
                    if (DesktopParkFrames > 0) CancelDesktopPark();
                    var pt = CustomPath[0];
                    double dx = pt.X - X;
                    double dy = pt.Y - Y;
                    double dist = Math.Sqrt(dx * dx + dy * dy);

                    if (dist > 15)
                    {
                        VelocityX += (dx / dist) * EffectiveAcceleration * 2.2 * dt;
                        VelocityY += (dy / dist) * EffectiveAcceleration * 2.2 * dt;

                        // Masaüstü rotasında son durağa yaklaşırken fren yapar (stop lambası yanar).
                        double pathSpeed = Math.Sqrt(VelocityX * VelocityX + VelocityY * VelocityY);
                        bool arriving = DesktopRoamRoute && CustomPath.Count == 1 && dist < 70 && pathSpeed > 1.2;
                        if (arriving)
                        {
                            double brake = Math.Pow(0.9, dt);
                            VelocityX *= brake;
                            VelocityY *= brake;
                        }
                        IsBraking = arriving;
                    }
                    else
                    {
                        CustomPath.RemoveAt(0);
                        if (CustomPath.Count == 0)
                        {
                            RoutePinVisible = false;
                            if (DesktopRoamRoute && DesktopModeActive)
                                DesktopParkFrames = 40 + Random.Shared.Next(160); // masaüstünde kısa mola
                            else
                            {
                                FreeRoamPath = false;
                                DesktopRoamRoute = false;
                            }
                        }
                    }
                }
                // Masaüstü modunda rota bitince araç düşmeden olduğu yerde park eder, sonra yeni rotaya çıkar.
                else if (DesktopParkFrames > 0)
                {
                    UpdateDesktopPark(canvasWidth, canvasHeight, dt);
                }
                else
                {
                    // Kenar (duvar) moduna göre "zemine olan mesafe" hesabı - AI/gezinme sadece
                    // yerdeyken/duvara yapışıkken çalışır, havadayken (düşerken) çalışmaz
                    // Aktif pencerenin üstünde duran araç da artık "yerde" sayılıyor (bkz. IsAirborne) -
                    // eskiden sadece ekranın en altı zemin kabul edildiğinden, bir pencerenin üstüne
                    // çıkan araç sürekli "düşüyor" sanılıp AI'si hiç çalışmıyor ve orada kıpırdamadan
                    // kalıyordu.
                    bool isFalling = Type != "helicopter" && !IsFlying
                        && IsAirborne(canvasWidth, effectiveFloorY, activeWinTop, activeWinLeft, activeWinRight);

                    // Yapay zekâ artık seyir hızına kadar sürekli sürüyor (eskiden yalnızca hız 1'in
                    // altındayken itiyordu). Fırlatılan araç ise önce sürtünmeyle yavaşlar.
                    double aiSpeed = Math.Sqrt(VelocityX * VelocityX + VelocityY * VelocityY);
                    if (!IsDriven) IsBraking = false;
                    if (autoMoveEnabled && !isFalling && aiSpeed <= CruiseSpeed * 1.4 + 0.6)
                    {
                        UpdateAI(otherVehicles, dt);
                    }
                }

                // Kırmızı/Sarı Işık yavaşlaması ve durması
                bool intentionallyBraking = false;
                foreach (var obs in obstacles)
                {
                    if ((obs.Type == "traffic_light" && (obs.State == "red" || obs.State == "yellow")) || obs.Type == "police")
                    {
                        double dx = obs.X - X;
                        double dy = obs.Y - Y;
                        double dist = Math.Sqrt(dx * dx + dy * dy);
                        if (dist < 100)
                        {
                            VelocityX *= Damp(0.65, dt);
                            VelocityY *= Damp(0.65, dt);
                            intentionallyBraking = true;
                            if (dist < 40)
                            {
                                VelocityX = 0;
                                VelocityY = 0;
                            }
                        }
                    }
                    // Masaüstü Yol Çalışması: trafik konisi tamamen durdurmaz, sadece belirgin
                    // şekilde yavaşlatır (gerçek bir şerit daralması/yol çalışması hissi)
                    else if (obs.Type == "cone")
                    {
                        double dx = obs.X - X;
                        double dy = obs.Y - Y;
                        double dist = Math.Sqrt(dx * dx + dy * dy);
                        if (dist < 60)
                        {
                            VelocityX *= Damp(0.9, dt);
                            VelocityY *= Damp(0.9, dt);
                        }
                    }
                }

                // Yerçekimi ve Sekme Fiziği (VPet gibi) - Uçuş modundaki araçlar yerçekiminden muaf
                bool followingFreeRoam = FreeRoamPath && (CustomPath.Count > 0 || DesktopParkFrames > 0);
                if (Type != "helicopter" && !IsFlying && !followingFreeRoam)
                {
                    const double gravity = 0.4;
                    // Ağır araçlar sekmede enerjiyi daha çok yutar (daha az zıplar), hafif araçlar
                    // (bisiklet/motor) daha canlı/zıplak sekiyor - gerçek kütle hissi için.
                    double bounce = -MotionComfort.Damp(Math.Clamp(0.45 / Math.Sqrt(Mass), 0.18, 0.75));
                    double friction = IsWet ? 0.994 : 0.98;

                    // Kenar tırmanma modunu belirle: ekranın DÖRT kenarının hepsi "zemin" gibi
                    // tırmanılabilir (0=zemin, -1=sol duvar, 1=sağ duvar, 2=tavan/üst kenar) - araçlar
                    // artık tam bir çevre turu atarak (zemin→duvar→tavan→diğer duvar→zemin) ekranın
                    // her kenarında gezinebiliyor. Geçiş anında konum, o kenara ANINDA sabitlenir -
                    // aksi halde (özellikle uzun araçlarda, ör. tır) gövde bir sonraki karede 90°
                    // dönerken henüz kenara ulaşmamış oluyor, bu da aracın bir kısmının dönüş
                    // sırasında ekranın dışında/boşlukta kalıp görünmemesine sebep oluyordu.
                    // NOT: Geçişlerde konum artık ANINDA (Height/2.0 gibi) sabitlenmiyor - CornerBlendSmoothed
                    // henüz eski yönelime yakın olduğundan halfXSmoothed/halfYSmoothed geçiş anında ESKİ
                    // yarı-genişliğe çok yakın kalır (sıçrama yok), sonraki karelerde WallAngleSmoothed ile
                    // AYNI hızda yeni kenarın yarı-genişliğine doğru akıcı şekilde kayar. Eskiden burada
                    // doğrudan Height/2.0 yazıldığından (Width genelde Height'ten büyük olduğu için) araç
                    // geçiş anında aniden ekranın İÇİNE doğru bir adım atmış gibi görünüyordu.
                    double halfXSmoothed = Width / 2.0 + (Height / 2.0 - Width / 2.0) * CornerBlendSmoothed;
                    double halfYSmoothed = Height / 2.0 + (Width / 2.0 - Height / 2.0) * CornerBlendSmoothed;

                    // Kenar geçişleri kısa bir bekleme süresince (bkz. edgeTransitionCooldown alanı)
                    // devre dışı - bir geçiş olur olmaz hemen tekrar tetiklenmesini (köşede "flip-flop"/
                    // görünürde dönme) engeller.
                    edgeTransitionCooldown -= dt / 60.0;
                    int edgeSideBeforeTransition = EdgeSide;

                    if (edgeTransitionCooldown <= 0)
                    {
                        if (EdgeSide == 0)
                        {
                            // Zemindeyken yatay yarı-genişlik Width/2; duvara geçtikten SONRA Height/2 olur.
                            // Zeminden gelen yatay hız (VelocityX) artık duvarın "içine/dışına" olan normal
                            // bileşen olacağından sıfırlanır - aksi halde eski yatay hız bir sonraki karede
                            // duvar sekme mantığında sahte/ani bir geri sekmeye (araç aniden zemine geri
                            // fırlıyormuş gibi bir "ters gitme" hissine) sebep oluyordu. VelocityY (araç
                            // zaten sahip olduğu dikey hız) duvar boyunca tırmanma hızı olarak korunur.
                            // Yatay hız duvara çarpıp sönmek yerine tırmanma hızına aktarılır (momentum korunur).
                            if (X <= Width / 2 + 6) { EdgeSide = -1; X = halfXSmoothed; VelocityY = Math.Min(VelocityY, -Math.Abs(VelocityX) * 0.7); VelocityX = 0; }
                            else if (X >= canvasWidth - Width / 2 - 6) { EdgeSide = 1; X = canvasWidth - halfXSmoothed; VelocityY = Math.Min(VelocityY, -Math.Abs(VelocityX) * 0.7); VelocityX = 0; }
                        }
                        else if (EdgeSide == -1)
                        {
                            // Duvarda dikey yarı-yükseklik Width/2 (gövde dik duruyor); tavana geçince
                            // tekrar Height/2 olur.
                            //
                            // ÖNEMLİ DÜZELTME: Sol duvarda tavana doğru tırmanırken (Y azalıyor, yani
                            // VelocityY NEGATİF) araç sağa (tavan boyunca köşeden UZAĞA) devam etmeli.
                            // Eskiden burada VelocityX = VelocityY yazıyordu - negatif kalan bu değer
                            // aracı SOLA, yani tam köşenin içine doğru itiyordu; araç görünürde "geri
                            // gidiyor" ve köşede sıkışıp kalıyormuş gibi davranıyordu. Doğrusu işareti
                            // ÇEVİRMEK: VelocityX = -VelocityY.
                            if (Y <= Width / 2.0 + 6) { EdgeSide = 2; Y = halfYSmoothed; VelocityX = -VelocityY; VelocityY = 0; }
                            else if (Y >= effectiveFloorY - Width / 2.0 - 6 && VelocityY > 0.5) { EdgeSide = 0; Y = effectiveFloorY - halfYSmoothed; VelocityX = VelocityY * 0.7; VelocityY = 0; }
                            else if (X > halfXSmoothed + 40) { EdgeSide = 0; }
                        }
                        else if (EdgeSide == 1)
                        {
                            // Sağ duvarda tavana tırmanırken (VelocityY negatif) araç SOLA (tavan boyunca
                            // sağ köşeden uzağa) devam etmeli - eskiden işaret burada da ters (VelocityX =
                            // -VelocityY, pozitif çıkıp aracı köşeye geri itiyordu) idi.
                            if (Y <= Width / 2.0 + 6) { EdgeSide = 2; Y = halfYSmoothed; VelocityX = VelocityY; VelocityY = 0; }
                            else if (Y >= effectiveFloorY - Width / 2.0 - 6 && VelocityY > 0.5) { EdgeSide = 0; Y = effectiveFloorY - halfYSmoothed; VelocityX = -VelocityY * 0.7; VelocityY = 0; }
                            else if (X < canvasWidth - halfXSmoothed - 40) { EdgeSide = 0; }
                        }
                        else if (EdgeSide == 2)
                        {
                            if (X <= Width / 2 + 6) { EdgeSide = -1; X = halfXSmoothed; VelocityY = -VelocityX; VelocityX = 0; }
                            else if (X >= canvasWidth - Width / 2 - 6) { EdgeSide = 1; X = canvasWidth - halfXSmoothed; VelocityY = VelocityX; VelocityX = 0; }
                            else if (Y > halfYSmoothed + 40) { EdgeSide = 0; }
                        }

                        if (EdgeSide != edgeSideBeforeTransition)
                        {
                            edgeTransitionCooldown = 0.3;

                            // Yeni kenara geçiş başladı: o anki (henüz döndürülmemiş) açıdan yeni
                            // hedefe olan en kısa yolu bir kerelik hesaplayıp sakla - aşağıdaki blok
                            // her karede bunun üzerinden CornerBlendSmoothed'in ilerleme yüzdesi
                            // kadarını uygular.
                            double newTarget = EdgeSide switch { -1 => 90, 1 => -90, 2 => 180, _ => 0 };
                            double rawDelta = newTarget - WallAngleSmoothed;
                            rawDelta = ((rawDelta + 180) % 360 + 360) % 360 - 180;
                            wallAngleFrom = WallAngleSmoothed;
                            wallAngleDeltaTotal = rawDelta;
                        }
                    }

                    // Gövde dönüşünü doğrudan CornerBlendSmoothed'in (yukarıda bu karede zaten
                    // güncellenmiş) ilerleme yüzdesine bağlar: araç %70 diğer kenara "geçtiyse" ön
                    // taraf da tam %70 oranında o kenarın açısına dönmüş olur. cornerBlendTarget 1 ise
                    // (duvara doğru geçiş) ilerleme CornerBlendSmoothed'in kendisi, 0 ise (duvardan
                    // uzaklaşma) tersidir (1 - CornerBlendSmoothed).
                    double angleProgress = cornerBlendTarget >= 0.5 ? CornerBlendSmoothed : (1.0 - CornerBlendSmoothed);
                    WallAngleSmoothed = wallAngleFrom + wallAngleDeltaTotal * angleProgress;

                    if (EdgeSide == 0)
                    {
                        // Pencereyle birlikte taşınma: üstünde durduğu pencere kaydıysa araç da aynı
                        // miktar kayar. Eskiden araç yerinde kalıyordu; pencere yukarı çekilince de
                        // 8 px'lik eşik aşıldığı için pencerenin İÇİNDEN zemine düşüyordu.
                        if (StandingOnId != 0)
                        {
                            bool stillThere = false;
                            if (currentPlatforms != null)
                            {
                                foreach (var sp in currentPlatforms)
                                {
                                    if (sp.Id != StandingOnId) continue;
                                    X += sp.DeltaX;
                                    Y += sp.DeltaY;
                                    stillThere = true;
                                    break;
                                }
                            }
                            if (!stillThere) StandingOnId = 0; // pencere kapandı/küçüldü/örtüldü: düşer
                        }

                        double groundY = effectiveFloorY - halfYSmoothed;
                        long groundPlatformId = 0;

                        // Masaüstündeki pencerelerin üst kenarları üzerinde sürüş (Window Clambering)
                        if (WindowPlatforms.TryFindUnder(currentPlatforms, X, Y + halfYSmoothed, 8, out var plat)
                            && plat.Top - halfYSmoothed < groundY)
                        {
                            groundY = plat.Top - halfYSmoothed;
                            groundPlatformId = plat.Id;
                            StandingLeft = plat.Left;
                            StandingRight = plat.Right;
                        }
                        if (Y < groundY - 5) StandingOnId = 0;
                        else StandingOnId = groundPlatformId;

                        if (Y < groundY)
                        {
                            VelocityY += gravity * dt;
                        }
                        else if (Y >= groundY)
                        {
                            Y = groundY;
                            if (Math.Abs(VelocityY) > 1.5)
                            {
                                // Ezilme, ÇARPMA anındaki hızdan hesaplanır - sekme sönümü
                                // uygulandıktan SONRAKİ hızdan değil. Eskiden sıra tersti: sert bir
                                // iniş hızı büyük ölçüde yuttuğu için en sert düşüşler en az eziliyordu.
                                ApplyGroundSquash(Math.Abs(VelocityY));
                                ApplySuspensionImpact(Math.Abs(VelocityY));
                                if (Math.Abs(VelocityY) > 4) PendingLandingDust = Math.Abs(VelocityY);
                                VelocityY *= bounce;
                                SquashAxisIsVertical = 1;
                            }
                            else
                            {
                                VelocityY = 0;
                            }
                            // Sürüş modunda VelocityX zaten ApplyDriveInput'taki vitese-özgü motor
                            // freni/tork mantığıyla yönetiliyor - buradaki genel zemin sürtünmesi
                            // (0.98) üzerine bindiğinde iki ayrı sürtünme sistemi sessizce çakışıp
                            // gaz tepkisini beklenenden zayıf, vites farkını (M-08/coast) fark
                            // edilmez hale getiriyordu. Sürüşte bu satır artık atlanıyor.
                            if (!IsDriven || Gear == 0) VelocityX *= Damp(friction, dt); // Yerde sürtünme ile yavaşlama
                        }
                    }
                    else if (EdgeSide == 2)
                    {
                        // Tavan (üst kenar) tırmanma: yerçekimi ve "sekme" Y ekseninde (yukarı doğru
                        // çeker), hareket/sürtünme X ekseninde işler - duvar mantığının dikey aynası.
                        double ceilingY = halfYSmoothed;
                        if (Y > ceilingY)
                        {
                            VelocityY -= gravity * dt;
                        }
                        else
                        {
                            Y = ceilingY;
                            if (Math.Abs(VelocityY) > 3.0)
                            {
                                // Ezilme, ÇARPMA anındaki hızdan hesaplanır - sekme sönümü
                                // uygulandıktan SONRAKİ hızdan değil. Eskiden sıra tersti: sert bir
                                // iniş hızı büyük ölçüde yuttuğu için en sert düşüşler en az eziliyordu.
                                ApplyGroundSquash(Math.Abs(VelocityY));
                                ApplySuspensionImpact(Math.Abs(VelocityY));
                                VelocityY *= bounce;
                                SquashAxisIsVertical = 1;
                            }
                            else
                            {
                                VelocityY = 0;
                            }
                            if (!IsDriven || Gear == 0) VelocityX *= Damp(friction, dt);
                        }
                    }
                    else
                    {
                        // Duvar tırmanma: yerçekimi ve sekme X ekseninde, hareket/sürtünme Y ekseninde işler
                        double wallX = EdgeSide == -1 ? halfXSmoothed : canvasWidth - halfXSmoothed;
                        bool towardWall = (EdgeSide == -1 && X > wallX) || (EdgeSide == 1 && X < wallX);

                        if (towardWall)
                        {
                            VelocityX += gravity * EdgeSide * dt;
                        }
                        else
                        {
                            X = wallX;
                            // Eşik 1.5'ten 3.0'a: yerçekiminin her karede biriktirdiği küçük hız artık
                            // sekme döngüsü (titreme) başlatmıyor; yalnızca gerçek çarpmalar seker.
                            if (Math.Abs(VelocityX) > 3.0)
                            {
                                ApplyGroundSquash(Math.Abs(VelocityX));
                                ApplySuspensionImpact(Math.Abs(VelocityX));
                                VelocityX *= bounce;
                                SquashAxisIsVertical = 0;
                            }
                            else
                            {
                                VelocityX = 0;
                            }
                            VelocityY *= Damp(friction, dt); // Duvar boyunca sürtünme
                        }
                    }

                    // Köşe Sıkışma Güvenlik Ağı: bir duvar/tavan kenarındayken (EdgeSide != 0) uzunca
                    // bir süre neredeyse hiç hareket edemiyorsa (kenar geçiş eşikleri, özellikle uzun/
                    // geniş araçlarda, hiç tutmuyor olabilir) araç köşede sonsuza kadar donmuş kalır.
                    // Sürülmüyor/sürüklenmiyor/kilitli değilken bunu birkaç saniye sonra tespit edip
                    // zemine geri döndürür ve ondan uzağa doğru küçük bir itiş verir.
                    if (EdgeSide != 0 && !IsDriven && !IsDragged && !IsLocked && !intentionallyBraking)
                    {
                        double edgeSpeed = Math.Sqrt(VelocityX * VelocityX + VelocityY * VelocityY);
                        if (edgeSpeed < 0.3) cornerStuckTimer += dt / 60.0;
                        else cornerStuckTimer = 0;

                        if (cornerStuckTimer > 3.0)
                        {
                            cornerStuckTimer = 0;
                            // Doğrudan "EdgeSide = 0" DEĞİL: gövde açısı da zemine döndürülmeli
                            // (bkz. ResetEdgeToGround) - aksi halde araç zeminde ters/yan kalıyordu.
                            ResetEdgeToGround();
                            Y = effectiveFloorY - Height / 2.0;
                            X = Math.Clamp(X, Width / 2.0 + 20, canvasWidth - Width / 2.0 - 20);
                            VelocityX = (Random.Shared.NextDouble() - 0.5) * 4;
                            VelocityY = 0;
                        }
                    }
                    else
                    {
                        cornerStuckTimer = 0;
                    }
                }

                // Hareket
                X += VelocityX * dt;
                Y += VelocityY * dt;
                Angle = Math.Atan2(VelocityY, VelocityX);

                // Tekerlek dönüş animasyonu: kat edilen mesafe biriktirilir (açı DEĞİL) - her
                // tekerlek kendi yarıçapına göre render sırasında gerçek yuvarlanma açısını hesaplar
                // (bkz. BuildWheelVisual). Kaynak görsel SOLA bakar; SAĞA giderken tüm görsel
                // (tekerlek dahil) yatay olarak aynalanıyor - bu yüzden mesafe burada aracın KENDİ
                // burun yönündeki (ileri) işaretli bileşeniyle birikir.
                //
                // Eskiden burada toplam hızın BÜYÜKLÜĞÜ (her zaman pozitif) kullanılıyordu; bu iki
                // gerçek hataya yol açıyordu: (1) araç havada dikey olarak DÜŞERKEN bile tekerlekler
                // hızla dönüyordu (yere temas yokken yuvarlanma olamaz), (2) geri giderken tekerlekler
                // yine ileri yönde dönüyordu. Artık yuvarlanma yalnızca temas yüzeyi boyunca alınan
                // işaretli yola bağlı: zeminde/tavanda yatay hıza, duvarda dikey hıza.
                double surfaceVel = OnVerticalWall ? VelocityY : VelocityX;

                // Havadayken (serbest düşüş / uçuş) tekerlek yola değmez: ataletle dönmeye devam
                // edip yavaşça durur; yere değince hızla yol hızına oturur (bkz. NextWheelSpin).
                bool wheelsOnSurface = Type != "helicopter" && !IsFlying
                    && !IsAirborne(canvasWidth, effectiveFloorY, activeWinTop, activeWinLeft, activeWinRight);

                // Aracın burnu SOLA bakarken (aynalama yok) sola gitmek = ileri; görsel dönüş
                // saat yönünün TERSİ olmalı. Aynalama (sağa bakış) bu işareti görselde zaten ters
                // çevirdiğinden burada tek bir tutarlı kural yeterli.
                double forwardTravel = FacingLeft ? surfaceVel : -surfaceVel;
                WheelSpinRate = NextWheelSpin(WheelSpinRate, forwardTravel, wheelsOnSurface, dt);
                WheelTravelDistance += WheelSpinRate * dt;
                // Çok uzun oturumlarda değer büyümeye devam etmesin diye periyodik olarak sarılır;
                // 2π*yarıçap birimlerinde sarma tam olmaz ama görsel olarak fark edilmez (~1 derecelik hata).
                if (WheelTravelDistance < -100_000 || WheelTravelDistance > 100_000) WheelTravelDistance %= 6.2832 * 500;

                // Görselin yönü - küçük titremeyi önlemek için belirgin bir eşik kullanılır.
                // Zeminde/tavanda yatay hıza, duvarda ise dikey hıza (tırmanma yönüne) göre belirlenir.
                if (EdgeSide == 0 || EdgeSide == 2)
                {
                    if (VelocityX > 0.3) FacingLeft = false;
                    else if (VelocityX < -0.3) FacingLeft = true;
                }
                else
                {
                    if (VelocityY > 0.3) FacingLeft = false;
                    else if (VelocityY < -0.3) FacingLeft = true;
                }

                // Tıklama animasyonu sönümlemesi
                if (IsClicked)
                {
                    ClickTime += dt;
                    if (ClickTime > 30)
                    {
                        IsClicked = false;
                        ClickTime = 0;
                    }
                    Rotation = Math.Sin(ClickTime * 0.3) * 20;
                }
                else
                {
                    Rotation *= Damp(0.9, dt);
                }
            }

            // Görsel durum güncellemeleri sürükleme dalının DIŞINDA: ikisi de yalnızca zamana bağlı
            // sönümler ve araç kullanıcının elindeyken de akmaları gerekir. `else` dalının içindeyken
            // sürüklenen araçta duygu rozeti donup ekranda asılı kalıyordu (ezilme de yarı ezik
            // hâlde çakılı kalıyordu).
            UpdateSquashSpring(dt);
            UpdateMood(dt);

            // NOT: Kenara yaklaşınca "gizlenme" davranışı kaldırıldı - artık ekran kenarları
            // gerçek bir zemin gibi tırmanılabiliyor (bkz. EdgeSide mantığı yukarıda).

            // Duvar çarpışması ve ekran sınırları - sadece zemin modundaki (tırmanmayan) ve
            // uçan araçlar için geçerli; duvara tırmanan araçlar zaten yukarıdaki EdgeSide
            // fiziğiyle o kenara hizalanıyor.
            if (EdgeSide == 0 && (X - Width / 2 < 0 || X + Width / 2 > canvasWidth))
            {
                double preImpactSpeed = Math.Abs(VelocityX);
                VelocityX *= -Math.Clamp(0.7 / Math.Sqrt(Mass), 0.25, 0.85); // ağır araç duvarda daha çok enerji yutar
                X = Math.Max(Width / 2, Math.Min(canvasWidth - Width / 2, X));
                if (preImpactSpeed > 3)
                {
                    OnWallBounce?.Invoke();
                    ApplyImpactDamage(preImpactSpeed);
                }
            }

            // Dikey sınırlar da gövdenin GERÇEK (kenara göre dönmüş) yarı-yüksekliğiyle kırpılır -
            // eskiden her durumda Height/2 kullanıldığı için duvara tırmanan (90° dönmüş, dolayısıyla
            // dikeyde Width/2 yer kaplayan) araçların üst kısmı ekranın dışına taşıyordu.
            if (Y - HalfY < 0)
            {
                VelocityY = 0;
                Y = HalfY;
            }

            double groundLimitY = effectiveFloorY - HalfY;
            if (Y > groundLimitY)
            {
                Y = groundLimitY;
                if (Type != "helicopter" && !IsFlying)
                {
                    VelocityY *= -Math.Clamp(0.45 / Math.Sqrt(Mass), 0.18, 0.75);
                }
                else
                {
                    VelocityY *= -1;
                }
            }

            // Araç-araç çarpışması kaldırıldı: araçlar birbirinin içinden geçer, hasar/itme yok.

            // Helikopter uçuşu ve Uçuş Modu (VPet'teki serbest süzülme salınımı - birebir)
            // Salınım fazı kare sayısı yerine gerçek geçen süreye bağlı: 60 FPS'te "kare başına 0.05
            // radyan" = saniyede 3 radyan; kare hızı değişse de salınım hızı aynı kalsın diye.
            if ((Type == "helicopter" || IsFlying) && !IsDragged)
            {
                Y += Math.Sin(elapsedSeconds * 3.0) * 0.5 * dt;
                if (IsFlying && Type != "helicopter" && Y > effectiveFloorY * 0.65)
                {
                    // Uçuş moduna geçen kara araçları yerden yükselip süzülme irtifasına gelsin
                    VelocityY -= 0.15 * dt;
                }
            }

            // Sağlık kontrol
            if (HP <= 0)
            {
                IsDestroyed = true;
            }

            // Görsel canlılık animasyonları EN SONDA ilerletilir: rölanti titreşimi ve süspansiyon
            // o karenin NİHAİ hız/konum değerlerine bakmalı (çarpışma itmeleri ve sınır kırpmaları
            // dahil), aksi halde araç bir kare gecikmeli/yanlış durumda titrerdi.
            UpdateVisualAnimationState(dt,
                airborne: Type != "helicopter" && !IsFlying
                          && IsAirborne(canvasWidth, effectiveFloorY, activeWinTop, activeWinLeft, activeWinRight));
        }

        private IReadOnlyList<WindowPlatform> currentPlatforms;

        /// <summary>Boya rengi tonu (0-360), boyasızsa -1. "paint:NNN" dekorasyonundan okunur; eski
        /// kayıtlardaki düz "paint" mavi tona karşılık gelir. Dekorasyon listesi zaten kaydedildiği
        /// için boya kayıt dosyasında ek alan gerektirmeden kalıcıdır.</summary>
        public int PaintHue
        {
            get
            {
                foreach (var d in Decorations)
                {
                    if (d == "paint") return 210;
                    if (d.StartsWith("paint:", StringComparison.Ordinal) && int.TryParse(d.AsSpan(6), out int hue))
                        return ((hue % 360) + 360) % 360;
                }
                return -1;
            }
        }

        /// <summary>Aracı verilen tona boyar (önceki boyanın yerine geçer).</summary>
        public void Paint(int hue)
        {
            Decorations.RemoveAll(d => d == "paint" || d.StartsWith("paint:", StringComparison.Ordinal));
            Decorations.Add($"paint:{((hue % 360) + 360) % 360}");
        }

        /// <summary>Boya paletinden, aracın mevcut renginden farklı bir ton seçer.</summary>
        public static int PickPaintHue(int currentHue)
        {
            int[] palette = { 0, 25, 50, 120, 160, 195, 220, 275, 310 };
            int pick;
            do pick = palette[Random.Shared.Next(palette.Length)];
            while (pick == currentHue && palette.Length > 1);
            return pick;
        }

        /// <summary>Üstünde durulan pencerenin kimliği (0 = ekran zemini ya da havada).</summary>
        public long StandingOnId { get; set; }
        /// <summary>Üstünde durulan pencere kenarının sınırları - kenar farkındalığı için.</summary>
        public double StandingLeft { get; private set; }
        public double StandingRight { get; private set; }

        /// <summary>
        /// Tipe göre seyir hızı (piksel/kare). Eskiden yapay zekâ yalnızca hız 1'in altındayken gaz
        /// verdiği için motosikletten otobüse bütün filo aynı ~1 px/kare hızda ve "gaz-boşta-gaz"
        /// nabzıyla ilerliyordu. Artık her tipin kendi karakteri var: motosiklet çevik, otobüs ve
        /// traktör ağır; dorse ve kargo aracı yavaşlatır.
        /// </summary>
        public double CruiseSpeed
        {
            get
            {
                double baseSpeed = Type == "bike" ? 0.8 : MaxSpeed * 0.6;
                if (!string.IsNullOrEmpty(TrailerType)) baseSpeed *= 0.8;
                if (HasCargo) baseSpeed *= 0.85;
                return Math.Max(0.3, baseSpeed);
            }
        }

        /// <summary>Yapay zekânın hızı hedefe getiren denetleyicisi: kalkışta tipin ivmesiyle, frende
        /// bunun iki katıyla yaklaşır (ani sıçrama yok). Yavaşlarken fren lambası yanar, gövde de
        /// kalkışta arkaya, frende öne yaslanır.</summary>
        internal static double ApproachSpeed(double current, double target, double accel, double dt, out bool braking)
        {
            double delta = target - current;
            bool slowingDown = Math.Abs(target) < Math.Abs(current) - 0.02 || Math.Sign(target) != Math.Sign(current) && Math.Abs(current) > 0.05;
            double step = (slowingDown ? accel * 2.0 : accel) * dt;
            braking = slowingDown && Math.Abs(current) > 0.3;
            return current + Math.Clamp(delta, -step, step);
        }

        private void DriveAlongSurface(double targetSpeed, double dt)
        {
            bool alongX = EdgeSide == 0 || EdgeSide == 2;
            double current = alongX ? VelocityX : VelocityY;
            double next = ApproachSpeed(current, targetSpeed, EffectiveAcceleration * 0.6, dt, out bool braking);
            if (Math.Abs(current) < 0.15 && Math.Abs(targetSpeed) > 0.3) PendingPullAway = true;

            if (alongX) VelocityX = next; else VelocityY = next;
            IsBraking = braking;

            // Gövde eğimi: sürüş modundakiyle aynı ağırlık aktarımı (bkz. ApplyDriveInput).
            double speedDelta = Math.Abs(next) - Math.Abs(current);
            double lean = Math.Clamp(-speedDelta * 34.0, -5.0, 5.0) * NoseDownSign;
            DriveTilt += (lean - DriveTilt) * LerpK(0.25, dt);
        }

        /// <summary>Sert inişin şiddeti; çizim tarafı bunu görünce toz bulutu çıkarıp sıfırlar.</summary>
        public double PendingLandingDust { get; set; }
        /// <summary>Duruştan kalkış anı; ağır araçlar egzozdan kısa bir duman öbeği bırakır.</summary>
        public bool PendingPullAway { get; set; }

        private Vehicle aiFocus;          // kovalanan/kaçılan araç: durum değişene kadar SABİT
        private double idleFramesLeft;    // boşta bekleme (rölantide durma) süresi
        private bool edgeDecisionMade;    // pencere kenarına yaklaşınca dön/atla kararı bir kez verilir

        // ------------------------------------------------------------------ yol olayları
        /// <summary>Siren takılı araçlar (ambulans, itfaiye, polis).</summary>
        public bool HasSiren => Brand is "ambulance" or "firetruck" or "police";
        /// <summary>Siren açık: araç hızlanır, önündeki araçlar yavaşlayıp yol verir.</summary>
        public bool SirenOn { get; set; }
        private double sirenTimer = 600 + Random.Shared.Next(1200);

        /// <summary>Arızalı: araç durur, kaputtan duman çıkar. Tıklanınca ya da ~20 sn sonra onarılır.</summary>
        public bool IsBrokenDown { get; private set; }
        private double brokenFrames;
        public event Action<Vehicle> BrokeDown;
        public event Action<Vehicle> Repaired;

        /// <summary>Çarpışma anında kıvılcım efekti için (render tarafı okuyup sıfırlar).</summary>
        public bool PendingSpark { get; set; }
        public double SparkX { get; set; }
        public double SparkY { get; set; }

        /// <summary>Uzun süre üstünde durduğu pencere aracın "evi" olur; orada daha uzun park eder.</summary>
        public long HomeWindowId { get; set; }
        private double sameWindowFrames;

        /// <summary>İmleç konumu (GameCore her karede günceller; -1 = bilinmiyor).</summary>
        public static double CursorX = -1, CursorY = -1;
        /// <summary>İmleç önünü kestiğinde korna (render/ses tarafı okuyup sıfırlar).</summary>
        public bool PendingHonk { get; set; }
        private double honkCooldown;

        /// <summary>Kare başına arıza olasılığı: lastik aşınması ve kilometreyle artar, üst sınırlı.</summary>
        internal static double BreakdownChancePerFrame(double tireWear, double mileage)
        {
            double wear = Math.Clamp(tireWear / 100.0, 0, 1);
            double km = Math.Clamp(mileage / 50000.0, 0, 1);
            return 0.000004 + wear * 0.00004 + km * 0.00002; // ~60 FPS'te en kötü durumda birkaç dakikada bir
        }

        public void Repair()
        {
            if (!IsBrokenDown) return;
            IsBrokenDown = false;
            brokenFrames = 0;
            Repaired?.Invoke(this);
        }

        private void UpdateRoadEvents(double dt)
        {
            if (honkCooldown > 0) honkCooldown -= dt;

            if (HasSiren)
            {
                sirenTimer -= dt;
                if (sirenTimer <= 0)
                {
                    SirenOn = !SirenOn;
                    sirenTimer = SirenOn ? 480 + Random.Shared.Next(420) : 1200 + Random.Shared.Next(2400);
                }
            }

            if (IsBrokenDown)
            {
                brokenFrames += dt;
                if (brokenFrames > 1200) Repair(); // ~20 sn sonra kendiliğinden toparlanır
            }
            else if (EdgeSide == 0 && Math.Abs(VelocityX) > 0.3
                     && Random.Shared.NextDouble() < BreakdownChancePerFrame(TireWear, Mileage) * dt)
            {
                IsBrokenDown = true;
                SirenOn = false;
                BrokeDown?.Invoke(this);
            }

            if (StandingOnId != 0)
            {
                sameWindowFrames += dt;
                if (sameWindowFrames > 1800 && HomeWindowId != StandingOnId) HomeWindowId = StandingOnId; // ~30 sn
            }
            else sameWindowFrames = 0;
        }

        /// <summary>Arıza, siren/yol verme ve imleç kurallarını hedef hıza uygular.</summary>
        private double ApplyRoadRules(double targetSpeed, List<Vehicle> otherVehicles)
        {
            if (IsBrokenDown) return 0;
            int dir = Math.Sign(targetSpeed);
            if (SirenOn) targetSpeed *= 1.5;
            else if (dir != 0)
            {
                foreach (var other in otherVehicles)
                {
                    if (other == this || !other.SirenOn || other.IsDestroyed) continue;
                    double behind = (X - other.X) * dir; // pozitif: siren arkada
                    if (behind > 0 && behind < 260 && Math.Abs(other.Y - Y) < Math.Max(HalfY, other.HalfY) * 1.5)
                    {
                        targetSpeed *= 0.25; // yol ver
                        break;
                    }
                }
            }

            if (dir != 0 && CursorX >= 0)
            {
                double ahead = (CursorX - X) * dir - HalfX;
                bool blocked = ahead > 0 && ahead < 70 && Math.Abs(CursorY - Y) < HalfY + 20;
                if (blocked) targetSpeed = 0; // imleç önünü kesince sessizce durur (korna yok)
            }
            return targetSpeed;
        }

        /// <summary>Masaüstü ikonlarının pencere-yerel dikdörtgenleri; rota seçimi bunların üstünden geçmez.</summary>
        public static IReadOnlyList<Rect> SharedRoamAvoid = System.Array.Empty<Rect>();

        /// <summary>Serbest masaüstü rotası (gezinme/ikon/pencere/dosya): bu rotadayken yerçekimi uygulanmaz.</summary>
        public bool FreeRoamPath { get; set; }
        private double roamCanvasWidth = 1200;
        private double roamCanvasHeight = 800;
        private void UpdateAI(List<Vehicle> otherVehicles, double dt)
        {
            IsBraking = false;
            UpdateRoadEvents(dt);

            if (ChaseTarget != null && !ChaseTarget.IsDestroyed)
            {
                double cdx = ChaseTarget.X - X;
                double cdy = ChaseTarget.Y - Y;
                double cdist = Math.Sqrt(cdx * cdx + cdy * cdy);
                if (cdist > 1)
                {
                    VelocityX += (cdx / cdist) * Acceleration * 1.8 * dt;
                    VelocityY += (cdy / cdist) * Acceleration * 1.8 * dt;
                }
                return;
            }

            if (TargetX > 0 && TargetY > 0)
            {
                if (UseLearningAI)
                {
                    UpdateLearningNavigation(dt);
                    return;
                }

                // Hedefe varış: eskiden tam hızla gidip noktada aniden duruyordu. Artık yaklaştıkça
                // yavaşlıyor (arrive davranışı).
                double dx = TargetX - X;
                double dy = TargetY - Y;
                double dist = Math.Sqrt(dx * dx + dy * dy);
                if (dist > 15)
                {
                    double desired = Math.Min(CruiseSpeed * 1.5, dist * 0.04 + 0.2);
                    double vx = ApproachSpeed(VelocityX, dx / dist * desired, EffectiveAcceleration, dt, out bool bx);
                    double vy = ApproachSpeed(VelocityY, dy / dist * desired, EffectiveAcceleration, dt, out bool by);
                    VelocityX = vx;
                    VelocityY = vy;
                    IsBraking = bx || by;
                }
                else
                {
                    VelocityX = 0;
                    VelocityY = 0;
                }
                return;
            }

            if (Random.Shared.NextDouble() < 0.003 * dt)
            {
                double roll = Random.Shared.NextDouble();
                State = roll < 0.7 ? "wandering" : (roll < 0.85 ? "chasing" : "fleeing");
                // Hedef araç durum başına BİR KEZ seçilir. Eskiden her karede rastgele başka bir araç
                // seçildiği için kovalayan araç yön titremesiyle bir o yana bir bu yana çekiliyordu.
                aiFocus = null;
                if (State != "wandering" && otherVehicles.Count > 1)
                {
                    var candidates = otherVehicles.Where(v => v != this && !v.IsDestroyed).ToList();
                    if (candidates.Count > 0) aiFocus = candidates[Random.Shared.Next(candidates.Count)];
                }
            }

            if ((State == "chasing" || State == "fleeing") && aiFocus != null && !aiFocus.IsDestroyed)
            {
                double dx = aiFocus.X - X;
                double dy = aiFocus.Y - Y;
                double dist = Math.Sqrt(dx * dx + dy * dy);
                // dist>0 kontrolü: iki araç aynı noktadaysa bölme NaN üretirdi.
                if (State == "chasing" && dist > 0.01 && dist < 200)
                {
                    VelocityX += (dx / dist) * 0.3 * dt;
                    VelocityY += (dy / dist) * 0.3 * dt;
                    return;
                }
                if (State == "fleeing" && dist > 0.01 && dist < 150)
                {
                    VelocityX -= (dx / dist) * 0.4 * dt;
                    VelocityY -= (dy / dist) * 0.4 * dt;
                    return;
                }
            }

            // ---- Gezinme ----
            if (idleFramesLeft > 0)
            {
                // Rölantide bekleme: araç durur, sonra yoluna devam eder - "canlı" hissin çoğu bu
                // küçük duraksamalardan gelir.
                idleFramesLeft -= dt; // yukarı yuvarlama 144 Hz'de beklemeyi 2.4 kat kısaltıyordu
                DriveAlongSurface(0, dt);
                return;
            }

            wanderTimer -= dt;
            if (wanderTimer <= 0)
            {
                int previousDir = wanderDir;
                // Yeni periyotta %95 "ileri", %5 geri; ayrıca %15 ihtimalle kısa bir mola.
                wanderDir = Random.Shared.NextDouble() < 0.95 ? 1 : -1;
                wanderTimer = 150 + Random.Shared.Next(210); // ~2.5-6 saniye (60 FPS karesi cinsinden)
                if (EdgeSide == 0 && CustomPath.Count == 0 && !IsDriven && !IsDragged && !IsFlying
                    && Random.Shared.NextDouble() < RoamRules.ChanceFor(DesktopModeActive))
                {
                    if (DesktopModeActive)
                        RoamRules.FillDesktopPath(CustomPath, Random.Shared, roamCanvasWidth, roamCanvasHeight, HalfX, HalfY, SharedRoamAvoid);
                    else
                        RoamRules.FillPath(CustomPath, Random.Shared, roamCanvasWidth, roamCanvasHeight, HalfX, HalfY, SharedRoamAvoid);
                    FreeRoamPath = CustomPath.Count > 0;
                    DesktopRoamRoute = DesktopModeActive && FreeRoamPath;
                }
                bool atHome = HomeWindowId != 0 && StandingOnId == HomeWindowId;
                if (Random.Shared.NextDouble() < (atHome ? 0.45 : 0.15))
                    idleFramesLeft = (atHome ? 240 : 90) + Random.Shared.Next(150); // evinde daha uzun park eder

                if (wanderDir != previousDir && EdgeSide == 0)
                    TriggerSignal(wanderDir);
            }

            double targetSpeed = wanderDir * CruiseSpeed;

            if (EdgeSide == 0)
            {
                // Pencere kenarı farkındalığı: üstünde durduğu pencerenin ucuna yaklaşınca çoğunlukla
                // fren yapıp geri döner, bazen bilerek atlar. Eskiden kenardan habersizce düşüyordu.
                if (StandingOnId != 0)
                {
                    double lookAhead = HalfX + 14 + Math.Abs(VelocityX) * 12;
                    bool nearEdge = wanderDir > 0 ? X + lookAhead > StandingRight : X - lookAhead < StandingLeft;
                    if (nearEdge && !edgeDecisionMade)
                    {
                        edgeDecisionMade = true;
                        if (Random.Shared.NextDouble() < 0.8)
                        {
                            wanderDir = -wanderDir;
                            TriggerSignal(wanderDir);
                            targetSpeed = wanderDir * CruiseSpeed;
                            idleFramesLeft = 30;
                        }
                    }
                    else if (!nearEdge)
                    {
                        edgeDecisionMade = false;
                    }
                }
                else
                {
                    edgeDecisionMade = false;
                }

                // Takip mesafesi kaldırıldı: araçlar birbirini beklemeden içinden geçer.
            }

            targetSpeed = ApplyRoadRules(targetSpeed, otherVehicles);
            DriveAlongSurface(targetSpeed, dt);
        }

        /// <summary>8 pusula yönü - Q-learning ajanının eylem uzayı (bkz. UpdateLearningNavigation).</summary>
        private static readonly (double dx, double dy)[] CompassDirections =
        {
            (0, -1), (0.707, -0.707), (1, 0), (0.707, 0.707),
            (0, 1), (-0.707, 0.707), (-1, 0), (-0.707, -0.707)
        };

        /// <summary>
        /// Hedefe (kargo teslimat noktası vb.) düz vektör-yönelme yerine bir Q-learning ajanıyla
        /// gider: durum = hedefe olan açı sektörü (8) × mesafe kovası (yakın/orta/uzak, 3) = 24 durum,
        /// eylem = 8 pusula yönünde ivme. Ödül: bir önceki karara göre hedefe yaklaştıysa +1,
        /// uzaklaştıysa -1; duvara/kenara sıkışmışsa (EdgeSide != 0) ekstra ceza. Karar her karede
        /// değil, ~12 karede bir verilir - aksi halde durum sürekli değişip öğrenme sinyali gürültüye
        /// boğulurdu. Öğrenilen Q-tablosu yalnızca bu Vehicle örneğinin ömrü boyunca bellekte tutulur.
        /// </summary>
        private void UpdateLearningNavigation(double dt)
        {
            learningAgent ??= new QLearningAgent(actionCount: CompassDirections.Length);

            double dx = TargetX - X;
            double dy = TargetY - Y;
            double dist = Math.Sqrt(dx * dx + dy * dy);

            if (dist < 15)
            {
                if (lastLearningState >= 0)
                    learningAgent.Learn(lastLearningState, lastLearningAction, reward: 20, nextState: EncodeLearningState(dx, dy, dist));
                VelocityX = 0;
                VelocityY = 0;
                lastLearningState = -1;
                return;
            }

            learningDecisionTimer -= dt;
            int state = EncodeLearningState(dx, dy, dist);

            if (learningDecisionTimer <= 0)
            {
                if (lastLearningState >= 0)
                {
                    double progress = lastLearningDistance - dist; // pozitifse hedefe yaklaştı
                    double reward = progress > 0 ? 1.0 : -1.0;
                    if (EdgeSide != 0) reward -= 3.0; // duvara/kenara sıkışmışsa ekstra ceza
                    learningAgent.Learn(lastLearningState, lastLearningAction, reward, state);
                }

                int action = learningAgent.ChooseAction(state);
                lastLearningState = state;
                lastLearningAction = action;
                lastLearningDistance = dist;
                learningDecisionTimer = 12;

                var (ax, ay) = CompassDirections[action];
                VelocityX += ax * EffectiveAcceleration * 1.4;
                VelocityY += ay * EffectiveAcceleration * 1.4;
            }
        }

        /// <summary>Hedefe göre açı sektörü (8) × mesafe kovası (3) = 24 ayrık durumdan biri.</summary>
        private static int EncodeLearningState(double dx, double dy, double dist)
        {
            double angle = Math.Atan2(dy, dx); // -π..π
            int sector = ((int)Math.Round(angle / (Math.PI / 4)) % 8 + 8) % 8; // 0..7
            int distBucket = dist < 80 ? 0 : dist < 250 ? 1 : 2;
            return sector * 3 + distBucket; // 0..23
        }

        /// <summary>
        /// Sert bir çarpma (duvar veya araç-araç) sonucu HP hasarı uygular. Hasar kütleye ters
        /// orantılı ölçeklenir: hafif araçlar (bisiklet/motor) aynı çarpma hızında çok daha fazla
        /// hasar alır, ağır araçlar (kamyon/tren) neredeyse çizilmeden atlatır - gerçek "küçük araç
        /// ezilir, büyük araç sağlam çıkar" hissi için.
        /// </summary>
        public void ApplyImpactDamage(double impactSpeed, double damageThreshold = 5.0, double scale = 2.2)
        {
            if (impactSpeed <= damageThreshold) return;
            int damage = (int)Math.Round(Math.Clamp((impactSpeed - damageThreshold) * scale / Math.Sqrt(Mass), 0, 45));
            if (damage <= 0) return;
            HP = Math.Max(0, HP - damage);
        }

        public bool IsPointInside(double px, double py)
        {
            double dx = px - X;
            double dy = py - Y;
            double distance = Math.Sqrt(dx * dx + dy * dy);
            return distance < Math.Max(Width, Height);
        }

        public AutoMotionData Serialize()
        {
            return new AutoMotionData
            {
                X = X,
                Y = Y,
                Type = Type,
                HP = HP,
                Fuel = Fuel,
                Mileage = Mileage,
                TireWear = TireWear,
                Happiness = Happiness,
                Upgrades = new List<string>(Upgrades),
                Decorations = new List<string>(Decorations),
                VelocityX = VelocityX,
                VelocityY = VelocityY,
                Name = Name,
                IsFlying = IsFlying,
                IsLocked = IsLocked,
                TrailerType = TrailerType,
                Brand = Brand,
                Scale = Scale,
                NeonColor = NeonColor,
                Dirtiness = Dirtiness
            };
        }

        public void Deserialize(AutoMotionData data)
        {
            X = data.X;
            Y = data.Y;
            HP = data.HP;
            Fuel = data.Fuel;
            Mileage = data.Mileage;
            TireWear = data.TireWear;
            Happiness = data.Happiness;
            Upgrades = new List<string>(data.Upgrades ?? new List<string>());
            Decorations = new List<string>(data.Decorations ?? new List<string>());
            VelocityX = data.VelocityX;
            VelocityY = data.VelocityY;
            Name = data.Name ?? "";
            IsFlying = data.IsFlying;
            IsLocked = data.IsLocked;
            // Marka adlı eski varyant anahtarları ("bmw", "scania"...) yüklenirken marka-nötr güncel
            // karşılıklarına çevrilir (bkz. VehicleVisuals.MigrateBrandKey). Değer burada
            // normalleştirildiği için araç bir sonraki kaydetmede zaten yeni anahtarla yazılır.
            Brand = VehicleVisuals.MigrateBrandKey(Type, data.Brand ?? "");
            // Dorse markadan SONRA atanır: bağlama kuralı tipe ve markaya bakar; kurala uymayan eski
            // kayıtlardaki dorse (ör. otobüse takılmış tanker) yüklenirken düşer.
            TrailerType = data.TrailerType ?? "";
            Scale = data.Scale > 0 ? data.Scale : 1.0;
            NeonColor = string.IsNullOrEmpty(data.NeonColor) ? NeonColor : data.NeonColor;
            Dirtiness = data.Dirtiness;

            // Yükseltmelerin etkileri (hız, hızlanma, verim, dayanıklılık) kaydedilmiyor, yalnızca
            // adları kaydediliyor. Yüklemede etkiler yeniden uygulanmazsa satın alınan yükseltme
            // kaybolur ve listede durduğu için bir daha da alınamaz.
            Upgrade.ApplyEffects(this, Upgrades);
            HP = Math.Clamp(HP, 0, MaxHP);
        }
    }

    public class AutoMotionData
    {
        public double X { get; set; }
        public double Y { get; set; }
        public string Type { get; set; }
        public int HP { get; set; }
        public double Fuel { get; set; }
        public double Mileage { get; set; }
        public double TireWear { get; set; }
        public double Happiness { get; set; }
        public List<string> Upgrades { get; set; } = new();
        public List<string> Decorations { get; set; } = new();
        public double VelocityX { get; set; }
        public double VelocityY { get; set; }
        public string Name { get; set; } = "";
        public bool IsFlying { get; set; }
        public bool IsLocked { get; set; }
        public string TrailerType { get; set; } = "";
        public string Brand { get; set; } = "";
        public double Scale { get; set; } = 1.0;
        public string NeonColor { get; set; } = "";
        public double Dirtiness { get; set; }
    }
}
