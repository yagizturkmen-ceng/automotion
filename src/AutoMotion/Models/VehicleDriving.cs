using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using AutoMotion.Utilities;

namespace AutoMotion.Models
{
    /// <summary>Vehicle: Sürüş modu, vites ve motor devri, polis kovalamacası ve sürücü girdisi.</summary>
    public partial class Vehicle
    {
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

        /// <summary>Motor harareti (°C), bkz. EngineHeat. Yalnız sürülen motorlu araçta değişir.</summary>
        public double EngineTempC { get; private set; } = EngineHeat.Cold;
        public HeatProfile Heat => EngineHeat.For(Type);

        private double SpeedKmhNow => Math.Sqrt(VelocityX * VelocityX + VelocityY * VelocityY) * SpeedDisplayScale;

        /// <summary>Bu hızda bu vitese küçültmek motoru aşırı devire sokmuyorsa true.</summary>
        public bool CanShiftTo(int gear) =>
            gear >= Gear || Gear < 1 || Drivetrain.DownshiftAllowed(Drive, SpeedKmhNow, gear, EffectiveRangeHigh);

        /// <summary>Otomatik mod açıkken şanzımanın istediği vites; değişim gerekmiyorsa null.</summary>
        public int? AutoShiftRequest()
        {
            if (!AutoShift || !IsDriven || GearShiftCooldown > 0 || Gear == 0) return null;
            // Otomatikte durmuş araçta geri tuşuna basılırsa R, R'deyken ileri tuşuna basılırsa D1 takılır.
            bool stopped = SpeedKmhNow < 3;
            if (Gear == -1) return stopped && ThrottleInput > 0.3 ? 1 : null;
            if (stopped && ThrottleInput < -0.3 && Drive.HasReverse) return -1;
            int g = Drivetrain.AutoShiftTarget(Drive, SpeedKmhNow, Math.Max(0, ThrottleInput), Gear, EffectiveRangeHigh);
            return g != Gear ? g : null;
        }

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
                else if (Gear == 0)
                    target = d.IdleRpm + (d.RedlineRpm * 0.9 - d.IdleRpm) * throttle;
                else if (GearShiftCooldown > 0)
                    // Büyütmede gaz kesilir, devir yeni vitesin biraz altına düşer; küçültmede ara gaz
                    // verilir, devir yeni vitesin biraz üstüne fırlar.
                    target = Drivetrain.RpmAtSpeed(d, speedKmh, Gear, EffectiveRangeHigh) * (GearShiftUp ? (d.IsDiesel ? 0.9 : 0.95) : 1.05);
                else
                    target = Drivetrain.RpmAtSpeed(d, speedKmh, Gear, EffectiveRangeHigh);
                // Geçişte debriyaj basılıyken motor yükü düşer, ses yumuşar; debriyaj bağlandıkça geri gelir.
                load = GearShiftCooldown > 0
                    ? throttle * Drivetrain.ShiftPowerFactor(1 - GearShiftCooldown / Math.Max(1, GearShiftDuration))
                    : throttle;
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
            double rate = GearShiftCooldown > 0 ? 0.3 : target > EngineRpm ? 0.22 : 0.12;
            double step = (target - EngineRpm) * LerpK(rate, dt);
            // Motor ataleti: devir saniyede en fazla (kırmızı çizgi - rölanti) / RevRiseSec kadar yükselir.
            // Vites geçişindeki devir eşleştirmesi bu sınırın dışında kalır.
            double maxRise = (d.RedlineRpm - d.IdleRpm) / Math.Max(0.1, d.RevRiseSec) / 60.0 * dt;
            if (GearShiftCooldown <= 0 && step > maxRise && EngineRpm > 0) step = maxRise;
            EngineRpm += step;
            if (Math.Abs(target - EngineRpm) < range * 0.001) EngineRpm = target;
            EngineLoad += (load - EngineLoad) * LerpK(0.15, dt);
            if (HasEngine && Drive.Cylinders > 0)
                EngineTempC = EngineHeat.Step(Heat, EngineTempC, target > 0 ? RpmFraction : 0, IsDriven ? EngineLoad : 0,
                    IsDriven && IsOnSideWall, speedKmh, dt);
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

