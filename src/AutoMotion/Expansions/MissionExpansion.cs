using System;
using System.Linq;
using AutoMotion.Models;

namespace AutoMotion.Expansions
{
    /// <summary>
    /// Görev/Kargo Eklentisi - eskiden doğrudan MainWindow.xaml.cs içine gömülü olan kargo
    /// toplama/teslimat döngüsünü (StartCargoBtn_Click/UpdateCargoMissions) ayrı bir Expansion'a
    /// taşır (REQUIREMENTS.md bölüm 2.4/F-22 önerisi). Ses/toast gibi UI yan etkileri burada
    /// DEĞİL, MainWindow'un abone olduğu event'lerle tetiklenir - Expansion katmanı sadece
    /// oyun durumunu (obstacles, HasCargo, ödül) yönetir.
    /// </summary>
    public class MissionExpansion : Expansion
    {
        public event Action PackageCollected;
        public event Action<int, int> DeliveryCompleted; // (reward, yeni seri)

        /// <summary>
        /// Görevin dokunmaması gereken araçlar (dosya kargosu taşıyan, yarışan, buluşmadaki araçlar).
        /// Eskiden görev her karede tüm araçların hedefini eziyordu: araba buluşması hiç toplanamıyor,
        /// dosya kargosu teslimat noktasına sürülüp ödülsüz siliniyordu.
        /// </summary>
        public Func<Vehicle, bool> IsReserved { get; set; }

        private bool Reserved(Vehicle vehicle) => IsReserved?.Invoke(vehicle) == true;

        public MissionExpansion()
            : base("mission", "📦 Kargo Görevleri", "Araçlar rastgele beliren paketleri toplayıp teslimat noktasına taşır", "📦")
        {
        }

        protected override void OnEnable(GameCore gameCore)
        {
            // Etkinleştirildiğinde hemen yeni bir görev başlat.
        }

        protected override void OnDisable(GameCore gameCore)
        {
            var oldCargo = gameCore.Obstacles.Where(o => o.Type == "cargo_package" || o.Type == "delivery_point").ToList();
            foreach (var old in oldCargo) gameCore.Obstacles.Remove(old);

            foreach (var vehicle in gameCore.AutoMotions)
            {
                if (Reserved(vehicle)) continue;
                vehicle.HasCargo = false;
                vehicle.TargetX = -1;
                vehicle.TargetY = -1;
            }
        }

        /// <summary>Birbirinden en az 150 px uzak, yeterince geniş iki pencere üstü seçer.</summary>
        internal static bool PickWindowRoute(System.Collections.Generic.IReadOnlyList<WindowPlatform> platforms, out WindowPlatform from, out WindowPlatform to)
        {
            from = to = default;
            if (platforms == null) return false;
            var wide = platforms.Where(p => p.Right - p.Left >= 80).ToList();
            if (wide.Count < 2) return false;
            // Önce birbirinden yeterince uzak tüm çiftleri topla, sonra birini seç; rastgele deneme
            // sınırı uygun çift varken bile rotayı (ve testi) ara sıra başarısız kılıyordu.
            var pairs = new System.Collections.Generic.List<(WindowPlatform A, WindowPlatform B)>();
            foreach (var a in wide)
                foreach (var b in wide)
                    if (a.Id != b.Id && Math.Abs((a.Left + a.Right) / 2 - (b.Left + b.Right) / 2) >= 150)
                        pairs.Add((a, b));
            if (pairs.Count == 0) return false;
            var pick = pairs[Random.Shared.Next(pairs.Count)];
            from = pick.A; to = pick.B;
            return true;
        }

