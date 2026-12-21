using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using AutoMotion.Utilities;

namespace AutoMotion.Models
{
    /// <summary>Vehicle: Yol olayları, yol kuralları, yapay zekâ ve öğrenen navigasyon.</summary>
    public partial class Vehicle
    {
        // ------------------------------------------------------------------ yol olayları
        /// <summary>Siren takılı araçlar (ambulans, itfaiye, polis).</summary>
        public bool HasSiren => Brand is "ambulance" or "firetruck" or "police";
        /// <summary>Geri vites uyarı sesi olan araçlar: ticari araçlar (kamyon, itfaiye, vinç, otobüs,
        /// traktör, kepçe, pikap) ve ambulans.</summary>
        public bool HasReverseBeeper => Type is "truck" or "bus" or "tractor" || Brand is "ambulance" or "pickup";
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
        private void UpdateAI(List<Vehicle> otherVehicles, List<Obstacle> obstacles, double dt)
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

                targetSpeed = ApplyTraffic(targetSpeed, otherVehicles, obstacles, dt);
            }

            targetSpeed = ApplyRoadRules(targetSpeed, otherVehicles);
            DriveAlongSurface(targetSpeed, dt);
        }

        // ------------------------------------------------------------------ trafik
        /// <summary>Gezinme yönünü verir (trafik kenardan içeri doğru girer).</summary>
        public void HeadInto(int direction)
        {
            if (direction == 0) return;
            wanderDir = Math.Sign(direction);
            wanderTimer = 300;
        }

        private Vehicle overtaking;        // sollanan (duran) öndeki araç: geçilene kadar beklenmez
        private double followWaitFrames;   // duran öndeki aracın arkasında bekleme süresi
        private bool lightHandledByAI;     // bu karede ışık kuralı yapay zekâda uygulandı

        /// <summary>
        /// Trafik: aynı yüzeyde aynı yöne giden öndeki araca güvenli takip mesafesi bırakır, kırmızı
        /// ışıkta durma çizgisinde durur (sırada bekleyenler arkada kuyruk olur). Öndeki araç uzun
        /// süre kıpırdamazsa (rölanti, arıza) sinyal verip sollar; karşı yönden gelenler ayrı şeritte
        /// sayılır ve içinden geçilir. Siren açık araç takip etmez.
        /// </summary>
        private double ApplyTraffic(double targetSpeed, List<Vehicle> otherVehicles, List<Obstacle> obstacles, double dt)
        {
            int dir = Math.Sign(targetSpeed);
            if (dir == 0 || IsBrokenDown) return targetSpeed;
            double own = Math.Abs(targetSpeed);
            double allowed = own;
            bool redAhead = false;

            if (obstacles != null)
            {
                foreach (var obs in obstacles)
                {
                    if (obs.Type != "traffic_light" || Math.Abs(obs.Y - Y) > 100) continue;
                    double ahead = (obs.X - X) * dir;
                    allowed = Math.Min(allowed, TrafficRules.LightSpeed(own, ahead, obs.State, VelocityX));
                    if ((obs.State == "red" || obs.State == "yellow") && ahead > 0 && ahead < 520) redAhead = true;
                }
                lightHandledByAI = true;
            }

            if (overtaking != null && (overtaking.IsDestroyed
                || (overtaking.X - X) * dir < -(HalfX + overtaking.HalfX)))
                overtaking = null;
            if (SirenOn) return dir * allowed;

            Vehicle leader = null;
            double leaderGap = double.MaxValue;
            foreach (var other in otherVehicles)
            {
                if (other == this || other == overtaking || other.IsDestroyed || other.IsDragged || other.IsFlying
                    || other.EdgeSide != 0 || other.StandingOnId != StandingOnId) continue;
                if (Math.Abs(other.Y - Y) > Math.Max(HalfY, other.HalfY) * 1.5) continue;
                if ((other.X - X) * dir <= 0 || other.VelocityX * dir < -0.2) continue; // arkada ya da karşıdan geliyor
                double gap = (other.X - X) * dir - HalfX - other.HalfX;
                if (gap > TrafficRules.LookAheadPx || gap >= leaderGap) continue;
                leaderGap = gap;
                leader = other;
            }

            if (leader == null)
            {
                followWaitFrames = 0;
                return dir * allowed;
            }

            double byLeader = TrafficRules.FollowSpeed(own, leaderGap, leader.VelocityX * dir);
            if (byLeader < 0.05 && Math.Abs(leader.VelocityX) < 0.15 && !redAhead)
            {
                followWaitFrames += dt;
                if (followWaitFrames > TrafficRules.OvertakeAfterFrames)
                {
                    overtaking = leader;
                    followWaitFrames = 0;
                    TriggerSignal(dir);
                    return dir * allowed;
                }
            }
            else followWaitFrames = 0;

            return dir * Math.Min(allowed, byLeader);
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
    }
}