        /// <summary>Sürülen araç sol ya da sağ duvarda mı (gövde dik duruyor).</summary>
        public bool IsOnSideWall => EdgeSide == -1 || EdgeSide == 1;

        /// <summary>Duvarda ya da tavanda ileri gazın yönü (duvarda -1 yukarı, tavanda -1 sola).
        /// Kenar değişince aracın gittiği yöne göre ayarlanır; böylece köşelerde gaz aracı geri
        /// itmez ve araç ekranın bütün kenarlarında dolaşabilir.</summary>
        public int EdgeForward { get; set; } = -1;

        /// <summary>Son sürüş girdisinin ileri/geri yönü (gaz x vites yönü).</summary>
        public double LastDrivePush { get; private set; }

        /// <summary>Yan kenarlarda gazın tırmanmaya dönen payı: çekiş belirgin biçimde azalır, vites
        /// değişmez. Kütle arttıkça güç ayrıca azalır.</summary>
        public const double WallClimbPower = 0.25;

        /// <summary>Duvarda en düşük tırmanma ivmesi: aşağı çeken payın (yerçekimi 0.4 x DrivenWallSlide) 1,5 katı.</summary>
        public const double WallMinClimb = 0.4 * DrivenWallSlide * 1.5;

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
        /// <summary>Sürülen araç zemindeyken yönü hıza göre değişmez; gaz, aracın baktığı yöne itilir.</summary>
        public bool DriveFacingLocked => IsDriven && EdgeSide == 0 && !IsFlying && Type != "helicopter";

        public void ApplyDriveInput(double throttle, double strafe, double dt = 1.0)
        {
            if (dt <= 0) dt = 1.0;

            ThrottleInput = Math.Clamp(throttle, -1, 1);
            var drive = Drive;
            double gearAccel = Acceleration * Drivetrain.AccelMultiplier(drive, Gear, EffectiveRangeHigh) * drive.AccelScale;
            double gearMaxSpeed = CurrentGearMaxSpeed;
            // Elle R vitesi girdiyi ters çevirir; otomatikte geri tuşu R'de de geri götürür.
            double dirSign = Gear == -1 && !AutoShift ? -1.0 : 1.0;
            LastDrivePush = throttle * dirSign;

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
                double progress = 1 - GearShiftCooldown / Math.Max(1, GearShiftDuration);
                gearAccel *= Drivetrain.ShiftPowerFactor(progress);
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
            double appliedAccel = gearAccel * torque * EngineHeat.PowerFactor(Heat, EngineTempC);

            steerLean = 0;
            if (Type == "helicopter" || IsFlying)
            {
                VelocityY += -throttle * appliedAccel * dirSign * dt;
                VelocityX += strafe * appliedAccel * dirSign * dt;
            }
            else if (IsOnSideWall)
            {
                // Duvarda gaz aracı duvarın içine değil, duvar boyunca yukarı iter. Eskiden gaz
                // yatay hıza işlediği için araç duvara yapışıp hiç kurtulamıyordu.
                // Her araç yavaş da olsa tırmanabilsin: güç, duvar boyunca aşağı çeken yerçekiminden
                // biraz fazla kalacak kadar alttan sınırlanır.
                double climb = Math.Max(appliedAccel * WallClimbPower / Math.Sqrt(Math.Max(1.0, Mass)), WallMinClimb);
                // İleri gaz aracı duvarda girdiği yönde ilerletmeyi sürdürür (EdgeForward).
                VelocityY += throttle * dirSign * EdgeForward * climb * dt;
            }
            else
            {
                // Gidilen yönün tersine basılırsa motor değil fren çalışır: fren gücü motordan
                // bağımsızdır, böylece yavaş hızlanan araç yine de kısa mesafede durur.
                double push = throttle * dirSign * (EdgeSide == 2 ? EdgeForward : DriveFacingLocked && FacingLeft ? -1.0 : 1.0);
                if (push * VelocityX < 0)
                {
                    double brake = drive.BrakeKmhPerSec / SpeedDisplayScale / 60.0;
                    double dv = Math.Min(Math.Abs(VelocityX), Math.Abs(throttle) * brake * dt);
                    VelocityX -= Math.Sign(VelocityX) * dv;
                }
                else
                {
                    VelocityX += push * appliedAccel * dt;
                }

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
    }
}