        /// <summary>Yeni bir kargo görevi (rastgele paket + teslimat noktası) başlatır. Hem dışarıdan
        /// (kullanıcı butonu) hem de bir teslimat tamamlandığında otomatik olarak çağrılır.</summary>
        public void StartNewMission(GameCore gameCore, double canvasWidth, double canvasHeight)
        {
            if (canvasWidth <= 0 || canvasHeight <= 0) return;

            var oldCargo = gameCore.Obstacles.Where(o => o.Type == "cargo_package" || o.Type == "delivery_point").ToList();
            foreach (var old in oldCargo) gameCore.Obstacles.Remove(old);

            double px = Random.Shared.Next(60, (int)canvasWidth - 60);
            double py = Random.Shared.Next(60, (int)canvasHeight - 60);
            double dx = Random.Shared.Next(60, (int)canvasWidth - 60);
            double dy = Random.Shared.Next(60, (int)canvasHeight - 60);

            // Masaüstünde en az iki pencere varsa paket bir pencerenin üstünde, teslimat noktası
            // başka bir pencerenin üstünde belirir: araçlar pencereler arası taşımacılık yapar.
            if (PickWindowRoute(gameCore.LastPlatforms, out var from, out var to))
            {
                px = (from.Left + from.Right) / 2; py = from.Top - 14;
                dx = (to.Left + to.Right) / 2; dy = to.Top - 14;
            }

            gameCore.Obstacles.Add(new Obstacle(px, py, "cargo_package"));
            gameCore.Obstacles.Add(new Obstacle(dx, dy, "delivery_point"));

            foreach (var vehicle in gameCore.AutoMotions)
            {
                if (Reserved(vehicle)) continue;
                vehicle.HasCargo = false;
                vehicle.TargetX = px;
                vehicle.TargetY = py;
            }
        }

        protected override void OnUpdate(GameCore gameCore, int gameTime, double canvasWidth, double canvasHeight)
        {
            var package = gameCore.Obstacles.FirstOrDefault(o => o.Type == "cargo_package");
            var delivery = gameCore.Obstacles.FirstOrDefault(o => o.Type == "delivery_point");

            foreach (var vehicle in gameCore.AutoMotions)
            {
                if (Reserved(vehicle)) continue;

                if (!vehicle.HasCargo && package != null)
                {
                    vehicle.TargetX = package.X;
                    vehicle.TargetY = package.Y;

                    double dx = package.X - vehicle.X;
                    double dy = package.Y - vehicle.Y;
                    double dist = Math.Sqrt(dx * dx + dy * dy);
                    if (dist < 40)
                    {
                        vehicle.HasCargo = true;
                        gameCore.Obstacles.Remove(package);
                        package = null; // aynı karede ikinci bir araç aynı paketi almasın
                        PackageCollected?.Invoke();

                        if (delivery != null)
                        {
                            vehicle.TargetX = delivery.X;
                            vehicle.TargetY = delivery.Y;
                        }
                    }
                }
                else if (vehicle.HasCargo && delivery != null)
                {
                    vehicle.TargetX = delivery.X;
                    vehicle.TargetY = delivery.Y;

                    double dx = delivery.X - vehicle.X;
                    double dy = delivery.Y - vehicle.Y;
                    double dist = Math.Sqrt(dx * dx + dy * dy);
                    if (dist < 40)
                    {
                        vehicle.HasCargo = false;
                        vehicle.TargetX = -1;
                        vehicle.TargetY = -1;

                        // Zorluk/ödül ilerlemesi: art arda tamamlanan her teslimatta ödül artar
                        // (600$ ile sınırlı), tek seferlik sabit ödül yerine "iş serisi" hissi verir.
                        gameCore.GameData.CargoStreak++;
                        int reward = Math.Min(150 + gameCore.GameData.CargoStreak * 30, 600);
                        gameCore.AddMoney(reward);
                        gameCore.Obstacles.Remove(delivery);
                        DeliveryCompleted?.Invoke(reward, gameCore.GameData.CargoStreak);

                        StartNewMission(gameCore, canvasWidth, canvasHeight);
                    }
                }
                // Paket alındıktan sonra boştaki araçlar eski paket konumuna gitmeye devam etmesin.
                else if (!vehicle.HasCargo && package == null)
                {
                    vehicle.TargetX = -1;
                    vehicle.TargetY = -1;
                }
            }
        }
    }
}
